using System;
using System.Collections.Generic;
using System.Text.Json;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.Contracts.ProviderCatalog.Events.Rejections;
using Hexalith.Agents.ProviderCatalog;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;

using Shouldly;

using static Hexalith.Agents.Tests.ProviderCatalogTestData;

namespace Hexalith.Agents.Tests;

/// <summary>
/// Story 5.25 (R4, R13, R18): proves <see cref="ProviderCatalogAggregate"/> records <see cref="ProviderConfigurationState.Configured"/>
/// only when a non-blank opaque handle is accompanied by a server-populated canonical <c>Resolvable</c> observation and valid
/// canonical <c>ObservedAt</c> timestamp, fails closed to <see cref="ProviderConfigurationState.NotConfigured"/> on every absent,
/// negative, unrecognized, or malformed observation, replays deterministically, and preserves legacy tenant write freeze and
/// pricing validation.
/// </summary>
public sealed class ProviderCatalogSecretObservationTests
{
    [Theory]
    [InlineData("2026-12-26T12:00:00.0000000+00:00")]
    [InlineData("2026-12-26T12:00:00.0000000Z")]
    [InlineData("2026-12-26T14:00:00.0000000+02:00")]
    public void Resolvable_create_and_update_record_configured_with_opaque_handle_only_and_replay_identically(string observedAtText)
    {
        CreateProviderModelEntry create = ValidCreate(configurationReferenceId: "cfg-openai-live");
        CommandEnvelope createEnvelope = EnvelopeWithRawObservation(create, "Resolvable", observedAtText);

        DomainResult createResult = ProviderCatalogAggregate.Handle(create, state: null, createEnvelope);

        createResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryCreated created = createResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>();
        created.ConfigurationState.ShouldBe(ProviderConfigurationState.Configured);
        created.ConfigurationReferenceId.ShouldBe("cfg-openai-live");

        ProviderCatalogState state = new();
        state.Apply(created);
        ProviderModelEntryState createdEntry = state.Entries.ShouldHaveSingleItem().Value;
        createdEntry.ConfigurationState.ShouldBe(ProviderConfigurationState.Configured);
        ProviderCatalogInspection.IsSelectableForNewActiveUse(createdEntry).ShouldBeTrue();

        UpdateProviderModelEntry update = ValidUpdate(create, displayLabel: "OpenAI GPT-4o Updated");
        CommandEnvelope updateEnvelope = EnvelopeWithRawObservation(update, "Resolvable", observedAtText);

        DomainResult updateResult = ProviderCatalogAggregate.Handle(update, state, updateEnvelope);

        updateResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryMetadataUpdated updated = updateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryMetadataUpdated>();
        updated.ConfigurationState.ShouldBe(ProviderConfigurationState.Configured);
        updated.ConfigurationReferenceId.ShouldBe("cfg-openai-live");
        state.Apply(updated);

        ProviderCatalogState replayed = new();
        replayed.Apply(created);
        replayed.Apply(updated);
        JsonSerializer.Serialize(replayed).ShouldBe(JsonSerializer.Serialize(state));
        JsonSerializer.Serialize(replayed).ShouldNotContain(observedAtText);
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData("Denied")]
    [InlineData("Unresolved")]
    [InlineData("Unavailable")]
    [InlineData("Unknown")]
    [InlineData("resolvable")]
    [InlineData("RESOLVABLE")]
    [InlineData(" Resolvable ")]
    [InlineData("5")]
    [InlineData("Configured")]
    [InlineData("Valid")]
    [InlineData("")]
    [InlineData(null)]
    public void Negative_absent_or_malformed_observation_records_not_configured_on_create_and_update(string? observation)
    {
        CreateProviderModelEntry create = ValidCreate(configurationReferenceId: "cfg-openai-live");
        CommandEnvelope createEnvelope = EnvelopeWithRawObservation(
            create,
            observation,
            "2026-12-26T12:00:00.0000000+00:00");

        DomainResult createResult = ProviderCatalogAggregate.Handle(create, state: null, createEnvelope);

        createResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryCreated created = createResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>();
        created.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
        created.ConfigurationReferenceId.ShouldBe("cfg-openai-live");

        // Also test transitioning a previously Configured entry to NotConfigured on update.
        ProviderCatalogState configuredState = StateWith(create);
        configuredState.Entries.ShouldHaveSingleItem().Value.ConfigurationState.ShouldBe(ProviderConfigurationState.Configured);

        UpdateProviderModelEntry update = ValidUpdate(create);
        CommandEnvelope updateEnvelope = EnvelopeWithRawObservation(
            update,
            observation,
            "2026-12-26T12:00:00.0000000+00:00");

        DomainResult updateResult = ProviderCatalogAggregate.Handle(update, configuredState, updateEnvelope);

        updateResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryMetadataUpdated updated = updateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryMetadataUpdated>();
        updated.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
        configuredState.Apply(updated);
        ProviderCatalogInspection.IsSelectableForNewActiveUse(configuredState.Entries.ShouldHaveSingleItem().Value).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0001-01-01T00:00:00.0000000+00:00")]
    [InlineData("0001-01-01T00:00:00.0000000Z")]
    [InlineData("0001-01-01T01:00:00.0000000+01:00")]
    [InlineData("2026-12-26")]
    [InlineData("2026-12-26T12:00:00Z")]
    [InlineData("2026-12-26T12:00:00.0000000")]
    [InlineData("2026-12-26 12:00:00Z")]
    [InlineData(" 2026-12-26T12:00:00.0000000Z ")]
    [InlineData("not-a-timestamp")]
    public void Missing_default_or_malformed_observed_at_records_not_configured_even_when_observation_is_resolvable(string? observedAtText)
    {
        CreateProviderModelEntry create = ValidCreate(configurationReferenceId: "cfg-openai-live");
        CommandEnvelope createEnvelope = EnvelopeWithRawObservation(create, "Resolvable", observedAtText);

        DomainResult createResult = ProviderCatalogAggregate.Handle(create, state: null, createEnvelope);

        createResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryCreated created = createResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>();
        created.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);

        ProviderCatalogState configuredState = StateWith(create);
        UpdateProviderModelEntry update = ValidUpdate(create);
        CommandEnvelope updateEnvelope = EnvelopeWithRawObservation(update, "Resolvable", observedAtText);

        DomainResult updateResult = ProviderCatalogAggregate.Handle(update, configuredState, updateEnvelope);

        updateResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryMetadataUpdated updated = updateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryMetadataUpdated>();
        updated.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolvable_observation_without_configuration_reference_records_not_configured(string? handle)
    {
        CreateProviderModelEntry create = ValidCreate(configurationReferenceId: handle);
        CommandEnvelope createEnvelope = EnvelopeWithRawObservation(
            create,
            "Resolvable",
            "2026-12-26T12:00:00.0000000+00:00");

        DomainResult createResult = ProviderCatalogAggregate.Handle(create, state: null, createEnvelope);

        createResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryCreated created = createResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>();
        created.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
    }

    [Fact]
    public void Unconfigured_entry_transitions_to_configured_when_later_update_observes_resolvable_and_unchanged_is_noop()
    {
        CreateProviderModelEntry create = ValidCreate(configurationReferenceId: "cfg-openai-live");
        DomainResult first = ProviderCatalogAggregate.Handle(
            create,
            state: null,
            Envelope(create, configurationObservation: "Unavailable"));
        ProviderCatalogState state = new();
        state.Apply(first.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>());
        state.Entries.ShouldHaveSingleItem().Value.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);

        // Repeat identical update while still Unavailable is a deterministic NoOp.
        UpdateProviderModelEntry unchanged = ValidUpdate(create);
        ProviderCatalogAggregate.Handle(
            unchanged,
            state,
            Envelope(unchanged, configurationObservation: "Unavailable"))
            .IsNoOp.ShouldBeTrue();

        // Update when secret later resolves transitions durable state to Configured and bumps CapabilityVersion.
        DomainResult recovered = ProviderCatalogAggregate.Handle(
            unchanged,
            state,
            Envelope(unchanged, configurationObservation: "Resolvable"));
        recovered.IsSuccess.ShouldBeTrue();
        ProviderModelEntryMetadataUpdated updated = recovered.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryMetadataUpdated>();
        updated.ConfigurationState.ShouldBe(ProviderConfigurationState.Configured);
        updated.CapabilityVersion.ShouldBe(2);
    }

