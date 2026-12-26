using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.Contracts.ProviderCatalog.Events.Rejections;

using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.Agents.ProviderCatalog;

/// <summary>
/// Pure, replay-safe aggregate for a platform-scoped governed provider/model entry (AD-2, AD-3, AD-9, AD-10).
/// Static <c>Handle(command, state, envelope) -&gt; DomainResult</c> methods (discovered by the EventStore
/// client by convention) decide success events, typed rejection events, or a deterministic no-op. The aggregate
/// performs no I/O, no provider/secret-store/Dapr access, and no wall-clock reads.
/// </summary>
/// <remarks>
/// Provider administration is gated by a trusted, server-populated command-envelope extension
/// (<c>actor:agentsProviderAdmin</c>) on the reserved <c>system</c> tenant stream. Client-provided reserved
/// extensions must be stripped by the command entry point and never trusted here.
/// </remarks>
[EventStoreDomain("provider-catalog")]
public class ProviderCatalogAggregate : EventStoreAggregate<ProviderCatalogState>
{
    /// <summary>Maximum allowed per-request timeout (10 minutes), in milliseconds.</summary>
    internal const int MaxRequestTimeoutMilliseconds = 600_000;

    /// <summary>Maximum allowed retry count for a single invocation.</summary>
    internal const int MaxRetryCount = 10;

    /// <summary>Maximum length of a safe configuration reference identifier.</summary>
    internal const int MaxConfigurationReferenceLength = 128;

    /// <summary>Maximum length of a provider/model identifier.</summary>
    internal const int MaxIdentifierLength = 128;

    /// <summary>Maximum length of the safe display label.</summary>
    internal const int MaxDisplayLabelLength = 256;

    /// <summary>The kebab-case EventStore domain this aggregate owns.</summary>
    public const string Domain = ProviderCatalogIdentity.Domain;

    // SECURITY: server-populated only (patterned after Tenants' "actor:globalAdmin"). The command entry point
    // strips client-provided reserved extensions and repopulates this key from trusted claims only.
    /// <summary>The server-populated provider-catalog administration extension key (client-stripped).</summary>
    public const string ProviderAdminExtensionKey = "actor:agentsProviderAdmin";

    /// <summary>The server-populated provider configuration-reference observation outcome key (client-stripped).</summary>
    public const string ConfigurationObservationExtensionKey = AgentSetupTrustedExtensions.ProviderConfigurationObservation;

    /// <summary>The server-populated provider configuration-reference observation timestamp key (client-stripped).</summary>
    public const string ConfigurationObservedAtExtensionKey = AgentSetupTrustedExtensions.ProviderConfigurationObservedAt;

    private static readonly Regex _configurationReferenceRegex =
        new(@"\A[A-Za-z0-9._:-]+\z", RegexOptions.Compiled);

    /// <summary>Handles creation (or idempotent re-creation) of a provider/model catalog entry.</summary>
    /// <param name="command">The create command.</param>
    /// <param name="state">The current catalog state (null before the first entry exists).</param>
    /// <param name="envelope">The command envelope (carries the catalog id and trusted authorization extension).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(CreateProviderModelEntry command, ProviderCatalogState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string catalogId = envelope.AggregateId;

        if (!IsProviderAdmin(envelope) || !ProviderCatalogIdentity.IsPlatformEntry(envelope.TenantId, catalogId, command.ProviderId, command.ModelId))
        {
            return Denied(catalogId, envelope, nameof(CreateProviderModelEntry));
        }

        if (TryGetIdentifierRejection(catalogId, command.ProviderId, command.ModelId, out DomainResult? idRejection))
        {
            return idRejection;
        }

        if (TryGetSafeCapabilityRejection(catalogId, command.ProviderId, command.ModelId,
            command.SafeCapabilityFlags, out DomainResult? flagsRejection))
        {
            return flagsRejection;
        }

