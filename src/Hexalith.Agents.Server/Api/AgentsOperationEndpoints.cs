using System.Globalization;

using Hexalith.Agents.Client;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.AgentInteraction.Commands;
using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Server.Application.Agents;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Hexalith.Agents.Server.Api;

/// <summary>
/// Registers the public Agents operations API/BFF contract surface.
/// </summary>
public static class AgentsOperationEndpoints
{
    /// <summary>
    /// Maps stable public Agents operation endpoints.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The mapped route group.</returns>
    public static RouteGroupBuilder MapAgentsOperationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        RouteGroupBuilder shared = endpoints.MapGroup(string.Empty);
        shared.AddEndpointFilter<AgentDependencyAvailabilityFilter>();
        shared.AddEndpointFilter<AgentOperationHttpStatusFilter>();
        RouteGroupBuilder legacy = shared.MapGroup("/api/agents/operations");
        RouteGroupBuilder versioned = shared.MapGroup("/api/v1/agents/operations");
        versioned.MapGet("/providers/commands/{targetTenantId}/{messageId}", (
            string targetTenantId, string messageId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext,
            IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.GetCommandWriteOutcomeAsync(targetTenantId, messageId,
                GetCorrelationOptions(httpContext, correlationId), cancellationToken));

        legacy.MapGet("/providers/commands/{targetTenantId}/{messageId}", (
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId) =>
            AgentOperationResult.Failed(AgentOperationErrorCode.Rejected, CanonicalCorrelationId(correlationId)));

        MapOperations(versioned);
        MapOperations(legacy);
        return shared;
    }

    private static void MapOperations(RouteGroupBuilder group)
    {
        MapProviderCatalog(group);
        MapAgentAdministration(group);
        MapInteractions(group);
        MapProposalWorkflow(group);
        MapStatus(group);
        MapAudit(group);
    }