    [Fact]
    public void Configured_state_without_handle_is_never_selectable_in_inspection()
    {
        var state = new ProviderCatalogState();
        state.Apply(new ProviderModelEntryCreated(
            CatalogId,
            "openai",
            "gpt-4o",
            "OpenAI GPT-4o",
            Enabled: true,
            SupportsTextGeneration: true,
            128_000,
            16_000,
            new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.Streaming,
            ProviderConfigurationState.Configured,
            ConfigurationReferenceId: null,
            ValidPricing(1),
            CapabilityVersion: 1,
            ValidTerms()));

        ProviderCatalogInspection.IsSelectableForNewActiveUse(state.Entries.ShouldHaveSingleItem().Value).ShouldBeFalse();
    }

    [Fact]
    public void Configuration_reference_with_trailing_newline_is_rejected_and_not_treated_as_safe()
    {
        const string unsafeHandle = "cfg-openai\n";
        ProviderCatalogAggregate.IsSafeConfigurationReference(unsafeHandle).ShouldBeFalse();

        CreateProviderModelEntry create = ValidCreate(configurationReferenceId: unsafeHandle);
        DomainResult createResult = ProviderCatalogAggregate.Handle(create, state: null, Envelope(create));
        createResult.IsRejection.ShouldBeTrue();
        createResult.Events.ShouldHaveSingleItem().ShouldBeOfType<UnsafeProviderConfigurationInputRejection>();

        ProviderCatalogState existing = StateWith(ValidCreate());
        UpdateProviderModelEntry update = ValidUpdate() with { ConfigurationReferenceId = unsafeHandle };
        DomainResult updateResult = ProviderCatalogAggregate.Handle(update, existing, Envelope(update));
        updateResult.IsRejection.ShouldBeTrue();
        updateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<UnsafeProviderConfigurationInputRejection>();
    }

