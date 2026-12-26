using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.Contracts.ProviderCatalog.Events.Rejections;
using Hexalith.Agents.ProviderCatalog;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;

namespace Hexalith.Agents.Tests;

/// <summary>
/// Shared fixtures for the ProviderCatalog aggregate, state-replay, and inspection tests: a valid command
/// envelope builder (with the trusted provider-admin extension), a valid create command, and helpers to
/// pre-build catalog state from applied creation events.
/// </summary>
internal static class ProviderCatalogTestData
{
    internal static string CatalogId => ProviderCatalogIdentity.EntryId("openai", "gpt-4o");
    internal const string ProviderAdminExtensionKey = "actor:agentsProviderAdmin";
    internal static readonly DateTimeOffset DefaultObservedAt = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    internal static CommandEnvelope Envelope<T>(
        T command,
        bool isProviderAdmin = true,
        string? catalogId = null,
        string actorUserId = "admin-user",
        string? configurationObservation = AgentSetupTrustedExtensions.ResolvableConfigurationObservation,
        DateTimeOffset? observedAt = null,
        bool includeObservedAt = true)
        where T : notnull
    {
        Dictionary<string, string>? extensions = null;
        if (isProviderAdmin)
        {
            extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ProviderAdminExtensionKey] = "true",
            };