    private static void MapProviderCatalog(RouteGroupBuilder group)
    {
        RouteGroupBuilder providers = group.MapGroup("/providers");

        providers.MapGet("/tenant", (bool includeDisabled,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.ListTenantEntriesAsync(includeDisabled, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        providers.MapGet("/tenant/{providerId}/{modelId}", (string providerId, string modelId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.GetTenantEntryAsync(providerId, modelId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        providers.MapGet("/tenant/{tenantId}/enablement/{providerId}/{modelId}", (string tenantId, string providerId, string modelId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.GetTenantEnablementAsync(tenantId, providerId, modelId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        providers.MapPost("/tenant/enablement", (SetTenantProviderModelEnablement command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.SetTenantEnablementAsync(command, GetCommandOptions(httpContext, correlationId, idempotencyKey), cancellationToken));
        providers.MapPost("/tenant/data-handling", (DecideProviderDataHandling command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.DecideDataHandlingAsync(command, GetCommandOptions(httpContext, correlationId, idempotencyKey), cancellationToken));
        providers.MapPost("/migration", (ProviderCatalogMigrationRequest request,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, [FromServices] ProviderCatalogMigrationService migration, CancellationToken cancellationToken) =>
            migration.MigrateAsync(request.LegacyTenantIds ?? [], RawHeaderValue(httpContext, "X-Correlation-ID", correlationId), cancellationToken));

        providers.MapGet("/", (bool includeDisabled, string? expectedProjectionVersion,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.ListEntriesAsync(includeDisabled, expectedProjectionVersion, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        providers.MapGet("/{providerId}/{modelId}", (string providerId, string modelId, int? expectedCapabilityVersion,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.GetEntryAsync(providerId, modelId, expectedCapabilityVersion, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        providers.MapPost("/", (CreateProviderModelEntry command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.CreateEntryAsync(command, GetCommandOptions(httpContext, correlationId, idempotencyKey), cancellationToken));
        providers.MapPut("/", (UpdateProviderModelEntry command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.UpdateEntryAsync(command, GetCommandOptions(httpContext, correlationId, idempotencyKey), cancellationToken));
        providers.MapPost("/enable", (EnableProviderModelEntry command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.EnableEntryAsync(command, GetCommandOptions(httpContext, correlationId, idempotencyKey), cancellationToken));
        providers.MapPost("/disable", (DisableProviderModelEntry command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProviderCatalog.DisableEntryAsync(command, GetCommandOptions(httpContext, correlationId, idempotencyKey), cancellationToken));
    }

    private static void MapAgentAdministration(RouteGroupBuilder group)
    {
        RouteGroupBuilder agents = group.MapGroup("/agents");

        // The Story 5.2 in-scope routes name their target Agent in the path: the aggregate identity is routing
        // information, never something the command body may assert.
        agents.MapGet("/{agentId}/status", (string agentId, int? expectedConfigurationVersion,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.GetStatusAsync(agentId, expectedConfigurationVersion, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapGet("/{agentId}/configuration", (string agentId, int? expectedConfigurationVersion,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.GetConfigurationAsync(agentId, expectedConfigurationVersion, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/{agentId}", (
            string agentId,
            CreateAgent command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            HttpContext httpContext,
            IAgentsClient client,
            CancellationToken cancellationToken) =>
                client.AgentAdministration.CreateAsync(
                    agentId,
                    command,
                    GetCommandOptions(httpContext, correlationId, idempotencyKey),
                    cancellationToken))
            .AddEndpointFilter<AgentSetupCommandHeadersFilter>()
            .ProducesProblem(StatusCodes.Status400BadRequest, "application/problem+json");
        agents.MapPut("/{agentId}", (
            string agentId,
            UpdateAgentConfiguration command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            HttpContext httpContext,
            IAgentsClient client,
            CancellationToken cancellationToken) =>
                client.AgentAdministration.UpdateConfigurationAsync(
                    agentId,
                    command,
                    GetCommandOptions(httpContext, correlationId, idempotencyKey),
                    cancellationToken))
            .AddEndpointFilter<AgentSetupCommandHeadersFilter>()
            .ProducesProblem(StatusCodes.Status400BadRequest, "application/problem+json");
        agents.MapPost("/{agentId}/response-mode", (
            string agentId,
            ConfigureAgentResponseMode command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            HttpContext httpContext,
            IAgentsClient client,
            CancellationToken cancellationToken) =>
                client.AgentAdministration.ConfigureResponseModeAsync(
                    agentId,
                    command,
                    GetCommandOptions(httpContext, correlationId, idempotencyKey),
                    cancellationToken))
            .AddEndpointFilter<AgentSetupCommandHeadersFilter>()
            .ProducesProblem(StatusCodes.Status400BadRequest, "application/problem+json");
        agents.MapPost("/{agentId}/activate", (
            string agentId,
            ActivateAgent command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            [FromHeader(Name = "X-Expected-Configuration-Version")] string? expectedConfigurationVersion,
            HttpContext httpContext,
            IAgentsClient client,
            CancellationToken cancellationToken) =>
                client.AgentAdministration.ActivateAsync(
                    agentId,
                    command,
                    GetCommandOptions(
                        httpContext,
                        correlationId,
                        idempotencyKey,
                        ParseExpectedConfigurationVersion(expectedConfigurationVersion)),
                    cancellationToken))
            .AddEndpointFilter(AgentSetupCommandHeadersFilter.ForActivation())
            .ProducesProblem(StatusCodes.Status400BadRequest, "application/problem+json");
        agents.MapPost("/{agentId}/disable", (
            string agentId,
            DisableAgent command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            HttpContext httpContext,
            IAgentsClient client,
            CancellationToken cancellationToken) =>
                client.AgentAdministration.DisableAsync(
                    agentId,
                    command,
                    GetCommandOptions(httpContext, correlationId, idempotencyKey),
                    cancellationToken))
            .AddEndpointFilter<AgentSetupCommandHeadersFilter>()
            .ProducesProblem(StatusCodes.Status400BadRequest, "application/problem+json");
        agents.MapPost("/party-link", (LinkAgentPartyIdentity command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.LinkPartyIdentityAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/party-link/replace", (ReplaceAgentPartyIdentity command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.ReplacePartyIdentityAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/provider-selection", (SelectAgentProviderModel command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.SelectProviderModelAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/approver-policy", (ConfigureAgentApproverPolicy command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.ConfigureApproverPolicyAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/content-safety-policy", (ConfigureAgentContentSafetyPolicy command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.ConfigureContentSafetyPolicyAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/launch-readiness", (RecordAgentLaunchReadiness command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.RecordLaunchReadinessAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        agents.MapPost("/enable-production-like-generation", (EnableProductionLikeGeneration command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentAdministration.EnableProductionLikeGenerationAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
    }

    private static string? CanonicalCorrelationId(string? value)
        => value is not null && NUlid.Ulid.TryParse(value, out NUlid.Ulid parsed)
            && string.Equals(parsed.ToString(), value, StringComparison.Ordinal) ? value : null;

    private static string? RawHeaderValue(HttpContext httpContext, string headerName, string? boundValue)
        => httpContext.Request.Headers.TryGetValue(headerName, out StringValues values)
            ? values.Count == 1
                ? values[0] ?? string.Empty
                : string.Join(",", values.ToArray())
            : boundValue;

    private static AgentOperationOptions? GetCorrelationOptions(HttpContext httpContext, string? correlationId)
        => RawHeaderValue(httpContext, "X-Correlation-ID", correlationId) is { } value
            ? new AgentOperationOptions(value)
            : null;

    private static AgentOperationOptions GetCommandOptions(
        HttpContext httpContext,
        string? correlationId,
        string? idempotencyKey,
        int? expectedConfigurationVersion = null)
        => new AgentOperationOptions(
            RawHeaderValue(httpContext, "X-Correlation-ID", correlationId),
            RawHeaderValue(httpContext, "Idempotency-Key", idempotencyKey))
        {
            ExpectedConfigurationVersion = expectedConfigurationVersion,
        };

    private static int? ParseExpectedConfigurationVersion(string? value)
        => int.TryParse(
                value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int parsed)
            && parsed > 0
            && string.Equals(parsed.ToString(CultureInfo.InvariantCulture), value, StringComparison.Ordinal)
                ? parsed
                : null;

    private static void MapInteractions(RouteGroupBuilder group)
    {
        RouteGroupBuilder interactions = group.MapGroup("/interactions");

        interactions.MapPost("/", (RequestAgentInteraction command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.RequestAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        interactions.MapGet("/{agentInteractionId}/status", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.GetStatusAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        interactions.MapGet("/{agentInteractionId}/gate-evidence", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.GetGateEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        interactions.MapGet("/{agentInteractionId}/context-evidence", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.GetContextEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        interactions.MapGet("/{agentInteractionId}/generation-evidence", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.GetGenerationEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        interactions.MapGet("/{agentInteractionId}/posting-evidence", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.GetPostingEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        interactions.MapGet("/{agentInteractionId}/approval-evidence", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.AgentInteractions.GetApprovalEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
    }

    private static void MapProposalWorkflow(RouteGroupBuilder group)
    {
        RouteGroupBuilder proposals = group.MapGroup("/proposals");

        proposals.MapGet("/", (bool includeHistorical,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.ListAsync(includeHistorical, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapGet("/{agentInteractionId}", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.GetDetailAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapPost("/edit", (EditProposedAgentReply command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.EditAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapPost("/regenerate", (RegenerateProposedAgentReply command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.RegenerateAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapPost("/approve", (ApproveProposedAgentReply command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.ApproveAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapPost("/reject", (RejectProposedAgentReply command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.RejectAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapPost("/abandon", (AbandonProposedAgentReply command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.AbandonAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        proposals.MapPost("/expire", (ExpireProposedAgentReply command,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.ProposalWorkflow.ExpireAsync(command, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
    }

    private static void MapStatus(RouteGroupBuilder group)
    {
        RouteGroupBuilder status = group.MapGroup("/status");

        status.MapGet("/agents/{agentId}/readiness", (string agentId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Status.GetAgentReadinessAsync(agentId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        status.MapGet("/agents/{agentId}/launch-readiness", (string agentId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Status.GetAgentLaunchReadinessAsync(agentId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        status.MapGet("/providers/{providerId}/{modelId}/readiness", (string providerId, string modelId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Status.GetProviderModelReadinessAsync(providerId, modelId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        status.MapGet("/interactions/{agentInteractionId}/call", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Status.GetCallStatusAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        status.MapGet("/interactions/{agentInteractionId}/proposal", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Status.GetProposalStatusAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        status.MapGet("/interactions/{agentInteractionId}/audit", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Status.GetAuditAvailabilityAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
    }

    private static void MapAudit(RouteGroupBuilder group)
    {
        RouteGroupBuilder audit = group.MapGroup("/audit");

        audit.MapGet("/interactions/{agentInteractionId}/gate", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetGateEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        audit.MapGet("/interactions/{agentInteractionId}/context", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetContextEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        audit.MapGet("/interactions/{agentInteractionId}/generation", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetGenerationEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        audit.MapGet("/interactions/{agentInteractionId}/posting", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetPostingEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        audit.MapGet("/interactions/{agentInteractionId}/proposal-edit", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetProposalEditEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        audit.MapGet("/interactions/{agentInteractionId}/proposal-regeneration", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetProposalRegenerationEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
        audit.MapGet("/interactions/{agentInteractionId}/proposal-approval", (string agentInteractionId,
            [FromHeader(Name = "X-Correlation-ID")] string? correlationId,
            HttpContext httpContext, IAgentsClient client, CancellationToken cancellationToken) =>
            client.Audit.GetProposalApprovalEvidenceAsync(agentInteractionId, GetCorrelationOptions(httpContext, correlationId), cancellationToken));
    }
}
