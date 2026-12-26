using System.Text.Json;

using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.Agents.TenantProviderEnablement;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

namespace Hexalith.Agents.Server.Application.Agents;

/// <summary>Migrates an explicit, complete legacy catalog inventory through EventStore commands.</summary>
public sealed class ProviderCatalogMigrationService(
    ProviderCatalogAdministrationOrchestrator catalog,
    IAgentAdministrationContextProvider contextProvider,
    IAgentCommandIdentityFactory identities,
    IReadModelStore readModels,
    IOptions<ProviderCatalogReadModelOptions> options,
    TimeProvider? clock = null,
    IEventStoreGatewayClient? gateway = null,
    IAgentCommandStatusReader? statusReader = null)
{
    // Mirrors the platform aggregate's allow-list. The legacy aggregate accepted undefined bits, and a
    // rejected create after earlier groups commit would leave a partial migration.
    private const ProviderModelCapabilityFlags SafeCapabilityFlags = ProviderModelCapabilityFlags.Streaming
        | ProviderModelCapabilityFlags.ToolCalling
        | ProviderModelCapabilityFlags.Vision
        | ProviderModelCapabilityFlags.StructuredOutput;

    private const int VerificationAttempts = 80;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly IEventStoreGatewayClient? _gateway = gateway;
    private readonly IAgentCommandStatusReader? _statusReader = statusReader;

    /// <summary>Reads persisted legacy catalogs, preflights targets, and dispatches only missing targets.</summary>
    public Task<ProviderCatalogMigrationResult> MigrateAsync(
        IReadOnlyCollection<string> legacyTenantIds,
        CancellationToken cancellationToken = default)
        => MigrateAsync(legacyTenantIds, correlationId: null, cancellationToken);

    /// <summary>Migrates the inventory with an optional correlation ID supplied by the caller.</summary>
    /// <param name="legacyTenantIds">The complete legacy tenant inventory.</param>
    /// <param name="correlationId">Optional canonical request correlation shared by the batch's commands.</param>
    /// <param name="cancellationToken">The request cancellation token.</param>
    /// <returns>The migration outcome and target counts.</returns>
    internal async Task<ProviderCatalogMigrationResult> MigrateAsync(
        IReadOnlyCollection<string> legacyTenantIds,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(legacyTenantIds);
        cancellationToken.ThrowIfCancellationRequested();
        AgentAdministrationContext actor;
        try
        {
            actor = await contextProvider.GetContextAsync(true, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new("NotAuthorized", 0, 0);
        }

        if (!actor.IsPlatformOperator || string.IsNullOrWhiteSpace(actor.ActorUserId) || !actor.HasCurrentAuthority)
        {
            return new("NotAuthorized", 0, 0);
        }

        if (correlationId is not null
            && (!NUlid.Ulid.TryParse(correlationId, out NUlid.Ulid parsed)
                || !string.Equals(parsed.ToString(), correlationId, StringComparison.Ordinal)))
        {
            return new("ValidationFailed", 0, 0);
        }

        if (_statusReader?.SupportsScope(ProviderCatalogIdentity.PlatformTenantId, ProviderCatalogAggregate.Domain) != true)
        {
            return new("Unavailable", 0, 0);
        }

        return await MigrateCoreAsync(actor, legacyTenantIds, correlationId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ProviderCatalogMigrationResult> MigrateCoreAsync(
        AgentAdministrationContext actor,
        IReadOnlyCollection<string> legacyTenantIds,
        string? correlationId,
        CancellationToken cancellationToken)
    {
        int platformCount = 0;
        int tenantCount = 0;
        try
        {
        string[] tenantIds = [.. legacyTenantIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        if (tenantIds.Length == 0 || tenantIds.Any(string.IsNullOrWhiteSpace)
            || tenantIds.Contains(ProviderCatalogIdentity.PlatformTenantId, StringComparer.Ordinal))
        {
            return new("InvalidLegacyInventory", 0, 0);
        }

        ProviderCatalogReadModel[] ordered = new ProviderCatalogReadModel[tenantIds.Length];
        for (int index = 0; index < tenantIds.Length; index++)
        {
            ordered[index] = (await readModels.GetAsync<ProviderCatalogReadModel>(options.Value.StateStoreName,
                ProviderCatalogReadModelAddresses.Detail(tenantIds[index]), cancellationToken).ConfigureAwait(false)).Value!;
            EnsureCurrent(actor, cancellationToken);
            if (ordered[index] is null)
            {
                return new("InvalidLegacyInventory", 0, 0);
            }
        }
        if (ordered.Where((item, index) => string.IsNullOrWhiteSpace(item.TenantId)
            || !string.Equals(item.TenantId, tenantIds[index], StringComparison.Ordinal)
            || !string.Equals(item.CatalogId, item.TenantId, StringComparison.Ordinal)).Any())
        {
            return new("InvalidLegacyInventory", 0, 0);
        }

        // A legacy projection is only a migration source after its own EventStore stream has caught up.
        // The legacy write path is frozen, but a command committed before the freeze may still be delivered.
        for (int index = 0; index < tenantIds.Length; index++)
        {
            if (!await IsLegacyProjectionCurrentAsync(tenantIds[index], ordered[index], cancellationToken).ConfigureAwait(false))
            {
                EnsureCurrent(actor, cancellationToken);
                return new("AuthoritativePending", 0, 0);
            }
            EnsureCurrent(actor, cancellationToken);
        }
        Dictionary<string, long> sourceCheckpoints = tenantIds.Select((tenantId, index) =>
                new KeyValuePair<string, long>(tenantId, LegacyCheckpoint(tenantId, ordered[index])))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        if (ordered.SelectMany(model => model.Entries).Any(entry => entry.Pricing is not { } pricing
            || !Iso4217CurrencyCodes.IsValid(pricing.Currency)
            || pricing.InputTokenUnitPrice < 0 || pricing.OutputTokenUnitPrice < 0
            || pricing.PricingVersion < 0
            || (entry.SafeCapabilityFlags & ~SafeCapabilityFlags) != 0
            || entry.DataHandling is not null
                && ProviderDataHandlingPolicy.Validate(entry.DataHandling, current: null, allowHistoricalVersion: true) is not null))
        {
            return new("InvalidLegacyInventory", 0, 0);
        }

        var groups = ordered.SelectMany(model => model.Entries.Select(entry => (model, entry)))
            .GroupBy(item => ProviderCatalogState.EntryKey(item.entry.ProviderId, item.entry.ModelId), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal).ToArray();
        foreach (var group in groups)
        {
            string[] fingerprints = [.. group.Select(item => MetadataFingerprint(item.entry)).Distinct(StringComparer.Ordinal)];
            if (fingerprints.Length != 1)
            {
                return new("DivergentLegacyMetadata", 0, 0);
            }
        }

        ProviderCatalogReadModel? platform = await ReadPlatformAsync(cancellationToken).ConfigureAwait(false);
        EnsureCurrent(actor, cancellationToken);
        // A missing projection may be an uncreated stream. A returned projection with the wrong scope
        // is not absence and cannot justify probing a target head or constructing a migration command.
        if (platform is not null && !platform.IsPlatformScoped())
        {
            return new("Unavailable", 0, 0);
        }

        Dictionary<string, TenantProviderEnablementReadModel?> tenantTargets = new(StringComparer.Ordinal);
        foreach (string tenantId in tenantIds)
        {
            TenantProviderEnablementReadModel? target = await ReadTenantAsync(tenantId, cancellationToken).ConfigureAwait(false);
            EnsureCurrent(actor, cancellationToken);
            if (target is not null && !target.IsScopedTo(tenantId))
            {
                return new("Unavailable", 0, 0);
            }

            tenantTargets[tenantId] = target;
        }
        Dictionary<string, long> platformCheckpoints = new(StringComparer.Ordinal);
        Dictionary<string, long> tenantCheckpoints = tenantIds.ToDictionary(
            tenantId => tenantId,
            tenantId => tenantTargets[tenantId]?.LastSequenceNumber ?? 0,
            StringComparer.Ordinal);

        // Preflight never treats a projected target as authoritative until the target stream agrees.
        // This also detects a committed create whose projection has not appeared yet.
        foreach (var group in groups)
        {
            ProviderCatalogEntryView source = group.First().entry;
            string aggregateId = ProviderCatalogIdentity.EntryId(source.ProviderId, source.ModelId);
            platformCheckpoints[aggregateId] = platform?.StreamSequences.GetValueOrDefault(aggregateId) ?? 0;
            if (!await IsTargetCurrentAsync(ProviderCatalogIdentity.PlatformTenantId,
                ProviderCatalogAggregate.Domain, aggregateId,
                platformCheckpoints[aggregateId], cancellationToken).ConfigureAwait(false))
            {
                EnsureCurrent(actor, cancellationToken);
                return new("AuthoritativePending", 0, 0);
            }
            EnsureCurrent(actor, cancellationToken);
        }

        foreach (string tenantId in tenantIds)
        {
            if (!await IsTargetCurrentAsync(tenantId, TenantProviderEnablementAggregate.Domain, tenantId,
                tenantTargets[tenantId]?.LastSequenceNumber ?? 0, cancellationToken).ConfigureAwait(false))
            {
                EnsureCurrent(actor, cancellationToken);
                return new("AuthoritativePending", 0, 0);
            }
            EnsureCurrent(actor, cancellationToken);
        }

        // Resolve all existing-target conflicts before the first dispatch. A partial migration never overwrites
        // a different target, and an exact repeat has no work to submit.
        foreach (var group in groups)
        {
            ProviderCatalogEntryView source = group.First().entry;
            string provenance = PlatformProvenance(source);
            ProviderCatalogEntryView? target = Find(platform, source);
            bool expectedEnabled = group.Any(item => CanEnable(item.entry));
            if (target is not null
                && !(PlatformMetadataMatches(target, source, provenance)
                    && PlatformStatusAccepts(target, expectedEnabled, allowUpgrade: true)))
            {
                return new("TargetConflict", 0, 0);
            }

            foreach (var (model, entry) in group)
            {
                TenantProviderEntryState? tenantTarget = Find(tenantTargets[model.TenantId], entry);
                if (tenantTarget is not null && !TenantMatches(tenantTarget, entry, TenantProvenance(model)))
                {
                    return new("TargetConflict", 0, 0);
                }
            }
        }

        Dictionary<string, ProviderConfigurationState> observedPlatformStates = new(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            ProviderCatalogEntryView entry = group.First().entry;
            string provenance = PlatformProvenance(entry);
            bool platformEnabled = group.Any(item => CanEnable(item.entry));
            var create = new CreateProviderModelEntry(
                entry.ProviderId, entry.ModelId, entry.DisplayLabel,
                platformEnabled,
                entry.SupportsTextGeneration,
                entry.ContextWindowTokenLimit,
                entry.MaxOutputTokenLimit,
                entry.TimeoutPolicy,
                entry.SafeCapabilityFlags,
                entry.ConfigurationReferenceId,
                entry.Pricing!,
                entry.DataHandling,
                provenance,
                entry.CapabilityVersion);
            if (Find(platform, entry) is null)
            {
                ProviderCatalogAdministrationRequest request = Request(actor, ProviderCatalogIdentity.PlatformTenantId, correlationId);
                AgentAdministrationOutcome outcome = await catalog.CreateAsync(request, create, cancellationToken).ConfigureAwait(false);
                if (!outcome.Authorized)
                {
                    return LostAuthority(platformCount, tenantCount);
                }
                if (!outcome.Dispatched)
                {
                    return new("DispatchFailed", platformCount, tenantCount);
                }

                ProviderConfigurationState expectedConfigurationState =
                    outcome.ObservedConfigurationState ?? ProviderConfigurationState.NotConfigured;
                string platformEntryId = ProviderCatalogIdentity.EntryId(entry.ProviderId, entry.ModelId);
                observedPlatformStates[platformEntryId] = expectedConfigurationState;
                platformCount++;
                string commandResult = await WaitForCommandAsync(request, outcome, actor.Authority, cancellationToken).ConfigureAwait(false);
                if (commandResult != "Completed")
                {
                    return new(commandResult, platformCount, tenantCount);
                }
                if (!await WaitForPlatformAsync(entry, provenance, platformEnabled, expectedConfigurationState,
                    request.MessageId, actor.Authority, cancellationToken).ConfigureAwait(false))
                {
                    return new("AuthoritativePending", platformCount, tenantCount);
                }

                platform = await ReadPlatformAsync(cancellationToken).ConfigureAwait(false);
                EnsureCurrent(actor, cancellationToken);
                if (platform?.IsPlatformScoped() != true)
                {
                    return new("AuthoritativePending", platformCount, tenantCount);
                }

                platformCheckpoints[platformEntryId] =
                    platform.StreamSequences.GetValueOrDefault(platformEntryId);
            }
            else if (platformEnabled && Find(platform, entry)?.Status == ProviderModelStatus.Disabled)
            {
                ProviderCatalogAdministrationRequest request = Request(actor, ProviderCatalogIdentity.PlatformTenantId, correlationId);
                AgentAdministrationOutcome outcome = await catalog.EnableAsync(
                    request,
                    new EnableProviderModelEntry(entry.ProviderId, entry.ModelId,
                        Find(platform, entry)?.LifecycleRevision), cancellationToken).ConfigureAwait(false);
                if (!outcome.Authorized)
                {
                    return LostAuthority(platformCount, tenantCount);
                }
                if (!outcome.Dispatched)
                {
                    return new("DispatchFailed", platformCount, tenantCount);
                }

                platformCount++;
                string commandResult = await WaitForCommandAsync(request, outcome, actor.Authority, cancellationToken).ConfigureAwait(false);
                if (commandResult != "Completed")
                {
                    return new(commandResult, platformCount, tenantCount);
                }
                if (!await WaitForPlatformAsync(entry, provenance, enabled: true, expectedConfigurationState: null,
                    request.MessageId, actor.Authority, cancellationToken).ConfigureAwait(false))
                {
                    return new("AuthoritativePending", platformCount, tenantCount);
                }

                platform = await ReadPlatformAsync(cancellationToken).ConfigureAwait(false);
                EnsureCurrent(actor, cancellationToken);
                if (platform?.IsPlatformScoped() != true)
                {
                    return new("AuthoritativePending", platformCount, tenantCount);
                }

                platformCheckpoints[ProviderCatalogIdentity.EntryId(entry.ProviderId, entry.ModelId)] =
                    platform.StreamSequences.GetValueOrDefault(ProviderCatalogIdentity.EntryId(entry.ProviderId, entry.ModelId));
            }
            foreach (var (model, tenantEntry) in group)
            {
                if (Find(tenantTargets[model.TenantId], tenantEntry) is not null)
                {
                    continue;
                }

                var enablement = new SetTenantProviderModelEnablement(
                    model.TenantId, tenantEntry.ProviderId, tenantEntry.ModelId,
                    CanEnable(tenantEntry),
                    ExpectedRevision: tenantTargets[model.TenantId]?.State.Revision ?? 0,
                    tenantEntry.DataHandling,
                    TenantProvenance(model));
                ProviderCatalogAdministrationRequest request = Request(actor, model.TenantId, correlationId);
                AgentAdministrationOutcome outcome = await catalog.SetTenantEnablementAsync(request, enablement, cancellationToken).ConfigureAwait(false);
                if (!outcome.Authorized)
                {
                    return LostAuthority(platformCount, tenantCount);
                }
                if (!outcome.Dispatched)
                {
                    return new("DispatchFailed", platformCount, tenantCount);
                }

                tenantCount++;
                string commandResult = await WaitForCommandAsync(request, outcome, actor.Authority, cancellationToken).ConfigureAwait(false);
                if (commandResult != "Completed")
                {
                    return new(commandResult, platformCount, tenantCount);
                }
                if (!await WaitForTenantAsync(model.TenantId, tenantEntry, TenantProvenance(model),
                    request.MessageId, actor.Authority, cancellationToken).ConfigureAwait(false))
                {
                    return new("AuthoritativePending", platformCount, tenantCount);
                }

                TenantProviderEnablementReadModel? target = await ReadTenantAsync(model.TenantId, cancellationToken).ConfigureAwait(false);
                EnsureCurrent(actor, cancellationToken);
                if (target?.IsScopedTo(model.TenantId) != true)
                {
                    return new("AuthoritativePending", platformCount, tenantCount);
                }

                tenantTargets[model.TenantId] = target;
                tenantCheckpoints[model.TenantId] = target.LastSequenceNumber;
            }
        }

        // A target checked early in a multi-entry run may have changed while later targets were dispatched.
        // Re-read every target before reporting a fully confirmed migration.
        ProviderCatalogReadModel? finalPlatform = await ReadPlatformAsync(cancellationToken).ConfigureAwait(false);
        EnsureCurrent(actor, cancellationToken);
        if (finalPlatform is not null && !finalPlatform.IsPlatformScoped())
        {
            return UnverifiedTarget(platformCount, tenantCount);
        }

        Dictionary<string, TenantProviderEnablementReadModel?> finalTenants = new(StringComparer.Ordinal);
        foreach (string tenantId in tenantIds)
        {
            TenantProviderEnablementReadModel? finalTenant = await ReadTenantAsync(tenantId, cancellationToken).ConfigureAwait(false);
            EnsureCurrent(actor, cancellationToken);
            if (finalTenant is not null && !finalTenant.IsScopedTo(tenantId))
            {
                return UnverifiedTarget(platformCount, tenantCount);
            }

            finalTenants[tenantId] = finalTenant;
            if ((finalTenant?.LastSequenceNumber ?? 0) != tenantCheckpoints[tenantId]
                || !await IsTargetCurrentAsync(tenantId, TenantProviderEnablementAggregate.Domain, tenantId,
                    tenantCheckpoints[tenantId], cancellationToken).ConfigureAwait(false))
            {
                EnsureCurrent(actor, cancellationToken);
                return new("AuthoritativePending", platformCount, tenantCount);
            }
            EnsureCurrent(actor, cancellationToken);
        }

        foreach (var group in groups)
        {
            ProviderCatalogEntryView source = group.First().entry;
            string aggregateId = ProviderCatalogIdentity.EntryId(source.ProviderId, source.ModelId);
            if (finalPlatform?.StreamSequences.GetValueOrDefault(aggregateId) != platformCheckpoints[aggregateId]
                || !await IsTargetCurrentAsync(ProviderCatalogIdentity.PlatformTenantId,
                ProviderCatalogAggregate.Domain, aggregateId,
                platformCheckpoints[aggregateId],
                cancellationToken).ConfigureAwait(false))
            {
                EnsureCurrent(actor, cancellationToken);
                return new("AuthoritativePending", platformCount, tenantCount);
            }
            EnsureCurrent(actor, cancellationToken);

            ProviderCatalogEntryView? target = Find(finalPlatform, source);
            ProviderConfigurationState? expectedConfigurationState = observedPlatformStates.TryGetValue(aggregateId, out ProviderConfigurationState observed)
                ? observed
                : null;
            if (target is null || !PlatformMetadataMatches(target, source, PlatformProvenance(source), expectedConfigurationState)
                || !PlatformStatusAccepts(target, group.Any(item => CanEnable(item.entry)), allowUpgrade: false))
            {
                return new("TargetConflict", platformCount, tenantCount);
            }

            foreach (var (model, entry) in group)
            {
                TenantProviderEntryState? tenantTarget = Find(finalTenants[model.TenantId], entry);
                if (tenantTarget is null || !TenantMatches(tenantTarget, entry, TenantProvenance(model)))
                {
                    return new("TargetConflict", platformCount, tenantCount);
                }
            }
        }

        // A legacy command admitted before the write freeze can commit during dispatch. Recheck the
        // original source heads after all targets; an equal-looking later projection is not the source copied.
        foreach (string tenantId in tenantIds)
        {
            if (!await IsLegacyCheckpointCurrentAsync(tenantId, sourceCheckpoints[tenantId], cancellationToken)
                .ConfigureAwait(false))
            {
                EnsureCurrent(actor, cancellationToken);
                return new("AuthoritativePending", platformCount, tenantCount);
            }
            EnsureCurrent(actor, cancellationToken);
        }

        return new(platformCount == 0 && tenantCount == 0 ? "NoOp" : "ProjectionConfirmed", platformCount, tenantCount);
        }
        catch (AgentCommandAuthorityExpiredException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return LostAuthority(platformCount, tenantCount);
        }
    }

    private static ProviderCatalogMigrationResult UnverifiedTarget(int platformCount, int tenantCount)
        => new(platformCount == 0 && tenantCount == 0 ? "Unavailable" : "AuthoritativePending",
            platformCount, tenantCount);

    private static ProviderCatalogMigrationResult LostAuthority(int platformCount, int tenantCount)
        => new(platformCount == 0 && tenantCount == 0 ? "NotAuthorized" : "AuthoritativePending",
            platformCount, tenantCount);

    private static void EnsureCurrent(AgentAdministrationContext actor, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        actor.Authority?.ThrowIfNotCurrent();
    }

    private ProviderCatalogAdministrationRequest Request(AgentAdministrationContext actor, string tenantId, string? correlationId)
        => new(identities.NewMessageId(), correlationId ?? identities.NewCorrelationId(), tenantId, actor.ActorUserId,
            IsProviderAdmin: false, IsPlatformOperator: true)
        {
            Authority = actor.Authority,
        };

    private Task<ProviderCatalogReadModel?> ReadPlatformAsync(CancellationToken ct)
        => ReadAsync<ProviderCatalogReadModel>(ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId), ct);

    private async Task<bool> IsTargetCurrentAsync(string tenantId, string domain, string aggregateId,
        long projectedSequence, CancellationToken ct)
    {
        if (_gateway is null)
        {
            return false;
        }

        try
        {
            StreamReadPage page = await _gateway.ReadStreamAsync(
                new StreamReadRequest(tenantId, domain, aggregateId, PageSize: 1), ct).ConfigureAwait(false);
            return string.Equals(page.Tenant, tenantId, StringComparison.Ordinal)
                && string.Equals(page.Domain, domain, StringComparison.Ordinal)
                && string.Equals(page.AggregateId, aggregateId, StringComparison.Ordinal)
                && page.Metadata.LatestSequence == projectedSequence;
        }
        catch (EventStoreGatewayException exception) when (projectedSequence == 0
            && exception.StatusCode == 404
            && string.Equals(exception.ReasonCode, StreamReplayReasonCodes.MissingStream, StringComparison.Ordinal))
        {
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<string> WaitForCommandAsync(ProviderCatalogAdministrationRequest request,
        AgentAdministrationOutcome outcome, AgentAuthorityValidity? authority, CancellationToken ct)
    {
        if (_statusReader is null || outcome.Receipt is not { } receipt
            || !string.Equals(receipt.MessageId, request.MessageId, StringComparison.Ordinal)
            || !string.Equals(receipt.CorrelationId, request.CorrelationId, StringComparison.Ordinal))
        {
            return "UnableToVerify";
        }

        string domain = string.Equals(request.TenantId, ProviderCatalogIdentity.PlatformTenantId, StringComparison.Ordinal)
            ? ProviderCatalogAggregate.Domain
            : TenantProviderEnablementAggregate.Domain;
        DateTimeOffset deadline = _clock.GetUtcNow().AddSeconds(8);
        int attempts = 0;
        do
        {
            CommandStatusQueryResponse? status;
            try
            {
                status = await _statusReader
                    .ReadAsync(request.TenantId, domain, request.MessageId, request.CorrelationId, ct)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException
                and not AgentCommandAuthorityExpiredException)
            {
                ct.ThrowIfCancellationRequested();
                authority?.ThrowIfNotCurrent();
                return "UnableToVerify";
            }

            ct.ThrowIfCancellationRequested();
            authority?.ThrowIfNotCurrent();

            if (status is not null)
            {
                if (!string.Equals(status.MessageId, request.MessageId, StringComparison.Ordinal)
                    || !string.Equals(status.TenantId, request.TenantId, StringComparison.Ordinal)
                    || !string.Equals(status.Domain, domain, StringComparison.Ordinal)
                    || !string.Equals(status.CorrelationId, request.CorrelationId, StringComparison.Ordinal))
                {
                    return "UnableToVerify";
                }

                if (status.IsRejected)
                {
                    return "Rejected";
                }

                if (status.StatusCode == (int)CommandStatus.Completed
                    && string.Equals(status.Status, nameof(CommandStatus.Completed), StringComparison.Ordinal))
                {
                    return status.EventCount switch
                    {
                        > 0 => "Completed",
                        0 => "TargetConflict",
                        _ => "UnableToVerify",
                    };
                }

                if (status.StatusCode == (int)CommandStatus.PublishFailed)
                {
                    return "AuthoritativePending";
                }

                if (status.StatusCode == (int)CommandStatus.TimedOut
                    || status.StatusCode == (int)CommandStatus.Rejected && status.Retryable is not true)
                {
                    return "DispatchFailed";
                }
            }

            if (++attempts >= VerificationAttempts)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), _clock, ct).ConfigureAwait(false);
        }
        while (_clock.GetUtcNow() < deadline);
        ct.ThrowIfCancellationRequested();
        authority?.ThrowIfNotCurrent();
        return "AuthoritativePending";
    }

    private async Task<bool> IsLegacyProjectionCurrentAsync(string tenantId, ProviderCatalogReadModel projection, CancellationToken ct)
    {
        long projected = LegacyCheckpoint(tenantId, projection);
        return (projected > 0 || projection.Entries.Count == 0)
            && await IsLegacyCheckpointCurrentAsync(tenantId, projected, ct).ConfigureAwait(false);
    }

    private static long LegacyCheckpoint(string tenantId, ProviderCatalogReadModel projection)
    {
        long projected = projection.StreamSequences.GetValueOrDefault(tenantId);
        return projected == 0 ? projection.LastSequenceNumber : projected;
    }

    private async Task<bool> IsLegacyCheckpointCurrentAsync(string tenantId, long expectedSequence, CancellationToken ct)
    {
        if (_gateway is null)
        {
            return false;
        }

        try
        {
            StreamReadPage page = await _gateway.ReadStreamAsync(
                new StreamReadRequest(tenantId, ProviderCatalogAggregate.Domain, tenantId, PageSize: 1), ct).ConfigureAwait(false);
            if (!string.Equals(page.Tenant, tenantId, StringComparison.Ordinal)
                || !string.Equals(page.Domain, ProviderCatalogAggregate.Domain, StringComparison.Ordinal)
                || !string.Equals(page.AggregateId, tenantId, StringComparison.Ordinal)
                || page.Metadata.LatestSequence < 0)
            {
                return false;
            }

            return expectedSequence == page.Metadata.LatestSequence;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return false;
        }
    }

    private Task<TenantProviderEnablementReadModel?> ReadTenantAsync(string tenantId, CancellationToken ct)
        => ReadAsync<TenantProviderEnablementReadModel>(TenantProviderEnablementReadModelAddresses.Detail(tenantId), ct);

    private async Task<T?> ReadAsync<T>(string key, CancellationToken ct)
        where T : class
        => (await readModels.GetAsync<T>(options.Value.StateStoreName, key, ct).ConfigureAwait(false)).Value;

    private async Task<bool> WaitForPlatformAsync(ProviderCatalogEntryView source, string provenance,
        bool enabled, ProviderConfigurationState? expectedConfigurationState, string messageId,
        AgentAuthorityValidity? authority, CancellationToken ct)
    {
        DateTimeOffset deadline = _clock.GetUtcNow().AddSeconds(8);
        int attempts = 0;
        do
        {
            ProviderCatalogReadModel? model;
            try
            {
                model = await ReadPlatformAsync(ct).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                throw;
            }
            ct.ThrowIfCancellationRequested();
            authority?.ThrowIfNotCurrent();
            if (model is not null && !model.IsPlatformScoped())
            {
                return false;
            }

            ProviderCatalogEntryView? target = Find(model, source);
            string entryId = ProviderCatalogIdentity.EntryId(source.ProviderId, source.ModelId);
            if (target is not null && PlatformMatches(target, source, provenance, enabled, expectedConfigurationState)
                && model!.StreamCommandMessageIds.GetValueOrDefault(entryId)?.Contains(messageId, StringComparer.Ordinal) == true)
            {
                return true;
            }

            if (++attempts >= VerificationAttempts)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), _clock, ct).ConfigureAwait(false);
        }
        while (_clock.GetUtcNow() < deadline);
        ct.ThrowIfCancellationRequested();
        authority?.ThrowIfNotCurrent();
        return false;
    }

    private async Task<bool> WaitForTenantAsync(string tenantId, ProviderCatalogEntryView source,
        string provenance, string messageId, AgentAuthorityValidity? authority, CancellationToken ct)
    {
        DateTimeOffset deadline = _clock.GetUtcNow().AddSeconds(8);
        int attempts = 0;
        do
        {
            TenantProviderEnablementReadModel? model;
            try
            {
                model = await ReadTenantAsync(tenantId, ct).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                throw;
            }
            ct.ThrowIfCancellationRequested();
            authority?.ThrowIfNotCurrent();
            if (model is not null && !model.IsScopedTo(tenantId))
            {
                return false;
            }

            TenantProviderEntryState? target = Find(model, source);
            if (target is not null && model!.ProjectedCommandMessageIds.Contains(messageId, StringComparer.Ordinal))
            {
                return TenantMatches(target, source, provenance);
            }

            if (++attempts >= VerificationAttempts)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), _clock, ct).ConfigureAwait(false);
        }
        while (_clock.GetUtcNow() < deadline);
        ct.ThrowIfCancellationRequested();
        authority?.ThrowIfNotCurrent();
        return false;
    }

    private static ProviderCatalogEntryView? Find(ProviderCatalogReadModel? model, ProviderCatalogEntryView source)
        => model?.Entries.FirstOrDefault(item => item.ProviderId == source.ProviderId && item.ModelId == source.ModelId);

    private static TenantProviderEntryState? Find(TenantProviderEnablementReadModel? model, ProviderCatalogEntryView source)
        => model?.State.Entries.GetValueOrDefault(ProviderCatalogState.EntryKey(source.ProviderId, source.ModelId));

    private static bool PlatformMatches(ProviderCatalogEntryView target, ProviderCatalogEntryView source,
        string provenance, bool enabled, ProviderConfigurationState? expectedConfigurationState)
        => PlatformMetadataMatches(target, source, provenance, expectedConfigurationState)
            && target.Status == (enabled ? ProviderModelStatus.Enabled : ProviderModelStatus.Disabled);

    // A run expecting Disabled accepts an Enabled entry: an earlier run may have enabled it for another tenant,
    // and tenant enablement still governs access. Migration upgrades Disabled to Enabled only while the entry is
    // at its migrated-create lifecycle revision, so a rerun never re-enables a Platform Operator's disable.
    private static bool PlatformStatusAccepts(ProviderCatalogEntryView target, bool expectedEnabled, bool allowUpgrade)
        => target.Status == ProviderModelStatus.Enabled
            || target.Status == ProviderModelStatus.Disabled
                && (!expectedEnabled || allowUpgrade && target.LifecycleRevision == 1);

    private static bool PlatformMetadataMatches(ProviderCatalogEntryView target, ProviderCatalogEntryView source,
        string provenance, ProviderConfigurationState? expectedConfigurationState = null)
        => string.Equals(target.MigratedFrom, provenance, StringComparison.Ordinal)
            && target.ConfigurationState is ProviderConfigurationState.Configured or ProviderConfigurationState.NotConfigured
            && (!string.IsNullOrWhiteSpace(target.ConfigurationReferenceId)
                || target.ConfigurationState == ProviderConfigurationState.NotConfigured)
            && (expectedConfigurationState is null || target.ConfigurationState == expectedConfigurationState.Value)
            && string.Equals(TargetMetadataFingerprint(target), TargetMetadataFingerprint(source), StringComparison.Ordinal);

    private static bool TenantMatches(TenantProviderEntryState target, ProviderCatalogEntryView source, string provenance)
        => target.Enabled == CanEnable(source)
            && string.Equals(target.MigratedFrom, provenance, StringComparison.Ordinal);

    private static bool CanEnable(ProviderCatalogEntryView source)
        => source.Status == ProviderModelStatus.Enabled
            && source.DataHandling is { DataHandlingVersion: >= 1 } terms
            && ProviderDataHandlingPolicy.Validate(terms, current: null, allowHistoricalVersion: true) is null;

    private static string TenantProvenance(ProviderCatalogReadModel model)
        => $"legacy:{model.TenantId}:{model.CatalogId}";

    private static string PlatformProvenance(ProviderCatalogEntryView entry)
        => $"legacy:provider-model:{ProviderCatalogIdentity.EntryId(entry.ProviderId, entry.ModelId)}";

    private static string MetadataFingerprint(ProviderCatalogEntryView view)
        => JsonSerializer.Serialize(view with
        {
            Status = ProviderModelStatus.Disabled,
            IsSelectableForNewActiveUse = false,
            MigratedFrom = null,
            DataHandlingHistory = null,
            LifecycleRevision = 1,
        });

    private static string TargetMetadataFingerprint(ProviderCatalogEntryView view)
        => JsonSerializer.Serialize(view with
        {
            Status = ProviderModelStatus.Disabled,
            ConfigurationState = ProviderConfigurationState.Unknown,
            IsSelectableForNewActiveUse = false,
            MigratedFrom = null,
            DataHandlingHistory = null,
            LifecycleRevision = 1,
        });
}