            if (command is CreateProviderModelEntry or UpdateProviderModelEntry)
            {
                if (configurationObservation is not null)
                {
                    extensions[ProviderCatalogAggregate.ConfigurationObservationExtensionKey] = configurationObservation;
                }

                if (includeObservedAt && configurationObservation is not null)
                {
                    extensions[ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey] =
                        AgentSetupTrustedExtensions.FormatCanonicalObservedAt(observedAt ?? DefaultObservedAt);
                }
            }
        }

        return new(
            "msg-" + typeof(T).Name,
            ProviderCatalogIdentity.PlatformTenantId,
            "provider-catalog",
            catalogId ?? Identity(command),
            typeof(T).Name,
            JsonSerializer.SerializeToUtf8Bytes(command),
            "corr-1",
            null,
            actorUserId,
            extensions);
    }

    internal static ProviderModelPricing ValidPricing(int pricingVersion = 1)
        => new("USD", 0.002m, 0.008m, pricingVersion);

    internal static ProviderDataHandlingRecord ValidTerms(int version = 1)
        => new(30, false, ["EU"], "terms-v1", version, DateTimeOffset.Parse("2026-09-23T00:00:00Z"));

    internal static CreateProviderModelEntry ValidCreate(
        bool enabled = true,
        string providerId = "openai",
        string modelId = "gpt-4o",
        string displayLabel = "OpenAI GPT-4o",
        string? configurationReferenceId = "cfg-openai-gpt4o",
        ProviderModelPricing? pricing = null)
        => new(
            providerId,
            modelId,
            displayLabel,
            enabled,
            SupportsTextGeneration: true,
            ContextWindowTokenLimit: 128_000,
            MaxOutputTokenLimit: 16_000,
            new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.Streaming | ProviderModelCapabilityFlags.ToolCalling,
            configurationReferenceId,
            pricing ?? ValidPricing(0),
            ValidTerms());

    internal static UpdateProviderModelEntry ValidUpdate(
        CreateProviderModelEntry? create = null,
        string? displayLabel = null,
        ProviderModelPricing? pricing = null,
        int? expectedCapabilityVersion = null)
    {
        CreateProviderModelEntry source = create ?? ValidCreate();
        return new(
            source.ProviderId,
            source.ModelId,
            displayLabel ?? source.DisplayLabel,
            source.SupportsTextGeneration,
            source.ContextWindowTokenLimit,
            source.MaxOutputTokenLimit,
            source.TimeoutPolicy,
            source.SafeCapabilityFlags,
            source.ConfigurationReferenceId,
            pricing ?? AssignPricing(source.Pricing),
            expectedCapabilityVersion ?? source.InitialCapabilityVersion,
            source.DataHandling);
    }

    internal static ProviderModelEntryCreated CreatedEvent(CreateProviderModelEntry create, string? catalogId = null)
        => new(
            catalogId ?? ProviderCatalogIdentity.EntryId(create.ProviderId, create.ModelId),
            create.ProviderId,
            create.ModelId,
            create.DisplayLabel,
            create.Enabled,
            create.SupportsTextGeneration,
            create.ContextWindowTokenLimit,
            create.MaxOutputTokenLimit,
            create.TimeoutPolicy,
            create.SafeCapabilityFlags,
            string.IsNullOrWhiteSpace(create.ConfigurationReferenceId)
                ? ProviderConfigurationState.NotConfigured
                : ProviderConfigurationState.Configured,
            create.ConfigurationReferenceId,
            AssignPricing(create.Pricing),
            CapabilityVersion: 1,
            create.DataHandling);

    private static ProviderModelPricing AssignPricing(ProviderModelPricing pricing)
        => pricing.PricingVersion > 0
            ? pricing with { Currency = pricing.Currency.ToUpperInvariant() }
            : pricing with { Currency = pricing.Currency.ToUpperInvariant(), PricingVersion = 1 };

    internal static ProviderCatalogState StateWith(params CreateProviderModelEntry[] creates)
    {
        var state = new ProviderCatalogState();
        foreach (CreateProviderModelEntry create in creates)
        {
            state.Apply(CreatedEvent(create));
        }

        return state;
    }

    /// <summary>
    /// Applies every event of a <see cref="DomainResult"/> to the supplied state through the aggregate's typed
    /// <c>Apply</c> methods — the same production replay handlers the EventStore state-store invokes. Lets the
    /// end-to-end lifecycle tests thread evolving state across successive commands exactly as a real stream replay
    /// would. Success events advance state; rejection events are replay-safe no-ops (they must not mutate state).
    /// </summary>
    /// <param name="state">The catalog state to advance in place.</param>
    /// <param name="result">The domain result whose events are applied in order.</param>
    internal static void ApplyAll(ProviderCatalogState state, DomainResult result)
    {
        foreach (IEventPayload payload in result.Events)
        {
            switch (payload)
            {
                case ProviderModelEntryCreated e: state.Apply(e); break;
                case ProviderModelEntryMetadataUpdated e: state.Apply(e); break;
                case ProviderModelEntryEnabled e: state.Apply(e); break;
                case ProviderModelEntryDisabled e: state.Apply(e); break;
                case ProviderCatalogAdministrationDeniedRejection e: state.Apply(e); break;
                case ProviderModelEntryAlreadyExistsRejection e: state.Apply(e); break;
                case ProviderModelEntryNotFoundRejection e: state.Apply(e); break;
                case ProviderModelEntryLifecycleStateAlreadySetRejection e: state.Apply(e); break;
                case InvalidProviderModelMetadataRejection e: state.Apply(e); break;
                case UnsafeProviderConfigurationInputRejection e: state.Apply(e); break;
                case InvalidProviderModelPricingRejection e: state.Apply(e); break;
                case InvalidProviderDataHandlingRejection e: state.Apply(e); break;
                case ProviderModelCapabilityVersionRegressedRejection e: state.Apply(e); break;
                case ProviderModelEntryStaleRevisionRejection e: state.Apply(e); break;
                case ProviderModelLifecycleRevisionRejected e: state.Apply(e); break;
                default: throw new InvalidOperationException($"Unhandled event type '{payload.GetType().Name}' in test apply dispatch.");
            }
        }
    }

    /// <summary>
    /// Drives one command end-to-end through the real aggregate pipeline — JSON-serialized command envelope →
    /// reflection dispatch in <see cref="ProviderCatalogAggregate.ProcessAsync"/> → typed handler → events — then
    /// applies the resulting events to <paramref name="state"/> so the next command sees the evolved state.
    /// </summary>
    /// <typeparam name="TCommand">The command type (drives the dispatch lookup and payload round-trip).</typeparam>
    /// <param name="aggregate">The aggregate under test.</param>
    /// <param name="state">The threaded catalog state, advanced in place.</param>
    /// <param name="command">The command to process.</param>
    /// <param name="isProviderAdmin">Whether the trusted provider-admin extension is present (AC3).</param>
    /// <returns>The domain result of processing the command.</returns>
    internal static async Task<DomainResult> ProcessAndApplyAsync<TCommand>(
        ProviderCatalogAggregate aggregate,
        ProviderCatalogState state,
        TCommand command,
        bool isProviderAdmin = true)
        where TCommand : notnull
    {
        DomainResult result = await aggregate.ProcessAsync(Envelope(command, isProviderAdmin), state);
        ApplyAll(state, result);
        return result;
    }

    private static string Identity<T>(T command)
        => command switch
        {
            CreateProviderModelEntry value when !string.IsNullOrWhiteSpace(value.ProviderId) && !string.IsNullOrWhiteSpace(value.ModelId)
                => ProviderCatalogIdentity.EntryId(value.ProviderId, value.ModelId),
            UpdateProviderModelEntry value when !string.IsNullOrWhiteSpace(value.ProviderId) && !string.IsNullOrWhiteSpace(value.ModelId)
                => ProviderCatalogIdentity.EntryId(value.ProviderId, value.ModelId),
            EnableProviderModelEntry value when !string.IsNullOrWhiteSpace(value.ProviderId) && !string.IsNullOrWhiteSpace(value.ModelId)
                => ProviderCatalogIdentity.EntryId(value.ProviderId, value.ModelId),
            DisableProviderModelEntry value when !string.IsNullOrWhiteSpace(value.ProviderId) && !string.IsNullOrWhiteSpace(value.ModelId)
                => ProviderCatalogIdentity.EntryId(value.ProviderId, value.ModelId),
            _ => CatalogId,
        };
}
