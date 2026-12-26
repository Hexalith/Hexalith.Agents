using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.TenantProviderEnablement;
using Hexalith.Agents.Server.Ports;

using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.Agents.Server.Application.Agents;

/// <summary>
/// Application orchestration for provider-catalog mutations (Story 5.3): create, update, enable, and disable.
/// Each authorizes the actor, builds the command envelope, and dispatches it with the <b>server-populated</b>
/// trusted <c>actor:agentsProviderAdmin</c> extension.
/// </summary>
/// <remarks>
/// Reserved extension keys are server-populated only. Any client-supplied value for them is stripped here; only
/// <c>actor:agentsProviderAdmin</c> is repopulated from the trusted authorization decision.
/// </remarks>
public sealed class ProviderCatalogAdministrationOrchestrator
{
    private static readonly string[] _reservedExtensionKeys =
    [
        ProviderCatalogAggregate.ProviderAdminExtensionKey,
        ProviderCatalogAggregate.ConfigurationObservationExtensionKey,
        ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey,
        TenantProviderEnablementAggregate.PlatformOperatorExtensionKey,
        TenantProviderEnablementAggregate.TenantAdministratorExtensionKey,
        AgentProviderSelectionOrchestrator.AgentAdminExtensionKey,
        AgentProviderSelectionOrchestrator.ProviderSelectionValidationExtensionKey,
        AgentActivationProviderRevalidation.ApproverPolicyValidationExtensionKey,
        AgentSetupTrustedExtensions.ActivationExpectedConfigurationVersion,
    ];

    private readonly IAgentCommandDispatcher _dispatcher;
    private readonly IProviderSecretReferenceObserver _secretObserver;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="ProviderCatalogAdministrationOrchestrator"/> class.</summary>
    /// <param name="dispatcher">The command-dispatch seam.</param>
    /// <param name="secretObserver">The authenticated secret-reference observation port (defaults fail-closed).</param>
    /// <param name="clock">Optional server clock used when normalizing fail-closed observation timestamps.</param>
    public ProviderCatalogAdministrationOrchestrator(
        IAgentCommandDispatcher dispatcher,
        IProviderSecretReferenceObserver? secretObserver = null,
        TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        _dispatcher = dispatcher;
        _secretObserver = secretObserver ?? UnavailableProviderSecretReferenceObserver.Instance;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Authorizes and dispatches the create command.</summary>
    /// <param name="request">The sanitized orchestration request.</param>
    /// <param name="command">The safe create payload.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The orchestration outcome (denied, or dispatched).</returns>
    public Task<AgentAdministrationOutcome> CreateAsync(
        ProviderCatalogAdministrationRequest request,
        CreateProviderModelEntry command,
        CancellationToken ct)
        => DispatchAsync(request, nameof(CreateProviderModelEntry), command, ct);

    /// <summary>Authorizes and dispatches the update command.</summary>
    /// <param name="request">The sanitized orchestration request.</param>
    /// <param name="command">The safe update payload.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The orchestration outcome (denied, or dispatched).</returns>
    public Task<AgentAdministrationOutcome> UpdateAsync(
        ProviderCatalogAdministrationRequest request,
        UpdateProviderModelEntry command,
        CancellationToken ct)
        => DispatchAsync(request, nameof(UpdateProviderModelEntry), command, ct);

    /// <summary>Authorizes and dispatches the enable command.</summary>
    /// <param name="request">The sanitized orchestration request.</param>
    /// <param name="command">The enable payload.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The orchestration outcome (denied, or dispatched).</returns>
    public Task<AgentAdministrationOutcome> EnableAsync(
        ProviderCatalogAdministrationRequest request,
        EnableProviderModelEntry command,
        CancellationToken ct)
        => DispatchAsync(request, nameof(EnableProviderModelEntry), command, ct);

    /// <summary>Authorizes and dispatches the disable command.</summary>
    /// <param name="request">The sanitized orchestration request.</param>
    /// <param name="command">The disable payload.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The orchestration outcome (denied, or dispatched).</returns>
    public Task<AgentAdministrationOutcome> DisableAsync(
        ProviderCatalogAdministrationRequest request,
        DisableProviderModelEntry command,
        CancellationToken ct)
        => DispatchAsync(request, nameof(DisableProviderModelEntry), command, ct);

    /// <summary>Dispatches a platform-owned tenant enablement decision.</summary>
    public Task<AgentAdministrationOutcome> SetTenantEnablementAsync(
        ProviderCatalogAdministrationRequest request,
        SetTenantProviderModelEnablement command,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(command);
        return DispatchTenantAsync(request, command.TenantId, nameof(SetTenantProviderModelEnablement), command,
            TenantProviderEnablementAggregate.PlatformOperatorExtensionKey, request.IsPlatformOperator, ct);
    }

    /// <summary>Dispatches a tenant administrator's terms decision.</summary>
    public Task<AgentAdministrationOutcome> DecideDataHandlingAsync(
        ProviderCatalogAdministrationRequest request,
        DecideProviderDataHandling command,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(command);
        return DispatchTenantAsync(request, request.TenantId, nameof(DecideProviderDataHandling), command,
            TenantProviderEnablementAggregate.TenantAdministratorExtensionKey, request.IsProviderAdmin, ct);
    }

    private async Task<AgentAdministrationOutcome> DispatchAsync<TCommand>(
        ProviderCatalogAdministrationRequest request,
        string commandType,
        TCommand command,
        CancellationToken ct)
        where TCommand : class
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(command);

        if (!request.IsPlatformOperator || request.Authority?.IsCurrent == false)
        {
            return AgentAdministrationOutcome.Denied();
        }

        (string providerId, string modelId, string? configurationReferenceId, bool observesConfiguration) = command switch
        {
            CreateProviderModelEntry value => (value.ProviderId, value.ModelId, value.ConfigurationReferenceId, true),
            UpdateProviderModelEntry value => (value.ProviderId, value.ModelId, value.ConfigurationReferenceId, true),
            EnableProviderModelEntry value => (value.ProviderId, value.ModelId, (string?)null, false),
            DisableProviderModelEntry value => (value.ProviderId, value.ModelId, (string?)null, false),
            _ => throw new InvalidOperationException("Unsupported provider catalog command."),
        };

        string entryId = ProviderCatalogIdentity.EntryId(providerId, modelId);
        ProviderSecretReferenceObservation? observation = null;
        ProviderConfigurationState? observedConfigurationState = observesConfiguration
            ? ProviderConfigurationState.NotConfigured
            : null;
        if (observesConfiguration && ProviderCatalogAggregate.IsSafeConfigurationReference(configurationReferenceId))
        {
            ProviderSecretReferenceObservation? rawObservation;
            try
            {
                rawObservation = await _secretObserver
                    .ObserveAsync(providerId, modelId, configurationReferenceId!, ct)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                if (request.Authority?.IsCurrent == false)
                {
                    return AgentAdministrationOutcome.Denied();
                }

                rawObservation = ProviderSecretReferenceObservation.Unavailable(_clock.GetUtcNow());
            }

            ct.ThrowIfCancellationRequested();
            if (request.Authority?.IsCurrent == false)
            {
                return AgentAdministrationOutcome.Denied();
            }

            observation = NormalizeObservation(rawObservation, _clock);
            observedConfigurationState = observation.IsResolvable
                ? ProviderConfigurationState.Configured
                : ProviderConfigurationState.NotConfigured;
        }

        var envelope = new AgentCommandIntent(
            request.MessageId,
            ProviderCatalogIdentity.PlatformTenantId,
            ProviderCatalogAggregate.Domain,
            entryId,
            commandType,
            JsonSerializer.SerializeToUtf8Bytes(command),
            request.CorrelationId,
            CausationId: null,
            request.ActorUserId,
            BuildTrustedExtensions(request.ClientSuppliedExtensions, observation)) { Authority = request.Authority };

        SubmitCommandResponse receipt = await _dispatcher.DispatchAsync(envelope, ct).ConfigureAwait(false);

        return AgentAdministrationOutcome.FromDispatch(receipt) with
        {
            ObservedConfigurationState = observedConfigurationState,
        };
    }

