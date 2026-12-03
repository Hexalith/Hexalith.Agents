namespace Hexalith.Agents.Server.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

using Hexalith.Agents.Client;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Contracts.AgentInteraction.Commands;
using Hexalith.Agents.Contracts.AgentInteraction.Queries;
using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.Server.Api;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

using NSubstitute;
using Shouldly;

/// <summary>
/// Public operations API/BFF contract tests for Story 4.1.
/// </summary>
public sealed class AgentsOperationEndpointsTests
{
    private const string MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string CorrelationId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";

    private static readonly string[] _poisonValues =
    [
        "DeferredAgentCommandDispatcher",
        "System.InvalidOperationException",
        "stack trace",
        "provider secret",
        "raw provider payload",
        "other-tenant-id",
    ];

    [Fact]
    public void ReturnedBuilderAppliesAuthorizationAndCustomConventionsToBothRouteFamilies()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.Services.AddSingleton(AgentsClient.Unavailable());
        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints().RequireAuthorization("operators").WithMetadata("shared-operation-convention");
        RouteEndpoint[] routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().ToArray();
        static string[] Inventory(RouteEndpoint[] routes, string prefix) => routes
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith(prefix, StringComparison.Ordinal))
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods
                .Select(method => method + " " + endpoint.RoutePattern.RawText![prefix.Length..]))
            .Order(StringComparer.Ordinal)
            .ToArray();
        string[] legacy = Inventory(routes, "/api/agents/operations/");
        legacy.Length.ShouldBe(55);
        Inventory(routes, "/api/v1/agents/operations/").ShouldBe(legacy);

        var nullabilityContext = new NullabilityInfoContext();
        foreach (RouteEndpoint endpoint in routes)
        {
            endpoint.Metadata.GetMetadata<IAuthorizeData>()!.Policy.ShouldBe("operators");
            endpoint.Metadata.GetMetadata<string>().ShouldBe("shared-operation-convention");
            AssertOptionalHeaderParameter(endpoint, "X-Correlation-ID", nullabilityContext);
        }
    }

    [Theory]
    [InlineData(AgentSetupTruthState.Submitted, 202)]
    [InlineData(AgentSetupTruthState.AuthoritativePending, 202)]
    [InlineData(AgentSetupTruthState.ProjectionConfirmed, 200)]
    [InlineData(AgentSetupTruthState.Unknown, 500)]
    public async Task ActualWriteRoutesMapAcceptanceTruthStages(AgentSetupTruthState truth, int expected)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        var agentAcceptance = new AgentCommandAcceptance("agent-1", MessageId, CorrelationId, truth,
            truth == AgentSetupTruthState.ProjectionConfirmed ? AgentSetupWriteEffect.AlreadyApplied : AgentSetupWriteEffect.Applied, 1);
        administration.CreateAsync(default!, default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentCommandAcceptance>>(
                AgentOperationResult<AgentCommandAcceptance>.Succeeded(agentAcceptance, correlationId: CorrelationId)));
        catalog.EnableEntryAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<ProviderCatalogCommandAcceptance>>(
                AgentOperationResult<ProviderCatalogCommandAcceptance>.Succeeded(
                    new("provider", "model", MessageId, CorrelationId, truth), correlationId: CorrelationId)));
        client.AgentAdministration.Returns(administration);
        client.ProviderCatalog.Returns(catalog);
        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync();
        foreach ((string path, object command) in new (string, object)[]
        {
            ("/api/agents/operations/agents/agent-1", new CreateAgent("tenant", "hexa", null, "instructions")),
            ("/api/agents/operations/providers/enable", new EnableProviderModelEntry("provider", "model", 1)),
        })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(command, command.GetType()) };
            request.Headers.Add("X-Correlation-ID", CorrelationId);
            request.Headers.Add("Idempotency-Key", MessageId);
            using HttpResponseMessage response = await app.GetTestClient().SendAsync(request);
            ((int)response.StatusCode).ShouldBe(expected, path);
            string body = await response.Content.ReadAsStringAsync();
            body.ShouldContain("\"truthState\":\"" + truth + "\"");
            body.ShouldContain(CorrelationId);
        }
    }

    [Theory]
    [InlineData(AgentProposalApprovalOutcome.Approved, 202)]
    [InlineData(AgentProposalApprovalOutcome.IdempotentPostingPending, 202)]
    [InlineData(AgentProposalApprovalOutcome.Posted, 200)]
    [InlineData(AgentProposalApprovalOutcome.IdempotentPosted, 200)]
    public async Task ApprovalRouteKeepsPostingPendingUntilConfirmed(AgentProposalApprovalOutcome outcome, int expected)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IProposalWorkflowOperations proposals = Substitute.For<IProposalWorkflowOperations>();
        var result = new AgentProposalApprovalResult(outcome, "proposal", "conversation", "version", "party", 1,
            ApproverPolicyValidationStatus.Valid, ApproverPolicyBasisDisclosure.OperatorOnly, "agent-party", "message", "retry", "posted-message");
        proposals.ApproveAsync(default!, default, default).ReturnsForAnyArgs(new ValueTask<AgentOperationResult<AgentProposalApprovalResult>>(
            AgentOperationResult<AgentProposalApprovalResult>.Succeeded(result, correlationId: CorrelationId)));
        client.ProposalWorkflow.Returns(proposals);
        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync();
        using HttpResponseMessage response = await app.GetTestClient().PostAsJsonAsync(
            "/api/agents/operations/proposals/approve", new ApproveProposedAgentReply("interaction", result));
        ((int)response.StatusCode).ShouldBe(expected);
        (await response.Content.ReadFromJsonAsync<AgentOperationResult<AgentProposalApprovalResult>>())!.CorrelationId.ShouldBe(CorrelationId);
    }

    [Theory]
    [InlineData(AgentInspectionStatus.Success, 200)]
    [InlineData(AgentInspectionStatus.AgentNotFound, 404)]
    [InlineData(AgentInspectionStatus.NotAuthorized, 403)]
    [InlineData(AgentInspectionStatus.Unavailable, 503)]
    public async Task SetupReadMapsNestedStatusAndPreservesBody(AgentInspectionStatus status, int expected)
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        var agent = new AgentStatusView("agent-1", "tenant", "hexa", null, AgentLifecycleStatus.Draft, 1,
            false, false, 0, false, false, null, null, AgentResponseMode.Unknown, false,
            ApproverPolicyBasisDisclosure.Unknown, 0, false, 0, false, false, [], [], false);
        AgentSetupView? view = status == AgentInspectionStatus.Success
            ? new(agent, 1, "1", null, AgentSetupFreshness.Current, AgentSetupTruthState.ProjectionConfirmed) : null;
        administration.GetStatusAsync(default!, default, default, default).ReturnsForAnyArgs(new ValueTask<AgentOperationResult<AgentSetupResult>>(
            AgentOperationResult<AgentSetupResult>.Succeeded(new(status, view), correlationId: CorrelationId)));
        await using WebApplication app = BuildHttpApp(AgentsClientWith(administration));
        await app.StartAsync();
        using HttpResponseMessage response = await app.GetTestClient().GetAsync("/api/agents/operations/agents/agent-1/status");
        ((int)response.StatusCode).ShouldBe(expected);
        var body = (await response.Content.ReadFromJsonAsync<AgentOperationResult<AgentSetupResult>>())!;
        body.Value!.Status.ShouldBe(status);
        body.CorrelationId.ShouldBe(CorrelationId);
        (body.Value.Setup is not null).ShouldBe(status == AgentInspectionStatus.Success);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("01arz3ndektsv4rrffq69g5faw")]
    public async Task LegacyOutcomeRouteDoesNotEchoMalformedCorrelationOrSuccessValue(string correlation)
    {
        await using WebApplication app = BuildHttpApp(AgentsClient.Unavailable());
        await app.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/agents/operations/providers/commands/system/message-1");
        request.Headers.Add("X-Correlation-ID", correlation);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request);
        ((int)response.StatusCode).ShouldBe(422);
        string json = await response.Content.ReadAsStringAsync();
        json.ShouldNotContain(correlation);
        json.ShouldNotContain("Submitted");
        json.ShouldNotContain("\"value\"");
    }

    [Theory]
    [InlineData(AgentCallRequestStatus.Accepted, 202)]
    [InlineData(AgentCallRequestStatus.NotAuthorized, 403)]
    [InlineData(AgentCallRequestStatus.Rejected, 422)]
    [InlineData(AgentCallRequestStatus.Unknown, 500)]
    public async Task InteractionRequestMapsItsTypedOperationOutcome(AgentCallRequestStatus status, int expected)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentInteractionOperations operations = Substitute.For<IAgentInteractionOperations>();
        operations.RequestAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentCallRequestResult>>(
                AgentOperationResult<AgentCallRequestResult>.Succeeded(new(status,
                    status == AgentCallRequestStatus.Accepted ? new("interaction-1", AgentInteractionStatus.Requested) : null),
                    correlationId: CorrelationId)));
        client.AgentInteractions.Returns(operations);
        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync();
        using HttpResponseMessage response = await app.GetTestClient().PostAsJsonAsync(
            "/api/agents/operations/interactions/", new RequestAgentInteraction("hexa", "conversation-1", "party-1", "prompt", "retry", null));
        ((int)response.StatusCode).ShouldBe(expected);
        (await response.Content.ReadFromJsonAsync<AgentOperationResult<AgentCallRequestResult>>())!
            .CorrelationId.ShouldBe(CorrelationId);
    }

    [Theory]
    [InlineData(AgentProposalRejectionOutcome.Rejected, 200)]
    [InlineData(AgentProposalRejectionOutcome.AlreadyTerminal, 200)]
    [InlineData(AgentProposalRejectionOutcome.NotAuthorized, 403)]
    [InlineData(AgentProposalRejectionOutcome.PolicyFailure, 503)]
    [InlineData(AgentProposalRejectionOutcome.ProposalNotPending, 409)]
    [InlineData(AgentProposalRejectionOutcome.Unknown, 500)]
    public async Task ProposalRejectionDistinguishesSuccessfulRejectionFromOperationFailure(AgentProposalRejectionOutcome outcome, int expected)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IProposalWorkflowOperations operations = Substitute.For<IProposalWorkflowOperations>();
        var result = new AgentProposalRejectionResult(outcome, "proposal-1", "conversation-1", "party-1", 1,
            ApproverPolicyValidationStatus.Valid, ApproverPolicyBasisDisclosure.OperatorOnly, null);
        operations.RejectAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentProposalRejectionResult>>(
                AgentOperationResult<AgentProposalRejectionResult>.Succeeded(result, correlationId: CorrelationId)));
        client.ProposalWorkflow.Returns(operations);
        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync();
        using HttpResponseMessage response = await app.GetTestClient().PostAsJsonAsync(
            "/api/agents/operations/proposals/reject", new RejectProposedAgentReply("interaction-1", result));
        ((int)response.StatusCode).ShouldBe(expected);
        (await response.Content.ReadFromJsonAsync<AgentOperationResult<AgentProposalRejectionResult>>())!
            .CorrelationId.ShouldBe(CorrelationId);
    }

    [Theory]
    [InlineData(ProposalOperationStatus.Rejected)]
    [InlineData(ProposalOperationStatus.PostingPending)]
    [InlineData(ProposalOperationStatus.PostingFailed)]
    public async Task ReadingAProposalResourceStateDoesNotTurnItIntoAnOperationFailure(ProposalOperationStatus state)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentStatusOperations status = Substitute.For<IAgentStatusOperations>();
        status.GetProposalStatusAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<ProposalOperationStatus>>(
                AgentOperationResult<ProposalOperationStatus>.Succeeded(state)));
        client.Status.Returns(status);
        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync();
        using HttpResponseMessage response = await app.GetTestClient().GetAsync(
            "/api/agents/operations/status/interactions/interaction-1/proposal");
        ((int)response.StatusCode).ShouldBe(200);
        (await response.Content.ReadFromJsonAsync<AgentOperationResult<ProposalOperationStatus>>())!.Value.ShouldBe(state);
    }

    [Fact]
    public async Task LegacyCommandOutcomeRouteReturnsTypedRejectionWithCorrelation()
    {
        await using WebApplication app = BuildHttpApp(AgentsClient.Unavailable());
        await app.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "/api/agents/operations/providers/commands/system/message-1");
        request.Headers.Add("X-Correlation-ID", CorrelationId);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request);
        ((int)response.StatusCode).ShouldBe(422);
        var body = await response.Content.ReadFromJsonAsync<AgentOperationResult<AgentSetupWriteStatus>>();
        body!.Status.ShouldBe(AgentOperationStatus.Rejected);
        body.CorrelationId.ShouldBe(CorrelationId);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("\"value\"");
    }

    [Theory]
    [InlineData(AgentOperationStatus.Succeeded, 200)]
    [InlineData(AgentOperationStatus.Degraded, 200)]
    [InlineData(AgentOperationStatus.Pending, 202)]
    [InlineData(AgentOperationStatus.Checking, 202)]
    [InlineData(AgentOperationStatus.NotAuthorized, 403)]
    [InlineData(AgentOperationStatus.ValidationFailed, 400)]
    [InlineData(AgentOperationStatus.NotFound, 404)]
    [InlineData(AgentOperationStatus.Conflict, 409)]
    [InlineData(AgentOperationStatus.Stale, 409)]
    [InlineData(AgentOperationStatus.Rejected, 422)]
    [InlineData(AgentOperationStatus.Blocked, 503)]
    [InlineData(AgentOperationStatus.Unavailable, 503)]
    [InlineData(AgentOperationStatus.UnableToVerify, 503)]
    [InlineData(AgentOperationStatus.Unknown, 500)]
    [InlineData((AgentOperationStatus)999, 500)]
    public async Task OperationHttpStatusesPreserveTypedBodiesAndCorrelation(AgentOperationStatus status, int expected)
    {
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        var body = new AgentOperationResult<ProviderCatalogInspectionResult>(status,
            new ProviderCatalogInspectionResult(ProviderCatalogInspectionStatus.Success, [], null), CorrelationId: CorrelationId);
        catalog.ListEntriesAsync(default, default, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<ProviderCatalogInspectionResult>>(body));
        await using WebApplication app = BuildHttpApp(AgentsClientWith(catalog));
        await app.StartAsync();

        using HttpResponseMessage response = await app.GetTestClient().GetAsync(
            "/api/agents/operations/providers/?includeDisabled=false");

        ((int)response.StatusCode).ShouldBe(expected);
        var actual = await response.Content.ReadFromJsonAsync<AgentOperationResult<ProviderCatalogInspectionResult>>();
        actual!.CorrelationId.ShouldBe(CorrelationId);
        actual.Value.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(AgentSetupWriteOutcome.Unknown, 500)]
    [InlineData(AgentSetupWriteOutcome.Submitted, 202)]
    [InlineData(AgentSetupWriteOutcome.AlreadyApplied, 200)]
    [InlineData(AgentSetupWriteOutcome.AwaitingProjection, 202)]
    [InlineData(AgentSetupWriteOutcome.NotAuthorized, 403)]
    [InlineData(AgentSetupWriteOutcome.ValidationFailed, 400)]
    [InlineData(AgentSetupWriteOutcome.NotFound, 404)]
    [InlineData(AgentSetupWriteOutcome.Conflict, 409)]
    [InlineData(AgentSetupWriteOutcome.Rejected, 422)]
    [InlineData(AgentSetupWriteOutcome.Unavailable, 503)]
    [InlineData(AgentSetupWriteOutcome.UnableToVerify, 503)]
    [InlineData((AgentSetupWriteOutcome)999, 500)]
    public async Task VersionedOutcomeMapsTheTypedValue(AgentSetupWriteOutcome outcome, int expected)
    {
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        catalog.GetCommandWriteOutcomeAsync(default!, default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentSetupWriteOutcome>>(
                AgentOperationResult<AgentSetupWriteOutcome>.Succeeded(outcome, correlationId: CorrelationId)));
        await using WebApplication app = BuildHttpApp(AgentsClientWith(catalog));
        await app.StartAsync();
        using HttpResponseMessage response = await app.GetTestClient().GetAsync(
            "/api/v1/agents/operations/providers/commands/system/message-1");
        ((int)response.StatusCode).ShouldBe(expected);
        (await response.Content.ReadFromJsonAsync<AgentOperationResult<AgentSetupWriteOutcome>>())!
            .CorrelationId.ShouldBe(CorrelationId);
    }

    [Fact]
    public void Operation_endpoints_register_stable_route_area()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.Services.AddSingleton(AgentsClient.Unavailable());

        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();

        string[] patterns = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText ?? string.Empty)
            .ToArray();

        patterns.ShouldContain("/api/agents/operations/providers/");
        patterns.ShouldContain("/api/agents/operations/agents/{agentId}/status");
        patterns.ShouldContain("/api/agents/operations/interactions/{agentInteractionId}/status");
        patterns.ShouldContain("/api/agents/operations/interactions/{agentInteractionId}/generation-evidence");
        patterns.ShouldContain("/api/agents/operations/proposals/{agentInteractionId}");
        patterns.ShouldContain("/api/agents/operations/status/interactions/{agentInteractionId}/audit");
        patterns.ShouldContain("/api/agents/operations/audit/interactions/{agentInteractionId}/posting");
        patterns.ShouldContain("/api/agents/operations/audit/interactions/{agentInteractionId}/proposal-approval");
        // Story 4.4 — launch-readiness record/enable commands + the launch-readiness status read.
        patterns.ShouldContain("/api/agents/operations/agents/launch-readiness");
        patterns.ShouldContain("/api/agents/operations/agents/enable-production-like-generation");
        patterns.ShouldContain("/api/agents/operations/status/agents/{agentId}/launch-readiness");
    }

    [Fact]
    public void Story_5_2_administration_routes_name_their_target_agent_in_the_path()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.Services.AddSingleton(AgentsClient.Unavailable());

        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();

        (string Pattern, string Method)[] routes = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => (
                Pattern: endpoint.RoutePattern.RawText ?? string.Empty,
                Method: endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods[0] ?? string.Empty))
            .ToArray();

        // The aggregate identity is routing information, never something the command body may assert (AC4).
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}", HttpMethods.Post));
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}", HttpMethods.Put));
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}/response-mode", HttpMethods.Post));
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}/activate", HttpMethods.Post));
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}/disable", HttpMethods.Post));
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}/status", HttpMethods.Get));
        routes.ShouldContain(("/api/agents/operations/agents/{agentId}/configuration", HttpMethods.Get));
    }

    [Theory]
    [InlineData("/api/agents/operations/agents/{agentId}/status")]
    [InlineData("/api/v1/agents/operations/agents/{agentId}/status")]
    public async Task The_status_read_forwards_the_expected_configuration_version_to_the_client(string route)
    {
        IAgentAdministrationOperations administration = StubbedSetupReads();

        await using WebApplication app = BuildApp(AgentsClientWith(administration));
        _ = await InvokeEndpointAsync(
            app,
            route,
            queryString: "?expectedConfigurationVersion=7",
            ("agentId", "agent-1")).ConfigureAwait(true);

        // Without the version reaching the client the caller can never tell submitted from projection-confirmed.
        await administration.Received(1).GetStatusAsync("agent-1", 7, Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_configuration_read_forwards_the_expected_configuration_version_to_the_client()
    {
        IAgentAdministrationOperations administration = StubbedSetupReads();

        await using WebApplication app = BuildApp(AgentsClientWith(administration));
        _ = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/agents/{agentId}/configuration",
            queryString: "?expectedConfigurationVersion=7",
            ("agentId", "agent-1")).ConfigureAwait(true);

        await administration.Received(1).GetConfigurationAsync("agent-1", 7, Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Every_setup_write_binds_correlation_and_idempotency_headers_to_command_options()
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        var acceptance = new AgentCommandAcceptance(
            "agent-1",
            MessageId,
            CorrelationId,
            AgentSetupTruthState.AuthoritativePending,
            AgentSetupWriteEffect.Applied,
            4);
        AgentOperationResult<AgentCommandAcceptance> accepted =
            AgentOperationResult<AgentCommandAcceptance>.Succeeded(acceptance);
        administration
            .CreateAsync(
                "agent-1",
                Arg.Any<CreateAgent>(),
                Arg.Any<AgentOperationOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentCommandAcceptance>>(accepted));
        administration
            .UpdateConfigurationAsync(
                "agent-1",
                Arg.Any<UpdateAgentConfiguration>(),
                Arg.Any<AgentOperationOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentCommandAcceptance>>(accepted));
        administration
            .ConfigureResponseModeAsync(
                "agent-1",
                Arg.Any<ConfigureAgentResponseMode>(),
                Arg.Any<AgentOperationOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentCommandAcceptance>>(accepted));
        administration
            .ActivateAsync(
                "agent-1",
                Arg.Any<ActivateAgent>(),
                Arg.Any<AgentOperationOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentCommandAcceptance>>(accepted));
        administration
            .DisableAsync(
                "agent-1",
                Arg.Any<DisableAgent>(),
                Arg.Any<AgentOperationOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentCommandAcceptance>>(accepted));

        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(AgentsClientWith(administration));
        await using WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();
        await SendWriteAsync(
            client,
            HttpMethod.Post,
            "/api/agents/operations/agents/agent-1",
            new CreateAgent("tenant-from-body", "hexa", null, "instructions long enough to be valid"));
        await SendWriteAsync(
            client,
            HttpMethod.Put,
            "/api/agents/operations/agents/agent-1",
            new UpdateAgentConfiguration("hexa", null, "instructions long enough to be valid"));
        await SendWriteAsync(
            client,
            HttpMethod.Post,
            "/api/agents/operations/agents/agent-1/response-mode",
            new ConfigureAgentResponseMode(AgentResponseMode.Confirmation));
        await SendWriteAsync(
            client,
            HttpMethod.Post,
            "/api/agents/operations/agents/agent-1/activate",
            new ActivateAgent());
        await SendWriteAsync(
            client,
            HttpMethod.Post,
            "/api/agents/operations/agents/agent-1/disable",
            new DisableAgent());

        await administration.Received(1).CreateAsync(
            "agent-1",
            Arg.Any<CreateAgent>(),
            Arg.Is<AgentOperationOptions?>(options => HasExpectedCommandOptions(options)),
            Arg.Any<CancellationToken>());
        await administration.Received(1).UpdateConfigurationAsync(
            "agent-1",
            Arg.Any<UpdateAgentConfiguration>(),
            Arg.Is<AgentOperationOptions?>(options => HasExpectedCommandOptions(options)),
            Arg.Any<CancellationToken>());
        await administration.Received(1).ConfigureResponseModeAsync(
            "agent-1",
            Arg.Any<ConfigureAgentResponseMode>(),
            Arg.Is<AgentOperationOptions?>(options => HasExpectedCommandOptions(options)),
            Arg.Any<CancellationToken>());
        await administration.Received(1).ActivateAsync(
            "agent-1",
            Arg.Any<ActivateAgent>(),
            Arg.Is<AgentOperationOptions?>(options => HasExpectedCommandOptions(options, 3)),
            Arg.Any<CancellationToken>());
        await administration.Received(1).DisableAsync(
            "agent-1",
            Arg.Any<DisableAgent>(),
            Arg.Is<AgentOperationOptions?>(options => HasExpectedCommandOptions(options)),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Idempotency-Key", " ")]
    [InlineData("Idempotency-Key", "77ca7f293a3347b287f963befc1bf125")]
    [InlineData("X-Correlation-ID", "01arz3ndektsv4rrffq69g5fav")]
    public async Task Explicit_noncanonical_setup_identity_headers_return_stable_problem_details(
        string headerName,
        string headerValue)
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        await using WebApplication app = BuildHttpApp(AgentsClientWith(administration));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();

        foreach ((HttpMethod method, string path, object command) in SetupWriteRequests())
        {
            using var request = new HttpRequestMessage(method, path)
            {
                Content = JsonContent.Create(command),
            };
            request.Headers.TryAddWithoutValidation(headerName, headerValue).ShouldBeTrue();
            if (path.EndsWith("/activate", StringComparison.Ordinal))
            {
                request.Headers.Add("X-Expected-Configuration-Version", "3");
            }

            using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(true);

            response.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest, path);
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json", path);
            string problem = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
            problem.ShouldContain(AgentSetupCommandHeadersFilter.InvalidIdentityProblemType);
            problem.ShouldContain("canonical_value_required");
            problem.ShouldContain(headerName);
        }

        await AssertNoSetupWriteWasInvokedAsync(administration);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("+3")]
    [InlineData("03")]
    public async Task Activation_requires_one_positive_canonical_configuration_version_header(string? version)
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        await using WebApplication app = BuildHttpApp(AgentsClientWith(administration));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agents/operations/agents/agent-1/activate")
        {
            Content = JsonContent.Create(new ActivateAgent()),
        };
        request.Headers.Add("X-Correlation-ID", CorrelationId);
        request.Headers.Add("Idempotency-Key", MessageId);
        if (version is not null)
        {
            request.Headers.TryAddWithoutValidation("X-Expected-Configuration-Version", version).ShouldBeTrue();
        }

        using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(true);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
        string problem = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
        problem.ShouldContain(AgentSetupCommandHeadersFilter.InvalidActivationVersionProblemType);
        problem.ShouldContain("canonical_value_required");
        await administration.DidNotReceiveWithAnyArgs().ActivateAsync(
            default!,
            default!,
            default,
            default);
    }

    [Theory]
    [InlineData("X-Correlation-ID", CorrelationId)]
    [InlineData("Idempotency-Key", MessageId)]
    public async Task Duplicate_canonical_setup_identity_headers_return_stable_problem_details_on_every_write_route(
        string duplicateHeader,
        string canonicalValue)
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        await using WebApplication app = BuildHttpApp(AgentsClientWith(administration));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();

        foreach ((HttpMethod method, string path, object command) in SetupWriteRequests())
        {
            using var request = new HttpRequestMessage(method, path)
            {
                Content = JsonContent.Create(command),
            };
            request.Headers.TryAddWithoutValidation(
                "X-Correlation-ID",
                duplicateHeader == "X-Correlation-ID" ? [canonicalValue, canonicalValue] : [CorrelationId]).ShouldBeTrue();
            request.Headers.TryAddWithoutValidation(
                "Idempotency-Key",
                duplicateHeader == "Idempotency-Key" ? [canonicalValue, canonicalValue] : [MessageId]).ShouldBeTrue();
            if (path.EndsWith("/activate", StringComparison.Ordinal))
            {
                request.Headers.Add("X-Expected-Configuration-Version", "3");
            }

            using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(true);

            response.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest, path);
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json", path);
            string problem = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
            problem.ShouldContain(AgentSetupCommandHeadersFilter.InvalidIdentityProblemType);
            problem.ShouldContain("canonical_value_required");
            problem.ShouldContain(duplicateHeader);
        }

        await AssertNoSetupWriteWasInvokedAsync(administration);
    }

    [Fact]
    public async Task Duplicate_activation_version_header_returns_stable_problem_details_without_invoking_the_operation()
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        await using WebApplication app = BuildHttpApp(AgentsClientWith(administration));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/agents/operations/agents/agent-1/activate")
        {
            Content = JsonContent.Create(new ActivateAgent()),
        };
        request.Headers.Add("X-Correlation-ID", CorrelationId);
        request.Headers.Add("Idempotency-Key", MessageId);
        request.Headers.TryAddWithoutValidation("X-Expected-Configuration-Version", ["3", "3"]).ShouldBeTrue();

        using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(true);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string problem = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
        problem.ShouldContain(AgentSetupCommandHeadersFilter.InvalidActivationVersionProblemType);
        problem.ShouldContain("canonical_value_required");
        problem.ShouldContain("X-Expected-Configuration-Version");
        await administration.DidNotReceiveWithAnyArgs().ActivateAsync(
            default!,
            default!,
            default,
            default);
    }

    [Fact]
    public void Setup_write_handlers_declare_both_optional_retry_headers_for_endpoint_metadata()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.Services.AddSingleton(AgentsClient.Unavailable());
        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();

        string[] writePatterns =
        [
            "/api/agents/operations/agents/{agentId}",
            "/api/agents/operations/agents/{agentId}/response-mode",
            "/api/agents/operations/agents/{agentId}/activate",
            "/api/agents/operations/agents/{agentId}/disable",
        ];
        RouteEndpoint[] endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => writePatterns.Contains(endpoint.RoutePattern.RawText))
            .ToArray();

        endpoints.Length.ShouldBe(5);
        foreach (RouteEndpoint endpoint in endpoints)
        {
            MethodInfo handler = endpoint.Metadata.OfType<MethodInfo>().Single();
            string[] headerNames = handler
                .GetParameters()
                .Select(parameter => parameter.GetCustomAttribute<FromHeaderAttribute>())
                .Where(attribute => attribute is not null)
                .Select(attribute => attribute!.Name!)
                .ToArray();

            headerNames.ShouldContain("X-Correlation-ID", endpoint.RoutePattern.RawText);
            headerNames.ShouldContain("Idempotency-Key", endpoint.RoutePattern.RawText);
            if (endpoint.RoutePattern.RawText?.EndsWith("/activate", StringComparison.Ordinal) == true)
            {
                headerNames.ShouldContain("X-Expected-Configuration-Version", endpoint.RoutePattern.RawText);
            }
            else
            {
                headerNames.ShouldNotContain("X-Expected-Configuration-Version", endpoint.RoutePattern.RawText);
            }
        }
    }

    [Fact]
    public async Task The_catalog_list_forwards_the_expected_projection_version_to_the_client()
    {
        IProviderCatalogOperations catalog = StubbedCatalogReads();

        await using WebApplication app = BuildApp(AgentsClientWith(catalog));
        _ = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/providers/",
            queryString: "?includeDisabled=true&expectedProjectionVersion=9").ConfigureAwait(true);

        await catalog.Received(1).ListEntriesAsync(true, "9", Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_catalog_get_forwards_the_expected_capability_version_to_the_client()
    {
        IProviderCatalogOperations catalog = StubbedCatalogReads();

        await using WebApplication app = BuildApp(AgentsClientWith(catalog));
        _ = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/providers/{providerId}/{modelId}",
            queryString: "?expectedCapabilityVersion=2",
            ("providerId", "openai"),
            ("modelId", "gpt-4o")).ConfigureAwait(true);

        await catalog.Received(1).GetEntryAsync("openai", "gpt-4o", 2, Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Tenant_decision_http_route_forwards_retry_and_correlation_headers()
    {
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        catalog.DecideDataHandlingAsync(Arg.Any<DecideProviderDataHandling>(),
                Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<ProviderCatalogCommandAcceptance>>(
                AgentOperationResult<ProviderCatalogCommandAcceptance>.Succeeded(
                    new("openai", "gpt-4o", MessageId, CorrelationId, AgentSetupTruthState.Submitted))));
        await using WebApplication app = BuildHttpApp(AgentsClientWith(catalog));
        await app.StartAsync();
        var terms = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1);
        var decision = new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1, terms, default);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            "/api/agents/operations/providers/tenant/data-handling")
        {
            Content = JsonContent.Create(decision),
        };
        request.Headers.Add("X-Correlation-ID", CorrelationId);
        request.Headers.Add("Idempotency-Key", MessageId);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request);

        response.EnsureSuccessStatusCode();
        await catalog.Received(1).DecideDataHandlingAsync(Arg.Any<DecideProviderDataHandling>(),
            Arg.Is<AgentOperationOptions?>(options => options != null
                && options.CorrelationId == CorrelationId && options.IdempotencyKey == MessageId),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("enable")]
    [InlineData("disable")]
    [InlineData("tenant-enablement")]
    public async Task Governance_write_http_routes_forward_retry_and_correlation_headers(string write)
    {
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        var accepted = new ValueTask<AgentOperationResult<ProviderCatalogCommandAcceptance>>(
            AgentOperationResult<ProviderCatalogCommandAcceptance>.Succeeded(
                new("openai", "gpt-4o", MessageId, CorrelationId, AgentSetupTruthState.Submitted)));
        catalog.CreateEntryAsync(default!, default, default).ReturnsForAnyArgs(accepted);
        catalog.UpdateEntryAsync(default!, default, default).ReturnsForAnyArgs(accepted);
        catalog.EnableEntryAsync(default!, default, default).ReturnsForAnyArgs(accepted);
        catalog.DisableEntryAsync(default!, default, default).ReturnsForAnyArgs(accepted);
        catalog.SetTenantEnablementAsync(default!, default, default).ReturnsForAnyArgs(accepted);
        await using WebApplication app = BuildHttpApp(AgentsClientWith(catalog));
        await app.StartAsync();
        var terms = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1);
        var timeout = new ProviderModelTimeoutPolicy(30_000, 3);
        var pricing = new ProviderModelPricing("USD", 0.002m, 0.008m, 1);
        (HttpMethod method, string path, object body) = write switch
        {
            "create" => (HttpMethod.Post, "", (object)new CreateProviderModelEntry("openai", "gpt-4o", "GPT-4o", true,
                true, 128_000, 16_000, timeout, ProviderModelCapabilityFlags.Streaming, "cfg", pricing, terms)),
            "update" => (HttpMethod.Put, "", new UpdateProviderModelEntry("openai", "gpt-4o", "GPT-4o", true,
                128_000, 16_000, timeout, ProviderModelCapabilityFlags.Streaming, "cfg", pricing, 1, terms)),
            "enable" => (HttpMethod.Post, "/enable", new EnableProviderModelEntry("openai", "gpt-4o", 0)),
            "disable" => (HttpMethod.Post, "/disable", new DisableProviderModelEntry("openai", "gpt-4o", 0)),
            _ => (HttpMethod.Post, "/tenant/enablement", new SetTenantProviderModelEnablement("acme", "openai",
                "gpt-4o", true, 0, null)),
        };
        using var request = new HttpRequestMessage(method, "/api/agents/operations/providers" + path)
        {
            Content = JsonContent.Create(body, body.GetType()),
        };
        request.Headers.Add("X-Correlation-ID", CorrelationId);
        request.Headers.Add("Idempotency-Key", MessageId);

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request);

        response.EnsureSuccessStatusCode();
        AgentOperationOptions? forwarded = catalog.ReceivedCalls().ShouldHaveSingleItem().GetArguments()[1]
            .ShouldBeOfType<AgentOperationOptions>();
        forwarded.CorrelationId.ShouldBe(CorrelationId);
        forwarded.IdempotencyKey.ShouldBe(MessageId);
    }

    [Fact]
    public async Task A_setup_read_without_a_version_asks_for_the_currently_projected_truth()
    {
        IAgentAdministrationOperations administration = StubbedSetupReads();

        await using WebApplication app = BuildApp(AgentsClientWith(administration));
        string json = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/agents/{agentId}/configuration",
            queryString: null,
            ("agentId", "agent-1")).ConfigureAwait(true);

        await administration.Received(1).GetConfigurationAsync("agent-1", null, Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>());

        // A read the client could not satisfy still carries no setup payload over the wire (AC4).
        json.ShouldContain("\"setup\":null");
    }

    private static IAgentAdministrationOperations StubbedSetupReads()
    {
        IAgentAdministrationOperations administration = Substitute.For<IAgentAdministrationOperations>();
        administration
            .GetStatusAsync("agent-1", Arg.Any<int?>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentSetupResult>>(
                AgentOperationResult<AgentSetupResult>.Succeeded(AgentSetupResult.NotFound())));
        administration
            .GetConfigurationAsync("agent-1", Arg.Any<int?>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentSetupResult>>(
                AgentOperationResult<AgentSetupResult>.Succeeded(AgentSetupResult.NotFound())));
        return administration;
    }

    private static IAgentsClient AgentsClientWith(IAgentAdministrationOperations administration)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        client.AgentAdministration.Returns(administration);
        return client;
    }

    private static IAgentsClient AgentsClientWith(IProviderCatalogOperations catalog)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        client.ProviderCatalog.Returns(catalog);
        return client;
    }

    private static IProviderCatalogOperations StubbedCatalogReads()
    {
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        catalog
            .ListEntriesAsync(Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<ProviderCatalogInspectionResult>>(
                AgentOperationResult<ProviderCatalogInspectionResult>.Succeeded(ProviderCatalogInspectionResult.NotFound())));
        catalog
            .GetEntryAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<ProviderCatalogInspectionResult>>(
                AgentOperationResult<ProviderCatalogInspectionResult>.Succeeded(ProviderCatalogInspectionResult.NotFound())));
        return catalog;
    }

    private static bool HasExpectedCommandOptions(
        AgentOperationOptions? options,
        int? expectedConfigurationVersion = null)
        => options is
        {
            IdempotencyKey: MessageId,
            CorrelationId: CorrelationId,
        }
        && options.ExpectedConfigurationVersion == expectedConfigurationVersion;

    private static async Task SendWriteAsync(HttpClient client, HttpMethod method, string path, object command)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(command),
        };
        request.Headers.Add("Idempotency-Key", MessageId);
        request.Headers.Add("X-Correlation-ID", CorrelationId);
        if (path.EndsWith("/activate", StringComparison.Ordinal))
        {
            request.Headers.Add("X-Expected-Configuration-Version", "3");
        }

        using HttpResponseMessage response = await client.SendAsync(request).ConfigureAwait(true);
        response.EnsureSuccessStatusCode();
    }

    private static (HttpMethod Method, string Path, object Command)[] SetupWriteRequests()
        =>
        [
            (HttpMethod.Post, "/api/agents/operations/agents/agent-1", new CreateAgent("tenant-from-body", "hexa", null, "instructions long enough to be valid")),
            (HttpMethod.Put, "/api/agents/operations/agents/agent-1", new UpdateAgentConfiguration("hexa", null, "instructions long enough to be valid")),
            (HttpMethod.Post, "/api/agents/operations/agents/agent-1/response-mode", new ConfigureAgentResponseMode(AgentResponseMode.Confirmation)),
            (HttpMethod.Post, "/api/agents/operations/agents/agent-1/activate", new ActivateAgent()),
            (HttpMethod.Post, "/api/agents/operations/agents/agent-1/disable", new DisableAgent()),
        ];

    private static async Task AssertNoSetupWriteWasInvokedAsync(IAgentAdministrationOperations administration)
    {
        await administration.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!, default, default);
        await administration.DidNotReceiveWithAnyArgs().UpdateConfigurationAsync(default!, default!, default, default);
        await administration.DidNotReceiveWithAnyArgs().ConfigureResponseModeAsync(default!, default!, default, default);
        await administration.DidNotReceiveWithAnyArgs().ActivateAsync(default!, default!, default, default);
        await administration.DidNotReceiveWithAnyArgs().DisableAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Launch_readiness_status_endpoint_returns_client_result_json()
    {
        var view = new AgentLaunchReadinessView(
            [],
            [],
            CostControlPosture.Budgets,
            LaunchReadinessVersion: 1,
            HasContentSafetyPolicy: true,
            HasContextPolicy: true,
            ProductionLikeGenerationEnabled: false,
            [AgentLaunchReadinessBlocker.MissingLaunchMetrics]);
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentStatusOperations status = Substitute.For<IAgentStatusOperations>();
        status.GetAgentLaunchReadinessAsync("agent-1", Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentLaunchReadinessView>>(
                AgentOperationResult<AgentLaunchReadinessView>.Succeeded(view)));
        client.Status.Returns(status);

        await using WebApplication app = BuildApp(client);
        string json = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/status/agents/{agentId}/launch-readiness",
            ("agentId", "agent-1")).ConfigureAwait(true);

        json.ShouldContain("\"status\":\"Succeeded\"");
        json.ShouldContain("MissingLaunchMetrics");
    }

    [Fact]
    public async Task Launch_readiness_status_endpoint_fails_closed_without_leaking_internal_text()
    {
        await using WebApplication app = BuildApp(AgentsClient.Unavailable());
        string json = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/status/agents/{agentId}/launch-readiness",
            ("agentId", "agent-1")).ConfigureAwait(true);

        json.ShouldContain("\"status\":\"Unavailable\"");
        json.ShouldContain("\"code\":\"Unavailable\"");
        foreach (string poison in _poisonValues)
        {
            json.ShouldNotContain(poison, Case.Insensitive);
        }
    }

    [Fact]
    public async Task Default_client_maps_launch_readiness_commands_to_structured_unavailable_never_success()
    {
        IAgentsClient client = AgentsClient.Unavailable();

        AgentOperationResult record = await client.AgentAdministration.RecordLaunchReadinessAsync(
            new RecordAgentLaunchReadiness(new AgentLaunchReadiness([], [], CostControlPosture.Budgets, null, "full-conversation-v1")));
        AgentOperationResult enable = await client.AgentAdministration.EnableProductionLikeGenerationAsync(new EnableProductionLikeGeneration());

        // Fail-closed: a deferred binding is Unavailable, never Succeeded — pending/blocked is never success (AD-12).
        record.Status.ShouldBe(AgentOperationStatus.Unavailable);
        enable.Status.ShouldBe(AgentOperationStatus.Unavailable);
        record.Error.ShouldNotBeNull();
        record.Error.Message.ShouldNotContain("DeferredAgentCommandDispatcher", Case.Sensitive);
    }

    [Fact]
    public async Task Operation_status_endpoint_returns_client_result_json()
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentStatusOperations status = Substitute.For<IAgentStatusOperations>();
        status.GetAgentReadinessAsync("agent-1", Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentReadinessStatus>>(
                AgentOperationResult<AgentReadinessStatus>.Succeeded(AgentReadinessStatus.Callable)));
        client.Status.Returns(status);

        await using WebApplication app = BuildApp(client);
        string json = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/status/agents/{agentId}/readiness",
            ("agentId", "agent-1")).ConfigureAwait(true);

        json.ShouldContain("\"status\":\"Succeeded\"");
        json.ShouldContain("\"value\":\"Callable\"");
        json.ShouldNotContain("\"value\":\"Checking\"");
    }

    [Fact]
    public async Task Operation_status_endpoint_preserves_validation_failure_shape()
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentStatusOperations status = Substitute.For<IAgentStatusOperations>();
        status.GetCallStatusAsync("interaction-1", Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentCallOperationStatus>>(
                AgentOperationResult<AgentCallOperationStatus>.Failed(AgentOperationErrorCode.ValidationFailed)));
        client.Status.Returns(status);

        await using WebApplication app = BuildApp(client);
        string json = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/status/interactions/{agentInteractionId}/call",
            ("agentInteractionId", "interaction-1")).ConfigureAwait(true);

        json.ShouldContain("\"status\":\"ValidationFailed\"");
        json.ShouldContain("\"code\":\"ValidationFailed\"");
        json.ShouldContain("\"message\":\"The operation request is invalid.\"");
    }

    [Fact]
    public async Task Operation_status_endpoint_does_not_leak_internal_failure_text()
    {
        await using WebApplication app = BuildApp(AgentsClient.Unavailable());
        string json = await InvokeEndpointAsync(
            app,
            "/api/agents/operations/status/interactions/{agentInteractionId}/audit",
            ("agentInteractionId", "interaction-1")).ConfigureAwait(true);

        json.ShouldContain("\"status\":\"Unavailable\"");
        json.ShouldContain("\"code\":\"Unavailable\"");
        foreach (string poison in _poisonValues)
        {
            json.ShouldNotContain(poison, Case.Insensitive);
        }
    }

    [Fact]
    public async Task Default_operation_client_maps_deferred_paths_to_structured_unavailable()
    {
        IAgentsClient client = AgentsClient.Unavailable();

        AgentOperationResult<AuditAvailabilityStatus> result =
            await client.Status.GetAuditAvailabilityAsync("interaction-1");

        result.Status.ShouldBe(AgentOperationStatus.Unavailable);
        result.Error.ShouldNotBeNull();
        result.Error.Message.ShouldNotContain("DeferredAgentCommandDispatcher", Case.Sensitive);
        result.Error.Message.ShouldNotContain("StackTrace", Case.Sensitive);
    }

    private static WebApplication BuildApp(IAgentsClient client)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.Services.AddSingleton(client);

        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();

        return app;
    }

    private static WebApplication BuildHttpApp(IAgentsClient client)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>(Substitute.For<Hexalith.Agents.Server.Ports.IAgentDependencyAvailability>());
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(client);

        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();
        return app;
    }

    private static Task<string> InvokeEndpointAsync(
        WebApplication app,
        string routePattern,
        params (string Key, string Value)[] routeValues)
        => InvokeEndpointAsync(app, routePattern, queryString: null, routeValues);

    private static async Task<string> InvokeEndpointAsync(
        WebApplication app,
        string routePattern,
        string? queryString,
        params (string Key, string Value)[] routeValues)
    {
        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == routePattern
                && endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains(HttpMethods.Get) == true);

        await using MemoryStream body = new();
        DefaultHttpContext context = new()
        {
            RequestServices = app.Services,
            Response =
            {
                Body = body,
            },
        };

        context.Request.Method = HttpMethods.Get;
        if (queryString is { Length: > 0 })
        {
            context.Request.QueryString = new QueryString(queryString);
        }

        foreach ((string key, string value) in routeValues)
        {
            context.Request.RouteValues[key] = value;
        }

        await endpoint.RequestDelegate!(context).ConfigureAwait(true);
        // HTTP mappings are exercised through TestServer by OperationHttpStatusesPreserveTypedBodiesAndCorrelation.

        body.Position = 0;
        using StreamReader reader = new(body);
        return await reader.ReadToEndAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(4, "ReportingOnlyMonitoring")]
    [InlineData(5, "AcceptedLaunchRisk")]
    public async Task SubstitutedReadinessTransportPreservesHistoricalPostureAndProhibitedBlocker(int ordinal, string name)
    {
        // Transport compatibility only: a substitute does not establish live authoritative readiness.
        var view = new AgentLaunchReadinessView([], [], (CostControlPosture)ordinal, 7, true, true, true,
            [AgentLaunchReadinessBlocker.ProhibitedCostControlPosture]);
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentStatusOperations status = Substitute.For<IAgentStatusOperations>();
        status.GetAgentLaunchReadinessAsync("agent-1", Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentLaunchReadinessView>>(
                AgentOperationResult<AgentLaunchReadinessView>.Succeeded(view)));
        client.Status.Returns(status);
        await using WebApplication app = BuildApp(client);
        string json = await InvokeEndpointAsync(app,
            "/api/agents/operations/status/agents/{agentId}/launch-readiness", ("agentId", "agent-1")).ConfigureAwait(true);
        json.ShouldContain(name);
        json.ShouldContain("ProhibitedCostControlPosture");
        json.ShouldContain("\"productionLikeGenerationEnabled\":true");
    }

    [Fact]
    public void Catalog_and_setup_read_handlers_declare_optional_correlation_header_for_endpoint_metadata()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IAgentDependencyAvailability>(Substitute.For<IAgentDependencyAvailability>());
        builder.Services.AddSingleton(AgentsClient.Unavailable());
        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();

        string[] readSuffixes =
        [
            "/providers/tenant",
            "/providers/tenant/{providerId}/{modelId}",
            "/providers/tenant/{tenantId}/enablement/{providerId}/{modelId}",
            "/providers/",
            "/providers/{providerId}/{modelId}",
            "/agents/{agentId}/status",
            "/agents/{agentId}/configuration",
        ];
        string[] expectedReadPatterns = readSuffixes
            .SelectMany(suffix => new[] { "/api/agents/operations" + suffix, "/api/v1/agents/operations" + suffix })
            .Append("/api/v1/agents/operations/providers/commands/{targetTenantId}/{messageId}")
            .ToArray();
        RouteEndpoint[] readEndpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => expectedReadPatterns.Contains(endpoint.RoutePattern.RawText)
                && endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(HttpMethods.Get) == true)
            .ToArray();

        readEndpoints.Length.ShouldBe(15);
        var nullabilityContext = new NullabilityInfoContext();
        foreach (RouteEndpoint endpoint in readEndpoints)
        {
            AssertOptionalHeaderParameter(endpoint, "X-Correlation-ID", nullabilityContext);
        }

        (string Suffix, string Method)[] catalogWriteSpecs =
        [
            ("/providers/", HttpMethods.Post),
            ("/providers/", HttpMethods.Put),
            ("/providers/enable", HttpMethods.Post),
            ("/providers/disable", HttpMethods.Post),
            ("/providers/tenant/enablement", HttpMethods.Post),
            ("/providers/tenant/data-handling", HttpMethods.Post),
        ];
        (string Pattern, string Method)[] expectedCatalogWrites = catalogWriteSpecs
            .SelectMany(spec => new[]
            {
                ("/api/agents/operations" + spec.Suffix, spec.Method),
                ("/api/v1/agents/operations" + spec.Suffix, spec.Method),
            })
            .ToArray();
        RouteEndpoint[] catalogWriteEndpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => expectedCatalogWrites.Any(expected =>
                endpoint.RoutePattern.RawText == expected.Pattern
                && endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(expected.Method) == true))
            .ToArray();

        catalogWriteEndpoints.Length.ShouldBe(12);
        foreach (RouteEndpoint endpoint in catalogWriteEndpoints)
        {
            AssertOptionalHeaderParameter(endpoint, "X-Correlation-ID", nullabilityContext);
            AssertOptionalHeaderParameter(endpoint, "Idempotency-Key", nullabilityContext);
        }
    }

    [Theory]
    [InlineData("/api/v1/agents/operations", "canonical")]
    [InlineData("/api/v1/agents/operations", "omitted")]
    [InlineData("/api/v1/agents/operations", "malformed")]
    [InlineData("/api/v1/agents/operations", "blank")]
    [InlineData("/api/v1/agents/operations", "duplicate")]
    [InlineData("/api/agents/operations", "canonical")]
    [InlineData("/api/agents/operations", "omitted")]
    [InlineData("/api/agents/operations", "malformed")]
    [InlineData("/api/agents/operations", "blank")]
    [InlineData("/api/agents/operations", "duplicate")]
    public async Task Catalog_and_setup_read_http_routes_forward_correlation_header_values(string prefix, string headerMode)
    {
        IProviderCatalogOperations catalog = Substitute.For<IProviderCatalogOperations>();
        catalog.ListTenantEntriesAsync(Arg.Any<bool>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<TenantProviderCatalogInspectionResult>>(
                AgentOperationResult<TenantProviderCatalogInspectionResult>.Succeeded(
                    new(ProviderCatalogInspectionStatus.Success, []))));
        catalog.GetTenantEntryAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<TenantProviderCatalogInspectionResult>>(
                AgentOperationResult<TenantProviderCatalogInspectionResult>.Succeeded(
                    new(ProviderCatalogInspectionStatus.EntryNotFound, []))));
        catalog.GetTenantEnablementAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<TenantProviderEnablementInspectionResult>>(
                AgentOperationResult<TenantProviderEnablementInspectionResult>.Succeeded(
                    new(ProviderCatalogInspectionStatus.EntryNotFound, null, null))));
        catalog.ListEntriesAsync(Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<ProviderCatalogInspectionResult>>(
                AgentOperationResult<ProviderCatalogInspectionResult>.Succeeded(ProviderCatalogInspectionResult.NotFound())));
        catalog.GetEntryAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int?>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<ProviderCatalogInspectionResult>>(
                AgentOperationResult<ProviderCatalogInspectionResult>.Succeeded(ProviderCatalogInspectionResult.NotFound())));
        catalog.GetCommandWriteOutcomeAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<AgentOperationOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentOperationResult<AgentSetupWriteOutcome>>(
                AgentOperationResult<AgentSetupWriteOutcome>.Succeeded(AgentSetupWriteOutcome.Submitted)));
        IAgentAdministrationOperations administration = StubbedSetupReads();

        IAgentsClient client = Substitute.For<IAgentsClient>();
        client.ProviderCatalog.Returns(catalog);
        client.AgentAdministration.Returns(administration);

        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient http = app.GetTestClient();

        List<(string Path, HttpStatusCode ExpectedStatus)> routes =
        [
            ("/providers/tenant?includeDisabled=false", HttpStatusCode.OK),
            ("/providers/tenant/openai/gpt-4o", HttpStatusCode.NotFound),
            ("/providers/tenant/acme/enablement/openai/gpt-4o", HttpStatusCode.NotFound),
            ("/providers/?includeDisabled=false", HttpStatusCode.NotFound),
            ("/providers/openai/gpt-4o", HttpStatusCode.NotFound),
            ("/agents/agent-1/status", HttpStatusCode.NotFound),
            ("/agents/agent-1/configuration", HttpStatusCode.NotFound),
        ];
        if (prefix == "/api/v1/agents/operations")
        {
            routes.Add(($"/providers/commands/system/{MessageId}", HttpStatusCode.Accepted));
        }

        foreach ((string path, HttpStatusCode expectedStatus) in routes)
        {
            catalog.ClearReceivedCalls();
            administration.ClearReceivedCalls();
            using var request = new HttpRequestMessage(HttpMethod.Get, prefix + path);
            ApplyCorrelationHeader(request, headerMode);

            using HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(true);
            response.StatusCode.ShouldBe(expectedStatus, prefix + path);

            object?[] arguments = (path.StartsWith("/providers/", StringComparison.Ordinal)
                ? catalog.ReceivedCalls().ShouldHaveSingleItem()
                : administration.ReceivedCalls().ShouldHaveSingleItem()).GetArguments();
            AgentOperationOptions? forwarded = arguments.OfType<AgentOperationOptions>().SingleOrDefault();
            switch (headerMode)
            {
                case "omitted":
                    forwarded.ShouldBeNull(prefix + path);
                    break;
                case "canonical":
                    forwarded.ShouldNotBeNull(prefix + path).CorrelationId.ShouldBe(CorrelationId, prefix + path);
                    break;
                case "malformed":
                    forwarded.ShouldNotBeNull(prefix + path).CorrelationId.ShouldBe("not-a-ulid", prefix + path);
                    break;
                case "blank":
                    forwarded.ShouldNotBeNull(prefix + path).CorrelationId.ShouldBe(" ", prefix + path);
                    break;
                case "duplicate":
                    forwarded.ShouldNotBeNull(prefix + path).CorrelationId.ShouldNotBeNull(prefix + path).ShouldContain(",");
                    break;
            }
        }
    }

    [Theory]
    [InlineData("/api/v1/agents/operations", "authorized", "canonical", 200, CorrelationId)]
    [InlineData("/api/v1/agents/operations", "authorized", "omitted", 200, null)]
    [InlineData("/api/v1/agents/operations", "authorized", "malformed", 400, null)]
    [InlineData("/api/v1/agents/operations", "authorized", "lowercase", 400, null)]
    [InlineData("/api/v1/agents/operations", "authorized", "blank", 400, null)]
    [InlineData("/api/v1/agents/operations", "authorized", "duplicate", 400, null)]
    [InlineData("/api/v1/agents/operations", "unauthorized", "canonical", 403, CorrelationId)]
    [InlineData("/api/v1/agents/operations", "unauthorized", "malformed", 403, null)]
    [InlineData("/api/v1/agents/operations", "unauthorized", "blank", 403, null)]
    [InlineData("/api/agents/operations", "authorized", "canonical", 200, CorrelationId)]
    [InlineData("/api/agents/operations", "authorized", "omitted", 200, null)]
    [InlineData("/api/agents/operations", "authorized", "malformed", 400, null)]
    [InlineData("/api/agents/operations", "authorized", "blank", 400, null)]
    [InlineData("/api/agents/operations", "authorized", "duplicate", 400, null)]
    [InlineData("/api/agents/operations", "unauthorized", "canonical", 403, CorrelationId)]
    [InlineData("/api/agents/operations", "unauthorized", "malformed", 403, null)]
    [InlineData("/api/agents/operations", "unauthorized", "blank", 403, null)]
    public async Task Catalog_and_setup_read_http_routes_enforce_end_to_end_correlation_and_authorization_precedence(
        string prefix, string authMode, string headerMode, int expectedStatus, string? expectedCorrelation)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        var validity = new AgentAuthorityValidity(clock, now, now.AddMinutes(5));
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => authMode == "authorized"
                ? new AgentAdministrationContext(
                    call.ArgAt<bool>(0) ? ProviderCatalogIdentity.PlatformTenantId : "acme",
                    "actor-1",
                    IsAgentsAdmin: !call.ArgAt<bool>(0),
                    IsPlatformOperator: call.ArgAt<bool>(0)) { Authority = validity }
                : new AgentAdministrationContext("acme", "user-1", IsAgentsAdmin: false, IsPlatformOperator: false));

        IReadModelStore store = Substitute.For<IReadModelStore>();
        string entryId = ProviderCatalogIdentity.EntryId("openai", "gpt-4o");
        var platformModel = new ProviderCatalogReadModel
        {
            CatalogId = ProviderCatalogIdentity.PlatformTenantId,
            TenantId = ProviderCatalogIdentity.PlatformTenantId,
            Entries =
            [
                new ProviderCatalogEntryView(
                    "openai",
                    "gpt-4o",
                    "OpenAI GPT-4o",
                    ProviderModelStatus.Enabled,
                    SupportsTextGeneration: true,
                    128_000,
                    16_000,
                    new ProviderModelTimeoutPolicy(30_000, 3),
                    ProviderModelCapabilityFlags.Streaming,
                    ProviderConfigurationState.Configured,
                    "cfg-openai-gpt4o",
                    IsSelectableForNewActiveUse: true,
                    CapabilityVersion: 1,
                    new ProviderModelPricing("USD", 0.002m, 0.008m, 1),
                    new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1)),
            ],
            LastSequenceNumber = 1,
            StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal) { [entryId] = 1 },
            ProjectedAt = now,
            ProjectionVersion = "1",
        };
        var tenantModel = new TenantProviderEnablementReadModel { LastSequenceNumber = 1, ProjectionVersion = "1" };
        tenantModel.State.Apply(new Hexalith.Agents.Contracts.ProviderCatalog.Events.TenantProviderModelEnablementSet(
            "acme", "openai", "gpt-4o", true, 1, "operator", null));
        store.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<ProviderCatalogReadModel>(platformModel, null));
        store.GetAsync<TenantProviderEnablementReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<TenantProviderEnablementReadModel>(tenantModel, null));
        store.GetAsync<AgentSetupReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<AgentSetupReadModel>(new AgentSetupReadModel
            {
                TenantId = "acme",
                AgentId = "agent-1",
                DisplayName = "hexa",
                IsCreated = true,
                ConfigurationVersion = 1,
                ProjectionVersion = "1",
            }, null));

        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest req = call.Arg<StreamReadRequest>();
                return new StreamReadPage(req.Tenant, req.Domain, req.AggregateId, [],
                    new StreamReadMetadata(req.FromSequence, null, null, 1, 0, false, null));
            });

        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        IAgentsClient liveClient = BuildLiveReadClient(contextProvider, store, gateway, clock, statusReader);
        await using WebApplication app = BuildHttpApp(liveClient);
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient http = app.GetTestClient();

        string[] paths =
        [
            "/providers/tenant?includeDisabled=false",
            "/providers/tenant/openai/gpt-4o",
            "/providers/tenant/acme/enablement/openai/gpt-4o",
            "/providers/?includeDisabled=false",
            "/providers/openai/gpt-4o",
            "/agents/agent-1/status",
            "/agents/agent-1/configuration",
        ];

        foreach (string path in paths)
        {
            store.ClearReceivedCalls();
            gateway.ClearReceivedCalls();
            statusReader.ClearReceivedCalls();
            using var request = new HttpRequestMessage(HttpMethod.Get, prefix + path);
            ApplyCorrelationHeader(request, headerMode);

            using HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(true);

            ((int)response.StatusCode).ShouldBe(expectedStatus, prefix + path);

            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
            using JsonDocument document = JsonDocument.Parse(body);
            ReadCorrelationId(document).ShouldBe(expectedCorrelation, prefix + path);

            if (expectedStatus == 400)
            {
                AssertErrorCode(document, nameof(AgentOperationErrorCode.ValidationFailed), prefix + path);
                store.ReceivedCalls().ShouldBeEmpty();
                gateway.ReceivedCalls().ShouldBeEmpty();
                statusReader.ReceivedCalls().ShouldBeEmpty();
                body.ShouldNotContain("not-a-ulid");
                body.ShouldNotContain(CorrelationId.ToLowerInvariant(), Case.Sensitive);
                if (headerMode == "duplicate")
                {
                    body.ShouldNotContain(CorrelationId, Case.Sensitive);
                }
            }
            else if (expectedStatus == 403)
            {
                AssertNotAuthorizedInspectionValue(document, prefix + path);
                store.ReceivedCalls().ShouldBeEmpty();
                gateway.ReceivedCalls().ShouldBeEmpty();
                statusReader.ReceivedCalls().ShouldBeEmpty();
                body.ShouldNotContain("not-a-ulid");
                body.ShouldNotContain(CorrelationId.ToLowerInvariant(), Case.Sensitive);
            }
        }
    }

    [Theory]
    [InlineData("/api/v1/agents/operations/providers/?includeDisabled=false", "", "canonical", CorrelationId)]
    [InlineData("/api/v1/agents/operations/providers/openai/gpt-4o", "   ", "malformed", null)]
    [InlineData("/api/agents/operations/providers/?includeDisabled=false", "", "malformed", null)]
    [InlineData("/api/agents/operations/providers/openai/gpt-4o", "   ", "canonical", CorrelationId)]
    public async Task Blank_actor_platform_operator_is_denied_on_catalog_http_reads_before_store_access(
        string path, string actorUserId, string headerMode, string? expectedCorrelation)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(true, Arg.Any<CancellationToken>())
            .Returns(new AgentAdministrationContext(
                ProviderCatalogIdentity.PlatformTenantId,
                actorUserId,
                IsAgentsAdmin: false,
                IsPlatformOperator: true)
            {
                Authority = new AgentAuthorityValidity(clock, now, now.AddMinutes(5)),
            });

        IReadModelStore store = Substitute.For<IReadModelStore>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        await using WebApplication app = BuildHttpApp(BuildLiveReadClient(contextProvider, store, gateway, clock, statusReader));
        await app.StartAsync().ConfigureAwait(true);

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        ApplyCorrelationHeader(request, headerMode);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request).ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(body);
        AssertNotAuthorizedInspectionValue(document, path);
        ReadCorrelationId(document).ShouldBe(expectedCorrelation, path);
        body.ShouldNotContain("not-a-ulid");
        store.ReceivedCalls().ShouldBeEmpty();
        gateway.ReceivedCalls().ShouldBeEmpty();
        statusReader.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/agents/operations", true, 400)]
    [InlineData("/api/v1/agents/operations", false, 403)]
    [InlineData("/api/agents/operations", true, 400)]
    [InlineData("/api/agents/operations", false, 403)]
    public async Task Provider_catalog_write_http_routes_reject_blank_identity_headers_without_dispatch(
        string prefix, bool authorized, int expectedStatus)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        var validity = new AgentAuthorityValidity(clock, now, now.AddMinutes(5));
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => authorized
                ? new AgentAdministrationContext(
                    call.ArgAt<bool>(0) ? ProviderCatalogIdentity.PlatformTenantId : "acme",
                    "actor-1",
                    IsAgentsAdmin: !call.ArgAt<bool>(0),
                    IsPlatformOperator: call.ArgAt<bool>(0)) { Authority = validity }
                : new AgentAdministrationContext("acme", "user-1", IsAgentsAdmin: false, IsPlatformOperator: false));

        IReadModelStore store = Substitute.For<IReadModelStore>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        statusReader.SupportsScope(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        await using WebApplication app = BuildHttpApp(BuildLiveReadClient(contextProvider, store, gateway, clock, statusReader));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient http = app.GetTestClient();

        string expectedErrorCode = expectedStatus == 400
            ? nameof(AgentOperationErrorCode.ValidationFailed)
            : nameof(AgentOperationErrorCode.NotAuthorized);

        foreach ((HttpMethod method, string path, object command) in ProviderCatalogWriteRequests())
        {
            foreach ((string blankHeader, string? correlation) in new (string, string?)[]
            {
                ("X-Correlation-ID", null),
                ("Idempotency-Key", null),
                ("Idempotency-Key", CorrelationId),
            })
            {
                store.ClearReceivedCalls();
                gateway.ClearReceivedCalls();
                statusReader.ClearReceivedCalls();

                using var request = new HttpRequestMessage(method, prefix + "/providers" + path)
                {
                    Content = JsonContent.Create(command, command.GetType()),
                };
                request.Headers.TryAddWithoutValidation(blankHeader, " ").ShouldBeTrue();
                if (correlation is not null)
                {
                    request.Headers.TryAddWithoutValidation("X-Correlation-ID", correlation).ShouldBeTrue();
                }
                using HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(true);

                string contextLabel = $"{prefix}/providers{path} ({blankHeader}, auth={authorized}, has correlation={correlation is not null})";
                ((int)response.StatusCode).ShouldBe(expectedStatus, contextLabel);
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
                using JsonDocument document = JsonDocument.Parse(body);
                AssertErrorCode(document, expectedErrorCode, contextLabel);
                ReadCorrelationId(document).ShouldBe(correlation, contextLabel);
                store.ReceivedCalls().ShouldBeEmpty();
                gateway.ReceivedCalls().ShouldBeEmpty();
                if (!authorized)
                {
                    statusReader.ReceivedCalls().ShouldBeEmpty();
                }
            }
        }
    }

    [Fact]
    public async Task Platform_catalog_http_write_validates_identities_before_unsupported_status_scope()
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(true, Arg.Any<CancellationToken>())
            .Returns(new AgentAdministrationContext(ProviderCatalogIdentity.PlatformTenantId, "operator",
                IsAgentsAdmin: false, IsPlatformOperator: true)
            {
                Authority = new AgentAuthorityValidity(clock, now, now.AddMinutes(5)),
            });
        IReadModelStore store = Substitute.For<IReadModelStore>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        await using WebApplication app = BuildHttpApp(BuildLiveReadClient(contextProvider, store, gateway, clock, statusReader));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient http = app.GetTestClient();

        foreach ((string correlation, string key, bool valid, string? echoed) in
            new (string, string, bool, string?)[]
            {
                ("malformed", MessageId, false, null),
                (CorrelationId, "malformed", false, CorrelationId),
                (CorrelationId, MessageId, true, CorrelationId),
            })
        {
            statusReader.ClearReceivedCalls();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/agents/operations/providers/enable")
            {
                Content = JsonContent.Create(new EnableProviderModelEntry("openai", "gpt-4o", 0)),
            };
            request.Headers.Add("X-Correlation-ID", correlation);
            request.Headers.Add("Idempotency-Key", key);

            using HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(true);

            response.StatusCode.ShouldBe(valid ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.BadRequest);
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
            using JsonDocument document = JsonDocument.Parse(body);
            AssertErrorCode(document, valid ? nameof(AgentOperationErrorCode.Unavailable) : nameof(AgentOperationErrorCode.ValidationFailed),
                correlation + "/" + key);
            ReadCorrelationId(document).ShouldBe(echoed);
            if (valid)
            {
                statusReader.Received(1).SupportsScope("system", "provider-catalog");
                statusReader.ReceivedCalls().ShouldHaveSingleItem();
            }
            else
            {
                statusReader.ReceivedCalls().ShouldBeEmpty();
            }
        }

        store.ReceivedCalls().ShouldBeEmpty();
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, 400)]
    [InlineData(false, 403)]
    public async Task Versioned_command_outcome_route_rejects_blank_correlation_header_without_status_read(
        bool authorized, int expectedStatus)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(true, Arg.Any<CancellationToken>())
            .Returns(authorized
                ? new AgentAdministrationContext(
                    ProviderCatalogIdentity.PlatformTenantId,
                    "actor-1",
                    IsAgentsAdmin: false,
                    IsPlatformOperator: true) { Authority = new AgentAuthorityValidity(clock, now, now.AddMinutes(5)) }
                : new AgentAdministrationContext("acme", "user-1", IsAgentsAdmin: false, IsPlatformOperator: false));

        IReadModelStore store = Substitute.For<IReadModelStore>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        await using WebApplication app = BuildHttpApp(BuildLiveReadClient(contextProvider, store, gateway, clock, statusReader));
        await app.StartAsync().ConfigureAwait(true);

        using var request = new HttpRequestMessage(HttpMethod.Get,
            "/api/v1/agents/operations/providers/commands/system/" + MessageId);
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", " ").ShouldBeTrue();
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request).ConfigureAwait(true);

        ((int)response.StatusCode).ShouldBe(expectedStatus);
        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(body);
        AssertErrorCode(
            document,
            expectedStatus == 400
                ? nameof(AgentOperationErrorCode.ValidationFailed)
                : nameof(AgentOperationErrorCode.NotAuthorized),
            "versioned command outcome");
        ReadCorrelationId(document).ShouldBeNull();
        statusReader.ReceivedCalls().ShouldBeEmpty();
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("empty-then-ulid")]
    [InlineData("ulid-then-empty")]
    public async Task Explicit_empty_and_duplicate_empty_ulid_headers_are_rejected_across_all_read_and_write_routes(string valueMode)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        var validity = new AgentAuthorityValidity(clock, now, now.AddMinutes(5));
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => new AgentAdministrationContext(
                call.ArgAt<bool>(0) ? ProviderCatalogIdentity.PlatformTenantId : "acme",
                "actor-1",
                IsAgentsAdmin: !call.ArgAt<bool>(0),
                IsPlatformOperator: call.ArgAt<bool>(0)) { Authority = validity });
        IReadModelStore store = Substitute.For<IReadModelStore>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        statusReader.SupportsScope(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        await using WebApplication app = BuildHttpApp(BuildLiveReadClient(contextProvider, store, gateway, clock, statusReader));
        await app.StartAsync().ConfigureAwait(true);
        TestServer server = app.GetTestServer();

        StringValues correlationValues = BuildRawHeaderValues(valueMode, CorrelationId);
        StringValues idempotencyValues = BuildRawHeaderValues(valueMode, MessageId);

        (string Path, string? QueryString)[] readRoutes =
        [
            ("/api/v1/agents/operations/providers/tenant", "?includeDisabled=false"),
            ("/api/v1/agents/operations/providers/tenant/openai/gpt-4o", null),
            ("/api/v1/agents/operations/providers/tenant/acme/enablement/openai/gpt-4o", null),
            ("/api/v1/agents/operations/providers/", "?includeDisabled=false"),
            ("/api/v1/agents/operations/providers/openai/gpt-4o", null),
            ("/api/v1/agents/operations/providers/commands/system/" + MessageId, null),
            ("/api/v1/agents/operations/agents/agent-1/status", null),
            ("/api/v1/agents/operations/agents/agent-1/configuration", null),
        ];

        foreach ((string path, string? queryString) in readRoutes)
        {
            store.ClearReceivedCalls();
            gateway.ClearReceivedCalls();
            statusReader.ClearReceivedCalls();

            (int statusCode, string responseBody) = await SendRawServerRequestAsync(
                server,
                HttpMethods.Get,
                path,
                queryString,
                jsonBody: null,
                ("X-Correlation-ID", correlationValues)).ConfigureAwait(true);

            string label = $"GET {path} ({valueMode})";
            statusCode.ShouldBe(StatusCodes.Status400BadRequest, label);
            using JsonDocument document = JsonDocument.Parse(responseBody);
            AssertErrorCode(document, nameof(AgentOperationErrorCode.ValidationFailed), label);
            ReadCorrelationId(document).ShouldBeNull(label);
            responseBody.ShouldNotContain(CorrelationId, Case.Sensitive);
            store.ReceivedCalls().ShouldBeEmpty();
            gateway.ReceivedCalls().ShouldBeEmpty();
            statusReader.ReceivedCalls().ShouldBeEmpty();
        }

        foreach ((HttpMethod method, string pathSuffix, object command) in ProviderCatalogWriteRequests())
        {
            string path = "/api/v1/agents/operations/providers" + (string.IsNullOrEmpty(pathSuffix) ? "/" : pathSuffix);
            foreach ((string headerName, StringValues headerValues) in new (string, StringValues)[]
            {
                ("X-Correlation-ID", correlationValues),
                ("Idempotency-Key", idempotencyValues),
            })
            {
                store.ClearReceivedCalls();
                gateway.ClearReceivedCalls();
                statusReader.ClearReceivedCalls();

                (int statusCode, string responseBody) = await SendRawServerRequestAsync(
                    server,
                    method.Method,
                    path,
                    queryString: null,
                    jsonBody: JsonSerializer.SerializeToUtf8Bytes(command, command.GetType(), new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                    (headerName, headerValues)).ConfigureAwait(true);

                string label = $"{method.Method} {path} ({headerName}, {valueMode})";
                statusCode.ShouldBe(StatusCodes.Status400BadRequest, label);
                using JsonDocument document = JsonDocument.Parse(responseBody);
                AssertErrorCode(document, nameof(AgentOperationErrorCode.ValidationFailed), label);
                ReadCorrelationId(document).ShouldBeNull(label);
                responseBody.ShouldNotContain(CorrelationId, Case.Sensitive);
                responseBody.ShouldNotContain(MessageId, Case.Sensitive);
                store.ReceivedCalls().ShouldBeEmpty();
                gateway.ReceivedCalls().ShouldBeEmpty();
            }
        }
    }

    [Theory]
    [InlineData("/api/agents/operations", null)]
    [InlineData("/api/agents/operations", CorrelationId)]
    [InlineData("/api/agents/operations", "")]
    [InlineData("/api/agents/operations", "," + CorrelationId)]
    [InlineData("/api/v1/agents/operations", null)]
    [InlineData("/api/v1/agents/operations", CorrelationId)]
    [InlineData("/api/v1/agents/operations", " ")]
    [InlineData("/api/v1/agents/operations", CorrelationId + ",")]
    public async Task OutOfScopeAdministrationEchoesOnlyCanonicalCorrelationWithoutEffects(string prefix, string? correlation)
    {
        IAgentAdministrationContextProvider context = Substitute.For<IAgentAdministrationContextProvider>();
        IReadModelStore store = Substitute.For<IReadModelStore>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandStatusReader status = Substitute.For<IAgentCommandStatusReader>();
        await using WebApplication app = BuildHttpApp(BuildLiveReadClient(context, store, gateway, TimeProvider.System, status));
        await app.StartAsync().ConfigureAwait(true);
        foreach (string route in new[]
        {
            "/party-link", "/party-link/replace", "/provider-selection", "/approver-policy",
            "/content-safety-policy", "/launch-readiness", "/enable-production-like-generation",
        })
        {
            string path = prefix + "/agents" + route;
            (int statusCode, string body) = await SendRawServerRequestAsync(app.GetTestServer(),
                HttpMethods.Post, path, queryString: null, "{}"u8.ToArray(), CorrelationOnlyTestHeaders(correlation)).ConfigureAwait(true);

            statusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable, path);
            using JsonDocument document = JsonDocument.Parse(body);
            AssertErrorCode(document, nameof(AgentOperationErrorCode.Unavailable), path);
            ReadCorrelationId(document).ShouldBe(correlation == CorrelationId ? CorrelationId : null, path);
        }

        context.ReceivedCalls().ShouldBeEmpty();
        store.ReceivedCalls().ShouldBeEmpty();
        gateway.ReceivedCalls().ShouldBeEmpty();
        status.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/agents/operations", null)]
    [InlineData("/api/agents/operations", CorrelationId)]
    [InlineData("/api/agents/operations", "")]
    [InlineData("/api/agents/operations", "," + CorrelationId)]
    [InlineData("/api/v1/agents/operations", null)]
    [InlineData("/api/v1/agents/operations", CorrelationId)]
    [InlineData("/api/v1/agents/operations", " ")]
    [InlineData("/api/v1/agents/operations", CorrelationId + ",")]
    public async Task InteractionProposalStatusAndAuditRoutesForwardRawCorrelationOnly(string prefix, string? correlation)
    {
        IAgentsClient client = Substitute.For<IAgentsClient>();
        IAgentInteractionOperations interactions = Substitute.For<IAgentInteractionOperations>();
        IProposalWorkflowOperations proposals = Substitute.For<IProposalWorkflowOperations>();
        IAgentStatusOperations status = Substitute.For<IAgentStatusOperations>();
        IAgentAuditOperations audit = Substitute.For<IAgentAuditOperations>();
        client.AgentInteractions.Returns(interactions);
        client.ProposalWorkflow.Returns(proposals);
        client.Status.Returns(status);
        client.Audit.Returns(audit);
        interactions.RequestAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentCallRequestResult>>(AgentOperationResult<AgentCallRequestResult>.Unavailable()));
        proposals.GetDetailAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<ProposalDetailResult>>(AgentOperationResult<ProposalDetailResult>.Unavailable()));
        proposals.RejectAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentProposalRejectionResult>>(
                AgentOperationResult<AgentProposalRejectionResult>.Unavailable()));
        status.GetAgentReadinessAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentReadinessStatus>>(AgentOperationResult<AgentReadinessStatus>.Unavailable()));
        audit.GetGateEvidenceAsync(default!, default, default).ReturnsForAnyArgs(
            new ValueTask<AgentOperationResult<AgentInteractionGateEvidenceResult>>(
                AgentOperationResult<AgentInteractionGateEvidenceResult>.Unavailable()));

        await using WebApplication app = BuildHttpApp(client);
        await app.StartAsync().ConfigureAwait(true);
        byte[] requestBody = JsonSerializer.SerializeToUtf8Bytes(
            new RequestAgentInteraction("hexa", "conversation-1", "party-1", "prompt", "retry", null));
        byte[] rejectionBody = JsonSerializer.SerializeToUtf8Bytes(new RejectProposedAgentReply("interaction-1",
            new AgentProposalRejectionResult(AgentProposalRejectionOutcome.Rejected, "proposal-1", "conversation-1",
                "party-1", 1, ApproverPolicyValidationStatus.Valid, ApproverPolicyBasisDisclosure.OperatorOnly, null)));
        (string Method, string Route, byte[]? Body, object Operations, string Operation)[] cases =
        [
            (HttpMethods.Post, "/interactions/", requestBody, interactions, nameof(IAgentInteractionOperations.RequestAsync)),
            (HttpMethods.Get, "/proposals/interaction-1", null, proposals, nameof(IProposalWorkflowOperations.GetDetailAsync)),
            (HttpMethods.Post, "/proposals/reject", rejectionBody, proposals, nameof(IProposalWorkflowOperations.RejectAsync)),
            (HttpMethods.Get, "/status/agents/agent-1/readiness", null, status, nameof(IAgentStatusOperations.GetAgentReadinessAsync)),
            (HttpMethods.Get, "/audit/interactions/interaction-1/gate", null, audit, nameof(IAgentAuditOperations.GetGateEvidenceAsync)),
        ];
        foreach (var (method, route, body, operations, operation) in cases)
        {
            operations.ClearReceivedCalls();
            string path = prefix + route;
            (int statusCode, _) = await SendRawServerRequestAsync(app.GetTestServer(), method, path,
                queryString: null, body, CorrelationOnlyTestHeaders(correlation)).ConfigureAwait(true);

            statusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable, path);
            var call = operations.ReceivedCalls().ShouldHaveSingleItem();
            call.GetMethodInfo().Name.ShouldBe(operation, path);
            AgentOperationOptions? forwarded = call.GetArguments().OfType<AgentOperationOptions>().SingleOrDefault();
            if (correlation is null)
            {
                forwarded.ShouldBeNull(path);
            }
            else
            {
                forwarded.ShouldNotBeNull(path).CorrelationId.ShouldBe(correlation, path);
                forwarded.IdempotencyKey.ShouldBeNull(path);
            }
        }
    }

    private static (string Name, StringValues Value)[] CorrelationOnlyTestHeaders(string? correlation)
        => correlation is null
            ? [("Idempotency-Key", new StringValues(MessageId))]
            : [("Idempotency-Key", new StringValues(MessageId)), ("X-Correlation-ID", new StringValues(correlation.Split(',')))];

    private static void AssertOptionalHeaderParameter(
        RouteEndpoint endpoint,
        string headerName,
        NullabilityInfoContext nullabilityContext)
    {
        MethodInfo handler = endpoint.Metadata.OfType<MethodInfo>().Single();
        ParameterInfo parameter = handler
            .GetParameters()
            .Single(candidate => string.Equals(
                candidate.GetCustomAttribute<FromHeaderAttribute>()?.Name,
                headerName,
                StringComparison.Ordinal));
        nullabilityContext.Create(parameter).ReadState.ShouldBe(
            NullabilityState.Nullable,
            $"{endpoint.RoutePattern.RawText} ({headerName})");
    }

    private static string? ReadCorrelationId(JsonDocument document)
        => document.RootElement.TryGetProperty("correlationId", out JsonElement element)
            && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : null;

    private static void AssertErrorCode(JsonDocument document, string expectedCode, string context)
    {
        document.RootElement.TryGetProperty("error", out JsonElement error).ShouldBeTrue(context);
        error.ValueKind.ShouldBe(JsonValueKind.Object, context);
        error.GetProperty("code").GetString().ShouldBe(expectedCode, context);
    }

    private static void AssertNotAuthorizedInspectionValue(JsonDocument document, string context)
    {
        document.RootElement.TryGetProperty("value", out JsonElement value).ShouldBeTrue(context);
        value.ValueKind.ShouldBe(JsonValueKind.Object, context);
        value.GetProperty("status").GetInt32().ShouldBe((int)ProviderCatalogInspectionStatus.NotAuthorized, context);
    }

    private static StringValues BuildRawHeaderValues(string mode, string canonicalUlid) => mode switch
    {
        "empty" => new StringValues(string.Empty),
        "empty-then-ulid" => new StringValues([string.Empty, canonicalUlid]),
        "ulid-then-empty" => new StringValues([canonicalUlid, string.Empty]),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    private static (HttpMethod Method, string PathSuffix, object Command)[] ProviderCatalogWriteRequests()
    {
        var terms = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1);
        var timeout = new ProviderModelTimeoutPolicy(30_000, 3);
        var pricing = new ProviderModelPricing("USD", 0.002m, 0.008m, 1);
        return
        [
            (HttpMethod.Post, "", new CreateProviderModelEntry("openai", "gpt-4o", "GPT-4o", true,
                true, 128_000, 16_000, timeout, ProviderModelCapabilityFlags.Streaming, "cfg", pricing, terms)),
            (HttpMethod.Put, "", new UpdateProviderModelEntry("openai", "gpt-4o", "GPT-4o", true,
                128_000, 16_000, timeout, ProviderModelCapabilityFlags.Streaming, "cfg", pricing, 1, terms)),
            (HttpMethod.Post, "/enable", new EnableProviderModelEntry("openai", "gpt-4o", 0)),
            (HttpMethod.Post, "/disable", new DisableProviderModelEntry("openai", "gpt-4o", 0)),
            (HttpMethod.Post, "/tenant/enablement", new SetTenantProviderModelEnablement("acme", "openai",
                "gpt-4o", true, 0, null)),
            (HttpMethod.Post, "/tenant/data-handling", new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1, terms, default)),
        ];
    }

    private static async Task<(int StatusCode, string Body)> SendRawServerRequestAsync(
        TestServer server,
        string httpMethod,
        string path,
        string? queryString,
        byte[]? jsonBody,
        params (string Name, StringValues Value)[] headers)
    {
        HttpContext context = await server.SendAsync(requestContext =>
        {
            requestContext.Request.Method = httpMethod;
            requestContext.Request.Path = path;
            if (queryString is { Length: > 0 })
            {
                requestContext.Request.QueryString = new QueryString(queryString);
            }

            if (jsonBody is not null)
            {
                requestContext.Request.ContentType = "application/json";
                requestContext.Request.ContentLength = jsonBody.Length;
                requestContext.Request.Body = new MemoryStream(jsonBody);
                requestContext.Features.Set<IHttpRequestBodyDetectionFeature>(new AlwaysHasBodyFeature());
            }

            foreach ((string name, StringValues value) in headers)
            {
                requestContext.Request.Headers[name] = value;
            }
        }).ConfigureAwait(true);

        using StreamReader reader = new(context.Response.Body);
        return (context.Response.StatusCode, await reader.ReadToEndAsync().ConfigureAwait(true));
    }

    private sealed class AlwaysHasBodyFeature : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    private static void ApplyCorrelationHeader(HttpRequestMessage request, string headerMode)
    {
        switch (headerMode)
        {
            case "omitted":
                break;
            case "canonical":
                request.Headers.Add("X-Correlation-ID", CorrelationId);
                break;
            case "lowercase":
                request.Headers.Add("X-Correlation-ID", CorrelationId.ToLowerInvariant());
                break;
            case "malformed":
                request.Headers.Add("X-Correlation-ID", "not-a-ulid");
                break;
            case "blank":
                request.Headers.TryAddWithoutValidation("X-Correlation-ID", " ").ShouldBeTrue();
                break;
            case "duplicate":
                request.Headers.TryAddWithoutValidation("X-Correlation-ID", [CorrelationId, CorrelationId]).ShouldBeTrue();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(headerMode), headerMode, null);
        }
    }

    private static IAgentsClient BuildLiveReadClient(
        IAgentAdministrationContextProvider contextProvider,
        IReadModelStore store,
        IEventStoreGatewayClient gateway,
        TimeProvider clock,
        IAgentCommandStatusReader? statusReader = null)
    {
        var dispatcher = new EventStoreAgentCommandDispatcher(gateway, new FixtureTrustedCommandAdmission());
        IAgentCommandStatusReader resolvedStatusReader = statusReader ?? Substitute.For<IAgentCommandStatusReader>();
        var catalog = new EventStoreProviderCatalogOperations(
            contextProvider,
            new ProviderCatalogAdministrationOrchestrator(dispatcher),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = "statestore" }),
            new AgentCommandIdentityFactory(),
            clock,
            gateway,
            resolvedStatusReader);
        var administration = new EventStoreAgentAdministrationOperations(
            contextProvider,
            new AgentAdministrationOrchestrator(dispatcher),
            new AgentResponseModeOrchestrator(dispatcher),
            new AgentActivationProviderRevalidation(
                Substitute.For<IProviderCatalogReader>(),
                Substitute.For<IApproverPolicyResolver>(),
                dispatcher),
            store,
            Options.Create(new AgentSetupReadModelOptions { StateStoreName = "statestore" }),
            new AgentCommandIdentityFactory(),
            resolvedStatusReader);
        return AgentsClient.WithProviderCatalog(catalog, administration);
    }

}