        if (TryGetConfigurationRejection(catalogId, command.ProviderId, command.ModelId, command.ConfigurationReferenceId, out DomainResult? cfgRejection))
        {
            return cfgRejection;
        }

        if (TryGetMetadataRejection(
                catalogId,
                command.ProviderId,
                command.ModelId,
                command.DisplayLabel,
                command.ContextWindowTokenLimit,
                command.MaxOutputTokenLimit,
                command.TimeoutPolicy,
                out DomainResult? metaRejection))
        {
            return metaRejection;
        }

        if (TryGetPricingRejection(catalogId, command.ProviderId, command.ModelId, command.Pricing, current: null, out DomainResult? pricingRejection,
            allowHistoricalVersion: command.MigratedFrom is not null))
        {
            return pricingRejection;
        }

        if (command.InitialCapabilityVersion < 1
            || command.MigratedFrom is null && (command.InitialCapabilityVersion != 1 || command.Pricing.PricingVersion is not 0 and not 1))
        {
            return DomainResult.Rejection([new InvalidProviderModelMetadataRejection(catalogId, command.ProviderId, command.ModelId, "Invalid initial catalog version.")]);
        }

        if (command.DataHandling?.TighteningDeclaration is not null)
        {
            return DomainResult.Rejection([new InvalidProviderDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, "A tightening declaration requires a prior version.")]);
        }

        if (TryGetDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, command.DataHandling, current: null, out DomainResult? termsRejection,
            allowHistoricalVersion: command.MigratedFrom is not null))
        {
            return termsRejection;
        }

        if (command.Enabled && command.DataHandling is null)
        {
            return DomainResult.Rejection([new InvalidProviderDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, "Current terms are required to enable an entry.")]);
        }

        ProviderConfigurationState configurationState = ResolveConfigurationState(command.ConfigurationReferenceId, envelope);
        ProviderModelPricing pricing = AssignPricing(command.Pricing, current: null);
        ProviderModelEntryState? existing = FindEntry(state, command.ProviderId, command.ModelId);
        if (existing is not null)
        {
            // AC4: exact-duplicate create is a deterministic no-op; a conflicting payload is rejected and never
            // mutates state silently.
            return CreateMatchesExisting(existing, command, configurationState, pricing)
                && SameTerms(existing.DataHandling, ProviderDataHandlingPolicy.Assign(command.DataHandling, current: null))
                && string.Equals(existing.MigratedFrom, command.MigratedFrom, StringComparison.Ordinal)
                ? ProviderGovernanceDomainResult.AlreadyApplied()
                : DomainResult.Rejection([new ProviderModelEntryAlreadyExistsRejection(catalogId, command.ProviderId, command.ModelId)]);
        }

        return ProviderGovernanceDomainResult.Applied([
            new ProviderModelEntryCreated(
                catalogId,
                command.ProviderId,
                command.ModelId,
                command.DisplayLabel,
                command.Enabled,
                command.SupportsTextGeneration,
                command.ContextWindowTokenLimit,
                command.MaxOutputTokenLimit,
                command.TimeoutPolicy,
                command.SafeCapabilityFlags,
                configurationState,
                command.ConfigurationReferenceId,
                pricing,
                CapabilityVersion: command.InitialCapabilityVersion,
                ProviderDataHandlingPolicy.Assign(command.DataHandling, current: null),
                command.MigratedFrom),
        ]);
    }

    /// <summary>Handles a safe-metadata or pricing update of an existing provider/model catalog entry.</summary>
    /// <param name="command">The update command.</param>
    /// <param name="state">The current catalog state.</param>
    /// <param name="envelope">The command envelope.</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(UpdateProviderModelEntry command, ProviderCatalogState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string catalogId = envelope.AggregateId;

        if (!IsProviderAdmin(envelope) || !ProviderCatalogIdentity.IsPlatformEntry(envelope.TenantId, catalogId, command.ProviderId, command.ModelId))
        {
            return Denied(catalogId, envelope, nameof(UpdateProviderModelEntry));
        }

        if (TryGetConfigurationRejection(catalogId, command.ProviderId, command.ModelId, command.ConfigurationReferenceId, out DomainResult? cfgRejection))
        {
            return cfgRejection;
        }

        if (TryGetMetadataRejection(
                catalogId,
                command.ProviderId,
                command.ModelId,
                command.DisplayLabel,
                command.ContextWindowTokenLimit,
                command.MaxOutputTokenLimit,
                command.TimeoutPolicy,
                out DomainResult? metaRejection))
        {
            return metaRejection;
        }

        if (TryGetSafeCapabilityRejection(catalogId, command.ProviderId, command.ModelId,
            command.SafeCapabilityFlags, out DomainResult? flagsRejection))
        {
            return flagsRejection;
        }

        ProviderModelEntryState? existing = FindEntry(state, command.ProviderId, command.ModelId);
        if (existing is null)
        {
            return DomainResult.Rejection([new ProviderModelEntryNotFoundRejection(catalogId, command.ProviderId, command.ModelId)]);
        }

        if (command.ExpectedCapabilityVersion is null)
        {
            return DomainResult.Rejection([new InvalidProviderModelMetadataRejection(
                catalogId, command.ProviderId, command.ModelId, "ExpectedCapabilityVersion is required for updates.")]);
        }

        if (TryGetCapabilityVersionRejection(catalogId, command.ProviderId, command.ModelId, command.ExpectedCapabilityVersion, existing.CapabilityVersion, out DomainResult? versionRejection))
        {
            return versionRejection;
        }

        if (TryGetPricingRejection(catalogId, command.ProviderId, command.ModelId, command.Pricing, existing.Pricing, out DomainResult? pricingRejection))
        {
            return pricingRejection;
        }

        if (TryGetDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, command.DataHandling, existing.DataHandling, out DomainResult? termsRejection))
        {
            return termsRejection;
        }

        if (command.DataHandling?.TighteningDeclaration is not null)
        {
            return DomainResult.Rejection([new InvalidProviderDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, "Tightening declarations are assigned by the platform aggregate.")]);
        }

        ProviderConfigurationState configurationState = ResolveConfigurationState(command.ConfigurationReferenceId, envelope);
        ProviderModelPricing pricing = AssignPricing(command.Pricing, existing.Pricing);

        // AC4: an update that changes nothing is a deterministic no-op.
        ProviderDataHandlingRecord? dataHandling = ProviderDataHandlingPolicy.Assign(command.DataHandling, existing.DataHandling);
        if (command.DeclareDataHandlingTightening)
        {
            ProviderDataHandlingTighteningDeclaration? declaration = existing.DataHandling is { } previous
                && dataHandling is { } current
                ? ProviderDataHandlingPolicy.DeclareTightening(previous, current, envelope.UserId)
                : null;
            if (declaration is null)
            {
                return DomainResult.Rejection([new InvalidProviderDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, "Declared terms must be a complete tightening with a trusted effective time.")]);
            }

            dataHandling = dataHandling! with { TighteningDeclaration = declaration };
        }
        if (UpdateMatchesExisting(existing, command, configurationState, pricing)
            && Equals(existing.DataHandling, dataHandling))
        {
            return ProviderGovernanceDomainResult.AlreadyApplied();
        }

        if (existing.CapabilityVersion == int.MaxValue)
        {
            return DomainResult.Rejection([new InvalidProviderModelMetadataRejection(
                catalogId, command.ProviderId, command.ModelId, "Capability version is exhausted.")]);
        }

        int nextCapabilityVersion = existing.CapabilityVersion + 1;
        return ProviderGovernanceDomainResult.Applied([
            new ProviderModelEntryMetadataUpdated(
                catalogId,
                command.ProviderId,
                command.ModelId,
                command.DisplayLabel,
                command.SupportsTextGeneration,
                command.ContextWindowTokenLimit,
                command.MaxOutputTokenLimit,
                command.TimeoutPolicy,
                command.SafeCapabilityFlags,
                configurationState,
                command.ConfigurationReferenceId,
                pricing,
                nextCapabilityVersion,
                dataHandling),
        ]);
    }

    /// <summary>Handles enabling an existing provider/model catalog entry.</summary>
    /// <param name="command">The enable command.</param>
    /// <param name="state">The current catalog state.</param>
    /// <param name="envelope">The command envelope.</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(EnableProviderModelEntry command, ProviderCatalogState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string catalogId = envelope.AggregateId;

        if (!IsProviderAdmin(envelope) || !ProviderCatalogIdentity.IsPlatformEntry(envelope.TenantId, catalogId, command.ProviderId, command.ModelId))
        {
            return Denied(catalogId, envelope, nameof(EnableProviderModelEntry));
        }

        ProviderModelEntryState? existing = FindEntry(state, command.ProviderId, command.ModelId);
        if (existing is not null && command.ExpectedLifecycleRevision != existing.LifecycleRevision)
        {
            return DomainResult.Rejection([new ProviderModelLifecycleRevisionRejected(
                catalogId, command.ProviderId, command.ModelId, command.ExpectedLifecycleRevision, existing.LifecycleRevision)]);
        }
        return existing switch
        {
            null => DomainResult.Rejection([new ProviderModelEntryNotFoundRejection(catalogId, command.ProviderId, command.ModelId)]),
            { IsEnabled: true } => DomainResult.Rejection([
                new ProviderModelEntryLifecycleStateAlreadySetRejection(
                    catalogId,
                    command.ProviderId,
                    command.ModelId,
                    ProviderModelStatus.Enabled,
                    ProviderModelStatus.Enabled,
                    nameof(EnableProviderModelEntry)),
            ]),
            { DataHandling: null } => DomainResult.Rejection([new InvalidProviderDataHandlingRejection(catalogId, command.ProviderId, command.ModelId, "Current terms are required to enable an entry.")]),
            _ => ProviderGovernanceDomainResult.Applied([new ProviderModelEntryEnabled(catalogId, command.ProviderId, command.ModelId)]),
        };
    }

    /// <summary>Handles disabling an existing provider/model catalog entry (history preserved).</summary>
    /// <param name="command">The disable command.</param>
    /// <param name="state">The current catalog state.</param>
    /// <param name="envelope">The command envelope.</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(DisableProviderModelEntry command, ProviderCatalogState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string catalogId = envelope.AggregateId;

        if (!IsProviderAdmin(envelope) || !ProviderCatalogIdentity.IsPlatformEntry(envelope.TenantId, catalogId, command.ProviderId, command.ModelId))
        {
            return Denied(catalogId, envelope, nameof(DisableProviderModelEntry));
        }

        ProviderModelEntryState? existing = FindEntry(state, command.ProviderId, command.ModelId);
        if (existing is not null && command.ExpectedLifecycleRevision != existing.LifecycleRevision)
        {
            return DomainResult.Rejection([new ProviderModelLifecycleRevisionRejected(
                catalogId, command.ProviderId, command.ModelId, command.ExpectedLifecycleRevision, existing.LifecycleRevision)]);
        }
        return existing switch
        {
            null => DomainResult.Rejection([new ProviderModelEntryNotFoundRejection(catalogId, command.ProviderId, command.ModelId)]),
            { IsEnabled: false } => DomainResult.Rejection([
                new ProviderModelEntryLifecycleStateAlreadySetRejection(
                    catalogId,
                    command.ProviderId,
                    command.ModelId,
                    ProviderModelStatus.Disabled,
                    ProviderModelStatus.Disabled,
                    nameof(DisableProviderModelEntry)),
            ]),
            _ => ProviderGovernanceDomainResult.Applied([new ProviderModelEntryDisabled(catalogId, command.ProviderId, command.ModelId)]),
        };
    }

    /// <summary>
    /// Computes the safe configured-state of an entry from its configuration reference and trusted server-side
    /// resolvability observation: only a non-blank reference accompanied by a canonical <c>Resolvable</c> observation
    /// and valid canonical <c>ObservedAt</c> timestamp records <see cref="ProviderConfigurationState.Configured"/>;
    /// every absent, negative, unrecognized, or malformed observation fails closed to
    /// <see cref="ProviderConfigurationState.NotConfigured"/> (FR-4, AD-9, AD-14).
    /// </summary>
    /// <param name="configurationReferenceId">The optional safe configuration reference identifier.</param>
    /// <param name="envelope">The command envelope carrying any trusted server-populated observation extensions.</param>
    /// <returns>The resolved configuration state.</returns>
    internal static ProviderConfigurationState ResolveConfigurationState(
        string? configurationReferenceId,
        CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (!IsSafeConfigurationReference(configurationReferenceId)
            || envelope.Extensions is null
            || !envelope.Extensions.TryGetValue(ConfigurationObservationExtensionKey, out string? outcome)
            || !string.Equals(outcome, AgentSetupTrustedExtensions.ResolvableConfigurationObservation, StringComparison.Ordinal)
            || !envelope.Extensions.TryGetValue(ConfigurationObservedAtExtensionKey, out string? observedAt)
            || !AgentSetupTrustedExtensions.TryParseCanonicalObservedAt(observedAt, out _))
        {
            return ProviderConfigurationState.NotConfigured;
        }

        return ProviderConfigurationState.Configured;
    }

    /// <summary>
    /// Returns whether <paramref name="configurationReferenceId"/> is a non-blank, pattern-restricted opaque handle.
    /// </summary>
    /// <param name="configurationReferenceId">The configuration reference handle to inspect.</param>
    /// <returns><see langword="true"/> when the handle is non-blank and safe to observe.</returns>
    internal static bool IsSafeConfigurationReference(string? configurationReferenceId)
        => !string.IsNullOrWhiteSpace(configurationReferenceId)
            && configurationReferenceId.Length <= MaxConfigurationReferenceLength
            && _configurationReferenceRegex.IsMatch(configurationReferenceId);

    /// <summary>Returns whether the administrator-supplied pricing is present and valid.</summary>
    /// <param name="pricing">The pricing to inspect.</param>
    /// <returns><see langword="true"/> when currency and unit prices are valid.</returns>
    internal static bool HasValidPricing(ProviderModelPricing? pricing)
        => pricing is { PricingVersion: >= 1, InputTokenUnitPrice: > 0, OutputTokenUnitPrice: > 0 }
            && ValidatePricing(pricing, current: null, allowHistoricalVersion: true) is null;

    private static bool IsProviderAdmin(CommandEnvelope envelope)
        => envelope.Extensions?.TryGetValue(ProviderAdminExtensionKey, out string? value) == true
            && string.Equals(value, "true", StringComparison.Ordinal);

    private static DomainResult Denied(string catalogId, CommandEnvelope envelope, string commandName)
        => DomainResult.Rejection([new ProviderCatalogAdministrationDeniedRejection(catalogId, envelope.UserId, commandName)]);

    private static ProviderModelEntryState? FindEntry(ProviderCatalogState? state, string providerId, string modelId)
        => state is not null && state.Entries.TryGetValue(ProviderCatalogState.EntryKey(providerId, modelId), out ProviderModelEntryState? entry)
            ? entry
            : null;

    private static bool TryGetIdentifierRejection(string catalogId, string providerId, string modelId, [NotNullWhen(true)] out DomainResult? rejection)
    {
        string? reason = null;
        if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(modelId))
        {
            reason = "ProviderId and ModelId are required.";
        }
        else if (providerId.Length > MaxIdentifierLength || modelId.Length > MaxIdentifierLength)
        {
            reason = $"ProviderId and ModelId must not exceed {MaxIdentifierLength} characters.";
        }

        rejection = reason is null
            ? null
            : DomainResult.Rejection([new InvalidProviderModelMetadataRejection(catalogId, providerId, modelId, reason)]);
        return rejection is not null;
    }

    private static bool TryGetConfigurationRejection(
        string catalogId,
        string providerId,
        string modelId,
        string? configurationReferenceId,
        [NotNullWhen(true)] out DomainResult? rejection)
    {
        string? reason = null;
        if (!string.IsNullOrWhiteSpace(configurationReferenceId))
        {
            if (configurationReferenceId.Length > MaxConfigurationReferenceLength)
            {
                reason = $"ConfigurationReferenceId must not exceed {MaxConfigurationReferenceLength} characters.";
            }
            else if (!_configurationReferenceRegex.IsMatch(configurationReferenceId))
            {
                reason = "ConfigurationReferenceId must be a safe opaque reference (letters, digits, '.', '_', ':', '-').";
            }
        }

        rejection = reason is null
            ? null
            : DomainResult.Rejection([new UnsafeProviderConfigurationInputRejection(catalogId, providerId, modelId, reason)]);
        return rejection is not null;
    }

    private static bool TryGetMetadataRejection(
        string catalogId,
        string providerId,
        string modelId,
        string displayLabel,
        int contextWindowTokenLimit,
        int maxOutputTokenLimit,
        ProviderModelTimeoutPolicy timeoutPolicy,
        [NotNullWhen(true)] out DomainResult? rejection)
    {
        string? reason = ValidateMetadata(displayLabel, contextWindowTokenLimit, maxOutputTokenLimit, timeoutPolicy);
        rejection = reason is null
            ? null
            : DomainResult.Rejection([new InvalidProviderModelMetadataRejection(catalogId, providerId, modelId, reason)]);
        return rejection is not null;
    }

    private static bool TryGetSafeCapabilityRejection(
        string catalogId,
        string providerId,
        string modelId,
        ProviderModelCapabilityFlags flags,
        [NotNullWhen(true)] out DomainResult? rejection)
    {
        const ProviderModelCapabilityFlags allowed = ProviderModelCapabilityFlags.Streaming
            | ProviderModelCapabilityFlags.ToolCalling
            | ProviderModelCapabilityFlags.Vision
            | ProviderModelCapabilityFlags.StructuredOutput;
        rejection = (flags & ~allowed) == 0
            ? null
            : DomainResult.Rejection([new InvalidProviderModelMetadataRejection(
                catalogId, providerId, modelId, "SafeCapabilityFlags contains undefined bits.")]);
        return rejection is not null;
    }

    private static bool TryGetPricingRejection(
        string catalogId,
        string providerId,
        string modelId,
        ProviderModelPricing? pricing,
        ProviderModelPricing? current,
        [NotNullWhen(true)] out DomainResult? rejection,
        bool allowHistoricalVersion = false)
    {
        string? reason = ValidatePricing(pricing, current, allowHistoricalVersion);
        rejection = reason is null
            ? null
            : DomainResult.Rejection([new InvalidProviderModelPricingRejection(catalogId, providerId, modelId, reason)]);
        return rejection is not null;
    }

    private static bool TryGetDataHandlingRejection(
        string catalogId,
        string providerId,
        string modelId,
        ProviderDataHandlingRecord? proposed,
        ProviderDataHandlingRecord? current,
        [NotNullWhen(true)] out DomainResult? rejection,
        bool allowHistoricalVersion = false)
    {
        string? reason = ProviderDataHandlingPolicy.Validate(proposed, current, allowHistoricalVersion);
        rejection = reason is null
            ? null
            : DomainResult.Rejection([new InvalidProviderDataHandlingRejection(catalogId, providerId, modelId, reason)]);
        return rejection is not null;
    }

    private static bool TryGetCapabilityVersionRejection(
        string catalogId,
        string providerId,
        string modelId,
        int? expectedCapabilityVersion,
        int currentCapabilityVersion,
        [NotNullWhen(true)] out DomainResult? rejection)
    {
        if (expectedCapabilityVersion is null)
        {
            rejection = null;
            return false;
        }

        if (expectedCapabilityVersion.Value < currentCapabilityVersion)
        {
            rejection = DomainResult.Rejection([
                new ProviderModelCapabilityVersionRegressedRejection(
                    catalogId,
                    providerId,
                    modelId,
                    expectedCapabilityVersion.Value,
                    currentCapabilityVersion),
            ]);
            return true;
        }

        if (expectedCapabilityVersion.Value > currentCapabilityVersion)
        {
            rejection = DomainResult.Rejection([
                new ProviderModelEntryStaleRevisionRejection(
                    catalogId,
                    providerId,
                    modelId,
                    expectedCapabilityVersion.Value,
                    currentCapabilityVersion),
            ]);
            return true;
        }

        rejection = null;
        return false;
    }

    private static string? ValidateMetadata(
        string displayLabel,
        int contextWindowTokenLimit,
        int maxOutputTokenLimit,
        ProviderModelTimeoutPolicy timeoutPolicy)
    {
        if (string.IsNullOrWhiteSpace(displayLabel) || displayLabel.Length > MaxDisplayLabelLength)
        {
            return $"DisplayLabel is required and must not exceed {MaxDisplayLabelLength} characters.";
        }

        if (contextWindowTokenLimit <= 0)
        {
            return "ContextWindowTokenLimit must be positive.";
        }

        if (maxOutputTokenLimit <= 0)
        {
            return "MaxOutputTokenLimit must be positive.";
        }

        if (maxOutputTokenLimit > contextWindowTokenLimit)
        {
            return "MaxOutputTokenLimit must not exceed ContextWindowTokenLimit.";
        }

        if (timeoutPolicy is null)
        {
            return "TimeoutPolicy is required.";
        }

        if (timeoutPolicy.RequestTimeoutMilliseconds <= 0 || timeoutPolicy.RequestTimeoutMilliseconds > MaxRequestTimeoutMilliseconds)
        {
            return $"TimeoutPolicy.RequestTimeoutMilliseconds must be between 1 and {MaxRequestTimeoutMilliseconds}.";
        }

        return timeoutPolicy.MaxRetries is < 0 or > MaxRetryCount
            ? $"TimeoutPolicy.MaxRetries must be between 0 and {MaxRetryCount}."
            : null;
    }

    private static string? ValidatePricing(ProviderModelPricing? pricing, ProviderModelPricing? current, bool allowHistoricalVersion = false)
    {
        if (pricing is null || string.IsNullOrWhiteSpace(pricing.Currency))
        {
            return "Pricing units and currency are required.";
        }

        if (!Iso4217CurrencyCodes.IsValid(pricing.Currency))
        {
            return "Pricing.Currency must be a three-letter ISO 4217 code.";
        }

        if (pricing.InputTokenUnitPrice < 0 || pricing.OutputTokenUnitPrice < 0)
        {
            return "Pricing unit prices must be non-negative.";
        }

        if (pricing.PricingVersion < 0)
        {
            return "Pricing.PricingVersion must not be negative.";
        }

        bool changed = current is null
            || !string.Equals(pricing.Currency, current.Currency, StringComparison.OrdinalIgnoreCase)
            || pricing.InputTokenUnitPrice != current.InputTokenUnitPrice
            || pricing.OutputTokenUnitPrice != current.OutputTokenUnitPrice;
        if (changed && current?.PricingVersion == int.MaxValue)
        {
            return "Pricing version is exhausted.";
        }

        int requiredVersion = current is null ? 1 : changed ? current.PricingVersion + 1 : current.PricingVersion;
        if (pricing.PricingVersion > 0 && pricing.PricingVersion != requiredVersion
            && !(allowHistoricalVersion && current is null))
        {
            return "Pricing.PricingVersion must advance only when price or currency changes.";
        }

        return null;
    }

    private static ProviderModelPricing AssignPricing(ProviderModelPricing pricing, ProviderModelPricing? current)
    {
        string currency = pricing.Currency.ToUpperInvariant();
        bool unitsChanged = current is null
            || !string.Equals(current.Currency, currency, StringComparison.Ordinal)
            || current.InputTokenUnitPrice != pricing.InputTokenUnitPrice
            || current.OutputTokenUnitPrice != pricing.OutputTokenUnitPrice;
        if (unitsChanged && current?.PricingVersion == int.MaxValue)
        {
            throw new InvalidOperationException("Pricing version is exhausted.");
        }

        int version = current is null
            ? pricing.PricingVersion > 0 ? pricing.PricingVersion : 1
            : unitsChanged ? current.PricingVersion + 1 : current.PricingVersion;

        return new ProviderModelPricing(currency, pricing.InputTokenUnitPrice, pricing.OutputTokenUnitPrice, version);
    }

    private static bool CreateMatchesExisting(
        ProviderModelEntryState existing,
        CreateProviderModelEntry command,
        ProviderConfigurationState configurationState,
        ProviderModelPricing pricing)
        => existing.IsEnabled == command.Enabled
            && existing.CapabilityVersion == command.InitialCapabilityVersion
            && SafeMetadataMatches(
                existing,
                command.DisplayLabel,
                command.SupportsTextGeneration,
                command.ContextWindowTokenLimit,
                command.MaxOutputTokenLimit,
                command.TimeoutPolicy,
                command.SafeCapabilityFlags,
                configurationState,
                command.ConfigurationReferenceId,
                pricing);

    private static bool UpdateMatchesExisting(
        ProviderModelEntryState existing,
        UpdateProviderModelEntry command,
        ProviderConfigurationState configurationState,
        ProviderModelPricing pricing)
        => SafeMetadataMatches(
            existing,
            command.DisplayLabel,
            command.SupportsTextGeneration,
            command.ContextWindowTokenLimit,
            command.MaxOutputTokenLimit,
            command.TimeoutPolicy,
            command.SafeCapabilityFlags,
            configurationState,
            command.ConfigurationReferenceId,
            pricing);

    private static bool SafeMetadataMatches(
        ProviderModelEntryState existing,
        string displayLabel,
        bool supportsTextGeneration,
        int contextWindowTokenLimit,
        int maxOutputTokenLimit,
        ProviderModelTimeoutPolicy timeoutPolicy,
        ProviderModelCapabilityFlags safeCapabilityFlags,
        ProviderConfigurationState configurationState,
        string? configurationReferenceId,
        ProviderModelPricing pricing)
        => existing.DisplayLabel == displayLabel
            && existing.SupportsTextGeneration == supportsTextGeneration
            && existing.ContextWindowTokenLimit == contextWindowTokenLimit
            && existing.MaxOutputTokenLimit == maxOutputTokenLimit
            && existing.TimeoutPolicy == timeoutPolicy
            && existing.SafeCapabilityFlags == safeCapabilityFlags
            && existing.ConfigurationState == configurationState
            && existing.ConfigurationReferenceId == configurationReferenceId
            && PricingUnitsMatch(existing.Pricing, pricing);

    private static bool PricingUnitsMatch(ProviderModelPricing? existing, ProviderModelPricing proposed)
        => existing is not null
            && string.Equals(existing.Currency, proposed.Currency, StringComparison.Ordinal)
            && existing.InputTokenUnitPrice == proposed.InputTokenUnitPrice
            && existing.OutputTokenUnitPrice == proposed.OutputTokenUnitPrice;

    private static bool SameTerms(ProviderDataHandlingRecord? existing, ProviderDataHandlingRecord? proposed)
        => existing is null && proposed is null
            || existing is not null && proposed is not null
                && existing.DataHandlingVersion == proposed.DataHandlingVersion
                && ProviderDataHandlingPolicy.SameFields(existing, proposed);
}
