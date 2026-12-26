using System;
using System.Text.Json;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.Security;

using Shouldly;

namespace Hexalith.Agents.Contracts.Tests;

/// <summary>
/// Story 5.25 (R9, R12): verifies the provider configuration-observation trusted extension keys are reserved,
/// non-disclosing, enforce canonical observation/timestamp grammar, and preserve pinned enum ordinals and
/// <c>Unknown = 0</c> fallbacks.
/// </summary>
public sealed class ProviderCatalogSecretObservationContractsTests
{
    [Theory]
    [InlineData(AgentSetupTrustedExtensions.ProviderConfigurationObservation)]
    [InlineData(AgentSetupTrustedExtensions.ProviderConfigurationObservedAt)]
    [InlineData("PROVIDER:CONFIGURATIONOBSERVATION")]
    [InlineData("Provider:ConfigurationObservedAt")]
    public void Provider_configuration_observation_extension_keys_are_reserved(string key)
        => AgentTrustedExtensionKeys.IsReserved(key).ShouldBeTrue();

    [Theory]
    [InlineData("Missing", true)]
    [InlineData("Denied", true)]
    [InlineData("Unresolved", true)]
    [InlineData("Unavailable", true)]
    [InlineData("Resolvable", true)]
    [InlineData("Unknown", false)]
    [InlineData("resolvable", false)]
    [InlineData(" Resolvable ", false)]
    [InlineData("5", false)]
    [InlineData("Configured", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Canonical_configuration_observation_validation_rejects_broadened_or_unknown_values(
        string? value,
        bool expected)
        => AgentSetupTrustedExtensions.IsCanonicalConfigurationObservation(value).ShouldBe(expected);

    [Theory]
    [InlineData("2026-12-26T12:00:00.0000000+00:00", true)]
    [InlineData("2026-12-26T12:00:00.0000000Z", true)]
    [InlineData("2026-12-26T14:00:00.0000000+02:00", true)]
    [InlineData("0001-01-01T00:00:00.0000000+00:00", false)]
    [InlineData("0001-01-01T00:00:00.0000000Z", false)]
    [InlineData("0001-01-01T01:00:00.0000000+01:00", false)]
    [InlineData("2026-12-26", false)]
    [InlineData("2026-12-26T12:00:00Z", false)]
    [InlineData("2026-12-26T12:00:00.0000000", false)]
    [InlineData("2026-12-26 12:00:00Z", false)]
    [InlineData(" 2026-12-26T12:00:00.0000000Z ", false)]
    [InlineData("yesterday", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Canonical_observed_at_validation_rejects_default_truncated_and_ambiguous_timestamps(
        string? value,
        bool expected)
        => AgentSetupTrustedExtensions.TryParseCanonicalObservedAt(value, out _).ShouldBe(expected);

    [Fact]
    public void Format_canonical_observed_at_round_trips_and_rejects_default()
    {
        DateTimeOffset instant = new(2026, 12, 26, 14, 30, 0, TimeSpan.FromHours(2));
        string formatted = AgentSetupTrustedExtensions.FormatCanonicalObservedAt(instant);

        AgentSetupTrustedExtensions.TryParseCanonicalObservedAt(formatted, out DateTimeOffset parsed).ShouldBeTrue();
        parsed.ShouldBe(instant.ToUniversalTime());
        parsed.Offset.ShouldBe(TimeSpan.Zero);

        Should.Throw<ArgumentOutOfRangeException>(() => AgentSetupTrustedExtensions.FormatCanonicalObservedAt(default));
    }

    [Fact]
    public void Pinned_provider_catalog_enum_ordinals_and_unknown_fallbacks_remain_stable()
    {
        ((int)ProviderConfigurationState.Unknown).ShouldBe(0);
        ((int)ProviderConfigurationState.NotConfigured).ShouldBe(1);
        ((int)ProviderConfigurationState.Configured).ShouldBe(2);

        ((int)ProviderSelectionValidationStatus.Unknown).ShouldBe(0);
        ((int)ProviderSelectionValidationStatus.Valid).ShouldBe(1);
        ((int)ProviderSelectionValidationStatus.Disabled).ShouldBe(2);
        ((int)ProviderSelectionValidationStatus.Missing).ShouldBe(3);
        ((int)ProviderSelectionValidationStatus.NotConfigured).ShouldBe(4);
        ((int)ProviderSelectionValidationStatus.NotTextGenerationCapable).ShouldBe(5);
        ((int)ProviderSelectionValidationStatus.MissingCapabilityMetadata).ShouldBe(6);
        ((int)ProviderSelectionValidationStatus.Unpriced).ShouldBe(7);
        ((int)ProviderSelectionValidationStatus.Regressed).ShouldBe(8);
        ((int)ProviderSelectionValidationStatus.Unauthorized).ShouldBe(9);
        ((int)ProviderSelectionValidationStatus.Unavailable).ShouldBe(10);

        JsonSerializer.Deserialize<ProviderConfigurationState>("\"FutureState\"")
            .ShouldBe(ProviderConfigurationState.Unknown);
        JsonSerializer.Deserialize<ProviderSelectionValidationStatus>("\"FutureVerdict\"")
            .ShouldBe(ProviderSelectionValidationStatus.Unknown);
    }
}
