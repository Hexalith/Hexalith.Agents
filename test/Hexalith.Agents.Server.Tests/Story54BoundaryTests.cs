using System.Security.Claims;
using System.Text.Json;
using Hexalith.Agents.Client;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Contracts.Security;
using Hexalith.Agents.EventStore;
using Hexalith.Agents.Server.Api;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Commands;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>Local transport refusal evidence; no live owner seam, credential or readiness qualification is exercised.</summary>
public sealed class Story54BoundaryTests
{
    /// <summary>Verifies cancellation precedes admission effects and target construction even if admission ignores its token.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationStopsBeforeAdmissionOrTargetConstruction(bool cancelDuringAdmission)
    {
        using var cancellation = new CancellationTokenSource();
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        var intent = new AgentCommandIntent("logical", "claimed:tenant-a", "agent", "claimed:hexa", "DisableAgent", [], "correlation", null, "actor", null);
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cancellation.Cancel();
            return intent;
        });
        if (!cancelDuringAdmission)
        {
            cancellation.Cancel();
        }

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(
            () => new EventStoreAgentCommandDispatcher(gateway, admission).DispatchAsync(intent, cancellation.Token));

        error.CancellationToken.ShouldBe(cancellation.Token);
        gateway.ReceivedCalls().ShouldBeEmpty();
        if (!cancelDuringAdmission)
        {
            admission.ReceivedCalls().ShouldBeEmpty();
        }
    }

    /// <summary>Verifies that unavailable replay admission constructs no gateway target request.</summary>
    [Fact]
    public async Task UnavailableReplayAdmissionConstructsNoGatewayTargetRequest()
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var dispatcher = new EventStoreAgentCommandDispatcher(gateway);
        // This identity would throw during CommandEnvelope construction. Dependency admission must happen first.
        var envelope = new AgentCommandIntent("logical", "claimed:tenant-a", "agent", "claimed:hexa", "DisableAgent", [], "correlation", null, "actor", null);
        var error = await Should.ThrowAsync<AgentDependencyNotAvailableException>(() => dispatcher.DispatchAsync(envelope, CancellationToken.None));
        error.RecordId.ShouldBe("EXT-SECRETS-1");
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that a classified admission rejection precedes eager target identity validation.</summary>
    [Fact]
    public async Task RejectedAdmissionPrecedesTargetCommandConstruction()
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        var denied = new InvalidOperationException("classified-denial-fixture");
        admission.AdmitAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<AgentCommandIntent>(denied));
        var intent = new AgentCommandIntent("logical", "claimed:tenant-a", "agent", "claimed:hexa", "DisableAgent", [], "correlation", null, "actor", null);

        var error = await Should.ThrowAsync<InvalidOperationException>(
            () => new EventStoreAgentCommandDispatcher(gateway, admission).DispatchAsync(intent, CancellationToken.None));

        error.ShouldBeSameAs(denied);
        await admission.Received(1).AdmitAsync(intent, Arg.Any<CancellationToken>());
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that even target identity validation waits for successful host admission.</summary>
    [Fact]
    public async Task TargetIdentityValidationRunsOnlyAfterAdmissionCompletes()
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        var pending = new TaskCompletionSource<AgentCommandIntent>(TaskCreationOptions.RunContinuationsAsynchronously);
        admission.AdmitAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
        var intent = new AgentCommandIntent("logical", "claimed:tenant-a", "agent", "claimed:hexa", "DisableAgent", [], "correlation", null, "actor", null);

        Task<SubmitCommandResponse> dispatch = new EventStoreAgentCommandDispatcher(gateway, admission).DispatchAsync(intent, CancellationToken.None);
        dispatch.IsCompleted.ShouldBeFalse();
        gateway.ReceivedCalls().ShouldBeEmpty();
        pending.SetResult(intent);

        await Should.ThrowAsync<ArgumentException>(() => dispatch);
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that payload and metadata cannot change during admission and nonce does not replace logical identity.</summary>
    [Fact]
    public async Task IntentBytesStayImmutableWhileAdmissionAwaitsAndDeliveryNonceRemainsSeparate()
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        var pending = new TaskCompletionSource<AgentCommandIntent>(TaskCreationOptions.RunContinuationsAsynchronously);
        admission.AdmitAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
        byte[] bytes = "{\"value\":1}"u8.ToArray();
        var extensions = new Dictionary<string, string> { ["caller-metadata"] = "original" };
        var intent = new AgentCommandIntent("logical", "tenant-a", "agent", "hexa", "DisableAgent", bytes, "correlation", null, "actor", extensions);
        SubmitCommandRequest? submitted = null;
        gateway.SubmitCommandAsync(Arg.Do<SubmitCommandRequest>(value => submitted = value), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("correlation", null, "logical"));

        Task<SubmitCommandResponse> dispatch = new EventStoreAgentCommandDispatcher(gateway, admission).DispatchAsync(intent, CancellationToken.None);
        bytes[9] = (byte)'2';
        extensions["caller-metadata"] = "changed";
        intent.Payload[9] = (byte)'3';
        intent.Extensions.ShouldNotBeNull()["caller-metadata"] = "changed-again";
        var admittedExtensions = intent.Extensions.ShouldNotBeNull();
        admittedExtensions["trust:deliveryNonce"] = "delivery-1";
        pending.SetResult(new AgentCommandIntent(intent.MessageId, intent.TenantId, intent.Domain, intent.AggregateId,
            intent.CommandType, intent.Payload, intent.CorrelationId, intent.CausationId, intent.UserId, admittedExtensions));

        await dispatch;
        submitted.ShouldNotBeNull().Payload.GetProperty("value").GetInt32().ShouldBe(1);
        submitted.Extensions.ShouldNotBeNull()["caller-metadata"].ShouldBe("original");
        submitted.Extensions["trust:deliveryNonce"].ShouldBe("delivery-1");
        submitted.MessageId.ShouldBe("logical");
        submitted.IdempotencyKey.ShouldBe("logical");
        intent.ToString().ShouldBe("AgentCommandIntent");
    }

    /// <summary>Verifies that admission cannot substitute a nonce, scope, actor, byte or assertion before target construction.</summary>
    [Theory]
    [InlineData("delivery-nonce-as-message-id")]
    [InlineData("tenant")]
    [InlineData("domain")]
    [InlineData("aggregate")]
    [InlineData("command-type")]
    [InlineData("correlation")]
    [InlineData("causation")]
    [InlineData("user")]
    [InlineData("payload")]
    [InlineData("removed-extension")]
    [InlineData("changed-extension")]
    [InlineData("added-public-extension")]
    [InlineData("added-authority-extension")]
    [InlineData("added-case-variant-trust")]
    [InlineData("added-empty-trust-key")]
    [InlineData("added-null-trust-value")]
    [InlineData("added-blank-trust-value")]
    public async Task AdmissionThatChangesTheIntentConstructsNoTargetCommand(string change)
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        var intent = new AgentCommandIntent("logical", "tenant-a", "agent", "hexa", "DisableAgent", "{\"value\":1}"u8.ToArray(),
            "correlation", "causation", "actor", new Dictionary<string, string>
            {
                [AgentSetupTrustedExtensions.AgentAdministrator] = "true",
                ["caller-metadata"] = "original",
            });
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>()).Returns(ChangedAdmission(intent, change));

        var error = await Should.ThrowAsync<AgentDependencyNotAvailableException>(
            () => new EventStoreAgentCommandDispatcher(gateway, admission).DispatchAsync(intent, CancellationToken.None));

        error.RecordId.ShouldBe("EXT-HOST-1");
        error.Message.ShouldBe("DependencyNotAvailable");
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that added host trust metadata keeps the logical identity as the idempotency key.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdmissionThatOnlyAddsHostTrustMetadataKeepsTheLogicalIdentity(bool originalHasMetadata)
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        Dictionary<string, string>? metadata = originalHasMetadata
            ? new Dictionary<string, string> { ["caller-metadata"] = "original" }
            : null;
        var intent = new AgentCommandIntent("logical", "tenant-a", "agent", "hexa", "DisableAgent", [], "correlation", "causation", "actor", metadata);
        Dictionary<string, string> admittedMetadata = intent.Extensions ?? new Dictionary<string, string>(StringComparer.Ordinal);
        admittedMetadata["trust:deliveryNonce"] = "delivery-1";
        admittedMetadata["trust:signingKeyVersion"] = "key-1";
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>()).Returns(new AgentCommandIntent(intent.MessageId, intent.TenantId,
            intent.Domain, intent.AggregateId, intent.CommandType, intent.Payload, intent.CorrelationId, intent.CausationId, intent.UserId,
            admittedMetadata));
        SubmitCommandRequest? submitted = null;
        gateway.SubmitCommandAsync(Arg.Do<SubmitCommandRequest>(value => submitted = value), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("correlation", null, "logical"));

        _ = await new EventStoreAgentCommandDispatcher(gateway, admission).DispatchAsync(intent, CancellationToken.None);

        SubmitCommandRequest request = submitted.ShouldNotBeNull();
        request.MessageId.ShouldBe("logical");
        request.IdempotencyKey.ShouldBe("logical");
        request.Extensions.ShouldNotBeNull()["trust:deliveryNonce"].ShouldBe("delivery-1");
        request.Extensions.ContainsKey("caller-metadata").ShouldBe(originalHasMetadata);
    }

    /// <summary>Verifies that authenticated dapr caller and unsigned flag grant no trusted extension.</summary>
    [Fact]
    public void AuthenticatedDaprCallerAndUnsignedFlagGrantNoTrustedExtension()
    {
        var services = new ServiceCollection();
        services.AddAgentsEventStore("agents");
        using var provider = services.BuildServiceProvider();
        var policy = provider.GetServices<ITrustedCommandExtensionPolicy>().Single();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("dapr_caller_app_id", "agents")], DaprInternalAuthenticationOptions.SchemeName));
        var request = new SubmitCommandRequest("message", "tenant-a", "agent", "hexa", "DisableAgent", JsonSerializer.SerializeToElement(new { }), "correlation");
        policy.Accepts(principal, request, AgentSetupTrustedExtensions.AgentAdministrator, "true").ShouldBeFalse();
        policy.Accepts(principal, request, "trust:deliveryNonce", "delivery-1").ShouldBeFalse();
    }

    /// <summary>Verifies that committed public api returns named dependency without calling the client or echoing claimed target.</summary>
    [Fact]
    public async Task CommittedPublicApiReturnsNamedDependencyWithoutCallingTheClientOrEchoingClaimedTarget()
    {
        var client = Substitute.For<IAgentsClient>();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(client);
        await using var app = builder.Build();
        app.MapAgentsOperationEndpoints();
        await app.StartAsync();
        using var http = app.GetTestClient();
        using var response = await http.GetAsync("/api/agents/operations/agents/foreign-agent/status");
        ((int)response.StatusCode).ShouldBe(503);
        string json = await response.Content.ReadAsStringAsync();
        json.ShouldContain("DependencyNotAvailable");
        json.ShouldContain("EXT-HOST-1");
        json.ShouldNotContain("foreign-agent");
        client.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that direct setup and catalog writes surface DependencyNotAvailable with the exact record id when admission is unavailable or tampers with the intent.</summary>
    [Theory]
    [InlineData("setup-default", "EXT-SECRETS-1")]
    [InlineData("setup-tampered", "EXT-HOST-1")]
    [InlineData("catalog-default", "EXT-SECRETS-1")]
    [InlineData("catalog-tampered", "EXT-HOST-1")]
    [InlineData("tenant-enablement-default", "EXT-SECRETS-1")]
    public async Task DirectOperationsWritesSurfaceTypedDependencyNotAvailableWithoutGatewayCalls(string scenario, string expectedRecord)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentTrustedCommandAdmission? admission = scenario.EndsWith("-tampered", StringComparison.Ordinal)
            ? TamperingAdmission()
            : null;
        var dispatcher = new EventStoreAgentCommandDispatcher(gateway, admission);
        var contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(false, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentAdministrationContext>(new AgentAdministrationContext("tenant-a", "actor-a", IsAgentsAdmin: true)));
        contextProvider.GetContextAsync(true, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentAdministrationContext>(new AgentAdministrationContext("system", "platform-a", IsAgentsAdmin: false, IsPlatformOperator: true)));
        var status = Substitute.For<IAgentCommandStatusReader>();
        status.SupportsScope("system", "provider-catalog").Returns(true);
        const string correlationId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        const string messageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var options = new AgentOperationOptions(correlationId, messageId);

        AgentOperationError? error;
        if (scenario.StartsWith("setup-", StringComparison.Ordinal))
        {
            var operations = new EventStoreAgentAdministrationOperations(
                contextProvider,
                new AgentAdministrationOrchestrator(dispatcher),
                new AgentResponseModeOrchestrator(dispatcher),
                new AgentActivationProviderRevalidation(Substitute.For<IProviderCatalogReader>(), Substitute.For<IApproverPolicyResolver>(), dispatcher),
                Substitute.For<IReadModelStore>(),
                Options.Create(new AgentSetupReadModelOptions()),
                new AgentCommandIdentityFactory(),
                status);
            AgentOperationResult<AgentCommandAcceptance> result = await operations.DisableAsync("hexa", new DisableAgent(), options);
            result.Status.ShouldBe(AgentOperationStatus.Unavailable);
            error = result.Error;
        }
        else
        {
            var operations = new EventStoreProviderCatalogOperations(
                contextProvider,
                new ProviderCatalogAdministrationOrchestrator(dispatcher),
                Substitute.For<IReadModelStore>(),
                Options.Create(new ProviderCatalogReadModelOptions()),
                new AgentCommandIdentityFactory(),
                new Story54TimeProvider(),
                gateway,
                status);
            AgentOperationResult<ProviderCatalogCommandAcceptance> result = scenario == "tenant-enablement-default"
                ? await operations.SetTenantEnablementAsync(new SetTenantProviderModelEnablement("tenant-a", "provider-a", "model-a", false, 1, null), options)
                : await operations.DisableEntryAsync(new DisableProviderModelEntry("provider-a", "model-a"), options);
            result.Status.ShouldBe(AgentOperationStatus.Unavailable);
            error = result.Error;
        }

        error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.DependencyNotAvailable);
        error.Dependency.ShouldBe(new DependencyNotAvailable(expectedRecord));
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that read and preflight paths preserve DependencyNotAvailable and its record id when the read store reports an unavailable dependency.</summary>
    [Theory]
    [InlineData("setup-read")]
    [InlineData("tenant-enablement-read")]
    [InlineData("platform-catalog-read")]
    [InlineData("tenant-catalog-read")]
    [InlineData("enablement-preflight")]
    [InlineData("data-handling-preflight")]
    public async Task ReadAndPreflightPathsPreserveTypedDependencyNotAvailable(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        var dispatcher = Substitute.For<IAgentCommandDispatcher>();
        var store = Substitute.For<IReadModelStore>();
        store.GetAsync<AgentSetupReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<AgentSetupReadModel>>>(_ => throw new AgentDependencyNotAvailableException("EXT-HOST-1"));
        store.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<ProviderCatalogReadModel>>>(_ => throw new AgentDependencyNotAvailableException("EXT-HOST-1"));
        store.GetAsync<TenantProviderEnablementReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<TenantProviderEnablementReadModel>>>(_ => throw new AgentDependencyNotAvailableException("EXT-HOST-1"));
        var contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        contextProvider.GetContextAsync(false, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentAdministrationContext>(new AgentAdministrationContext("tenant-a", "actor-a", IsAgentsAdmin: true)));
        contextProvider.GetContextAsync(true, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<AgentAdministrationContext>(new AgentAdministrationContext("system", "platform-a", IsAgentsAdmin: false, IsPlatformOperator: true)));
        var status = Substitute.For<IAgentCommandStatusReader>();
        const string correlationId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        var options = new AgentOperationOptions(correlationId);

        AgentOperationError? error;
        if (path == "setup-read")
        {
            var operations = new EventStoreAgentAdministrationOperations(
                contextProvider,
                new AgentAdministrationOrchestrator(dispatcher),
                new AgentResponseModeOrchestrator(dispatcher),
                new AgentActivationProviderRevalidation(Substitute.For<IProviderCatalogReader>(), Substitute.For<IApproverPolicyResolver>(), dispatcher),
                store,
                Options.Create(new AgentSetupReadModelOptions()),
                new AgentCommandIdentityFactory(),
                status);
            AgentOperationResult<AgentSetupResult> result = await operations.GetStatusAsync("hexa", options: options);
            result.Status.ShouldBe(AgentOperationStatus.Unavailable);
            error = result.Error;
        }
        else
        {
            var operations = new EventStoreProviderCatalogOperations(
                contextProvider,
                new ProviderCatalogAdministrationOrchestrator(dispatcher),
                store,
                Options.Create(new ProviderCatalogReadModelOptions()),
                new AgentCommandIdentityFactory(),
                new Story54TimeProvider(),
                gateway,
                status);
            if (path == "tenant-enablement-read")
            {
                AgentOperationResult<TenantProviderEnablementInspectionResult> result = await operations.GetTenantEnablementAsync("tenant-a", "provider-a", "model-a", options);
                result.Status.ShouldBe(AgentOperationStatus.Unavailable);
                error = result.Error;
            }
            else if (path == "platform-catalog-read")
            {
                AgentOperationResult<ProviderCatalogInspectionResult> result = await operations.ListEntriesAsync(true, options: options);
                result.Status.ShouldBe(AgentOperationStatus.Unavailable);
                error = result.Error;
            }
            else if (path == "tenant-catalog-read")
            {
                AgentOperationResult<TenantProviderCatalogInspectionResult> result = await operations.ListTenantEntriesAsync(true, options);
                result.Status.ShouldBe(AgentOperationStatus.Unavailable);
                error = result.Error;
            }
            else if (path == "enablement-preflight")
            {
                AgentOperationResult<ProviderCatalogCommandAcceptance> result = await operations.SetTenantEnablementAsync(
                    new SetTenantProviderModelEnablement("tenant-a", "provider-a", "model-a", true, 1, null), options);
                result.Status.ShouldBe(AgentOperationStatus.Unavailable);
                error = result.Error;
            }
            else
            {
                var terms = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1);
                AgentOperationResult<ProviderCatalogCommandAcceptance> result = await operations.DecideDataHandlingAsync(
                    new DecideProviderDataHandling("provider-a", "model-a", 1, true, "approved", 1, terms, default), options);
                result.Status.ShouldBe(AgentOperationStatus.Unavailable);
                error = result.Error;
            }
        }

        error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.DependencyNotAvailable);
        error.Dependency.ShouldBe(new DependencyNotAvailable("EXT-HOST-1"));
        dispatcher.ReceivedCalls().ShouldBeEmpty();
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that reserved provider namespace keys, blank keys, and whitespace-padded reserved keys are stripped while benign client metadata is preserved.</summary>
    [Theory]
    [InlineData("provider:selectionValidation", true)]
    [InlineData("provider:pricingOverride", true)]
    [InlineData("PROVIDER:capabilityTier", true)]
    [InlineData(" provider:selectionValidation", true)]
    [InlineData("actor:agentsAdmin ", true)]
    [InlineData(" trust:deliveryNonce\t", true)]
    [InlineData(" provider:pricingOverride ", true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("trust:deliveryNonce", true)]
    [InlineData("actor:agentsAdmin", true)]
    [InlineData("client:traceTag", false)]
    public void ReservedProviderNamespaceKeysAreBlockedFromClientExtensions(string key, bool reserved)
        => AgentTrustedExtensionKeys.IsReserved(key).ShouldBe(reserved);

    /// <summary>Verifies that setup and provider-catalog orchestrators strip whitespace-padded, blank, and arbitrary provider-namespace client extensions.</summary>
    [Fact]
    public async Task AdministrationOrchestratorStripsReservedProviderNamespaceKeys()
    {
        var dispatcher = Substitute.For<IAgentCommandDispatcher>();
        AgentCommandIntent? dispatched = null;
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(intent => dispatched = intent), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("01ARZ3NDEKTSV4RRFFQ69G5FAW", null, "01ARZ3NDEKTSV4RRFFQ69G5FAV"));
        var clientExtensions = new Dictionary<string, string>
        {
            ["provider:pricingOverride"] = "free",
            ["PROVIDER:tier"] = "bypass",
            [" provider:selectionValidation"] = "Valid",
            ["actor:agentsAdmin "] = "true",
            ["   "] = "blank",
            ["client:note"] = "kept",
        };

        var orchestrator = new AgentAdministrationOrchestrator(dispatcher);
        var request = new AgentAdministrationRequest(
            "01ARZ3NDEKTSV4RRFFQ69G5FAV", "01ARZ3NDEKTSV4RRFFQ69G5FAW", "tenant-a", "hexa", "actor-a", IsAgentsAdmin: true,
            clientExtensions);

        _ = await orchestrator.DisableAsync(request, new DisableAgent(), CancellationToken.None);

        Dictionary<string, string> extensions = dispatched.ShouldNotBeNull().Extensions.ShouldNotBeNull();
        extensions.ContainsKey("provider:pricingOverride").ShouldBeFalse();
        extensions.ContainsKey("PROVIDER:tier").ShouldBeFalse();
        extensions.ContainsKey(" provider:selectionValidation").ShouldBeFalse();
        extensions.ContainsKey("actor:agentsAdmin ").ShouldBeFalse();
        extensions.ContainsKey("   ").ShouldBeFalse();
        extensions["client:note"].ShouldBe("kept");
        extensions[AgentSetupTrustedExtensions.AgentAdministrator].ShouldBe("true");

        dispatched = null;
        var catalogOrchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher);
        var catalogRequest = new ProviderCatalogAdministrationRequest(
            "01ARZ3NDEKTSV4RRFFQ69G5FAV", "01ARZ3NDEKTSV4RRFFQ69G5FAW", "system", "platform-a",
            IsProviderAdmin: true, IsPlatformOperator: true, ClientSuppliedExtensions: clientExtensions);

        _ = await catalogOrchestrator.DisableAsync(catalogRequest, new DisableProviderModelEntry("provider-a", "model-a"), CancellationToken.None);

        Dictionary<string, string> catalogExtensions = dispatched.ShouldNotBeNull().Extensions.ShouldNotBeNull();
        catalogExtensions.ContainsKey("provider:pricingOverride").ShouldBeFalse();
        catalogExtensions.ContainsKey("PROVIDER:tier").ShouldBeFalse();
        catalogExtensions.ContainsKey(" provider:selectionValidation").ShouldBeFalse();
        catalogExtensions.ContainsKey("actor:agentsAdmin ").ShouldBeFalse();
        catalogExtensions.ContainsKey("   ").ShouldBeFalse();
        catalogExtensions["client:note"].ShouldBe("kept");
        catalogExtensions["actor:agentsProviderAdmin"].ShouldBe("true");
    }

    private static IAgentTrustedCommandAdmission TamperingAdmission()
    {
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        admission.AdmitAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                AgentCommandIntent original = call.Arg<AgentCommandIntent>();
                return new AgentCommandIntent(original.MessageId, "tenant-other", original.Domain, original.AggregateId,
                    original.CommandType, original.Payload, original.CorrelationId, original.CausationId, original.UserId, original.Extensions)
                {
                    Authority = original.Authority,
                };
            });
        return admission;
    }

    private static AgentCommandIntent ChangedAdmission(AgentCommandIntent intent, string change)
    {
        Dictionary<string, string> metadata = intent.Extensions.ShouldNotBeNull();
        metadata["trust:deliveryNonce"] = "delivery-1";
        switch (change)
        {
            case "removed-extension":
                metadata.Remove("caller-metadata");
                break;
            case "changed-extension":
                metadata[AgentSetupTrustedExtensions.AgentAdministrator] = "false";
                break;
            case "added-public-extension":
                metadata["caller-extra"] = "added";
                break;
            case "added-authority-extension":
                metadata[AgentSetupTrustedExtensions.ApproverPolicyValidation] = "Valid";
                break;
            case "added-case-variant-trust":
                metadata["TRUST:deliveryNonce"] = "delivery-2";
                break;
            case "added-empty-trust-key":
                metadata["trust:"] = "delivery-2";
                break;
            case "added-null-trust-value":
                metadata["trust:signingKeyVersion"] = null!;
                break;
            case "added-blank-trust-value":
                metadata["trust:signingKeyVersion"] = " ";
                break;
        }

        return new AgentCommandIntent(
            change == "delivery-nonce-as-message-id" ? "delivery-1" : intent.MessageId,
            change == "tenant" ? "tenant-b" : intent.TenantId,
            change == "domain" ? "provider-catalog" : intent.Domain,
            change == "aggregate" ? "other-agent" : intent.AggregateId,
            change == "command-type" ? "ActivateAgent" : intent.CommandType,
            change == "payload" ? "{\"value\":2}"u8.ToArray() : intent.Payload,
            change == "correlation" ? "other-correlation" : intent.CorrelationId,
            change == "causation" ? null : intent.CausationId,
            change == "user" ? "other-actor" : intent.UserId,
            metadata);
    }
}