    private static ProviderSecretReferenceObservation NormalizeObservation(
        ProviderSecretReferenceObservation? observation,
        TimeProvider clock)
    {
        if (observation is not null
            && observation.HasValidTimestamp
            && Enum.IsDefined(observation.Outcome)
            && observation.Outcome != ProviderSecretObservationOutcome.Unknown)
        {
            return observation;
        }

        return ProviderSecretReferenceObservation.Unavailable(clock.GetUtcNow());
    }

    private static Dictionary<string, string> BuildTrustedExtensions(
        IReadOnlyDictionary<string, string>? clientSupplied,
        ProviderSecretReferenceObservation? observation = null)
    {
        var extensions = new Dictionary<string, string>(StringComparer.Ordinal);

        if (clientSupplied is not null)
        {
            foreach ((string key, string value) in clientSupplied)
            {
                if (!Hexalith.Agents.Contracts.Security.AgentTrustedExtensionKeys.IsReserved(key) && Array.IndexOf(_reservedExtensionKeys, key) < 0)
                {
                    extensions[key] = value;
                }
            }
        }

        extensions[ProviderCatalogAggregate.ProviderAdminExtensionKey] = "true";
        if (observation is not null)
        {
            extensions[ProviderCatalogAggregate.ConfigurationObservationExtensionKey] = observation.Outcome.ToString();
            extensions[ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey] =
                AgentSetupTrustedExtensions.FormatCanonicalObservedAt(observation.ObservedAt);
        }

        return extensions;
    }

    private async Task<AgentAdministrationOutcome> DispatchTenantAsync<TCommand>(
        ProviderCatalogAdministrationRequest request,
        string tenantId,
        string commandType,
        TCommand command,
        string authorityKey,
        bool authorized,
        CancellationToken ct)
        where TCommand : class
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(command);
        if (!authorized || request.Authority?.IsCurrent == false || string.IsNullOrWhiteSpace(tenantId)
            || string.Equals(tenantId, ProviderCatalogIdentity.PlatformTenantId, StringComparison.Ordinal))
        {
            return AgentAdministrationOutcome.Denied();
        }

        Dictionary<string, string> extensions = BuildTrustedExtensions(request.ClientSuppliedExtensions);
        extensions.Remove(ProviderCatalogAggregate.ProviderAdminExtensionKey);
        extensions[authorityKey] = "true";
        var envelope = new AgentCommandIntent(
            request.MessageId,
            tenantId,
            TenantProviderEnablementAggregate.Domain,
            tenantId,
            commandType,
            JsonSerializer.SerializeToUtf8Bytes(command),
            request.CorrelationId,
            CausationId: null,
            request.ActorUserId,
            extensions) { Authority = request.Authority };
        SubmitCommandResponse receipt = await _dispatcher.DispatchAsync(envelope, ct).ConfigureAwait(false);
        return AgentAdministrationOutcome.FromDispatch(receipt);
    }
}