    [Theory]
    [InlineData("ZZZ", 1.0, 2.0)]
    [InlineData("XTS", 1.0, 2.0)]
    [InlineData("USD", -0.01, 2.0)]
    [InlineData("USD", 1.0, -0.01)]
    public void Invalid_currency_or_negative_pricing_rejects_on_create_and_update_without_mutating_state(
        string currency, double inputPrice, double outputPrice)
    {
        ProviderModelPricing badPricing = new(currency, (decimal)inputPrice, (decimal)outputPrice, 0);
        CreateProviderModelEntry create = ValidCreate(pricing: badPricing);

        DomainResult createResult = ProviderCatalogAggregate.Handle(create, state: null, Envelope(create));
        createResult.IsRejection.ShouldBeTrue();
        createResult.Events.ShouldHaveSingleItem().ShouldBeOfType<InvalidProviderModelPricingRejection>();

        ProviderCatalogState existing = StateWith(ValidCreate());
        string before = JsonSerializer.Serialize(existing);
        UpdateProviderModelEntry update = ValidUpdate(pricing: badPricing);

        DomainResult updateResult = ProviderCatalogAggregate.Handle(update, existing, Envelope(update));
        updateResult.IsRejection.ShouldBeTrue();
        updateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<InvalidProviderModelPricingRejection>();
        JsonSerializer.Serialize(existing).ShouldBe(before);
    }

    private static CommandEnvelope EnvelopeWithRawObservation<T>(T command, string? observation, string? observedAt)
        where T : notnull
    {
        var extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ProviderAdminExtensionKey] = "true",
        };
        if (observation is not null)
        {
            extensions[ProviderCatalogAggregate.ConfigurationObservationExtensionKey] = observation;
        }

        if (observedAt is not null)
        {
            extensions[ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey] = observedAt;
        }

        return Envelope(command, configurationObservation: null) with { Extensions = extensions };
    }
}
