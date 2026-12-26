using System;
using System.Globalization;

namespace Hexalith.Agents.Contracts.Agent;

/// <summary>
/// Defines the reserved EventStore extension identifiers populated by the trusted Agents application path.
/// </summary>
/// <remarks>
/// These identifiers describe an internal service-to-service contract. Public callers are never authorized to
/// assert their values.
/// </remarks>
public static class AgentSetupTrustedExtensions
{
    /// <summary>Gets the Agents-administrator authorization extension key.</summary>
    public const string AgentAdministrator = "actor:agentsAdmin";

    /// <summary>Gets the activation provider-selection validation extension key.</summary>
    public const string ProviderSelectionValidation = "provider:selectionValidation";

    /// <summary>Gets the activation approver-policy validation extension key.</summary>
    public const string ApproverPolicyValidation = "approver:policyValidation";

    /// <summary>Gets the activation expected-configuration-version extension key.</summary>
    public const string ActivationExpectedConfigurationVersion = "agent:activationExpectedConfigurationVersion";

    /// <summary>Gets the Party-link validation extension key.</summary>
    public const string PartyLinkValidation = "party:linkValidation";

    /// <summary>Gets the audit-governance resolution extension key.</summary>
    public const string AuditGovernanceResolved = "audit:governanceResolved";

    /// <summary>Gets the server-populated provider configuration-reference observation outcome key.</summary>
    public const string ProviderConfigurationObservation = "provider:configurationObservation";

    /// <summary>Gets the server-populated provider configuration-reference observation timestamp key.</summary>
    public const string ProviderConfigurationObservedAt = "provider:configurationObservedAt";

    /// <summary>Gets the canonical resolvable configuration-reference observation outcome token.</summary>
    public const string ResolvableConfigurationObservation = "Resolvable";

    /// <summary>
    /// Returns whether <paramref name="value"/> is an exact canonical provider configuration-reference observation outcome.
    /// </summary>
    /// <param name="value">The extension value to validate.</param>
    /// <returns><see langword="true"/> only for an exact case-sensitive canonical observation outcome.</returns>
    public static bool IsCanonicalConfigurationObservation(string? value)
        => value is "Missing" or "Denied" or "Unresolved" or "Unavailable" or ResolvableConfigurationObservation;

    /// <summary>
    /// Formats a non-default observation timestamp in canonical UTC round-trip ISO-8601 format.
    /// </summary>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <returns>The canonical UTC round-trip representation.</returns>
    public static string FormatCanonicalObservedAt(DateTimeOffset observedAt)
    {
        if (observedAt == default || observedAt.UtcDateTime == DateTime.MinValue)
        {
            throw new ArgumentOutOfRangeException(nameof(observedAt), "ObservedAt must be a non-default timestamp.");
        }

        return observedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Parses a canonical round-trip ISO-8601 observation timestamp with explicit offset and non-default instant.
    /// </summary>
    /// <param name="value">The raw extension value.</param>
    /// <param name="observedAt">When this method returns <see langword="true"/>, the parsed observation timestamp.</param>
    /// <returns><see langword="true"/> only when <paramref name="value"/> is a canonical non-default round-trip timestamp.</returns>
    public static bool TryParseCanonicalObservedAt(string? value, out DateTimeOffset observedAt)
    {
        observedAt = default;
        if (string.IsNullOrWhiteSpace(value)
            || !string.Equals(value, value.Trim(), StringComparison.Ordinal)
            || !DateTimeOffset.TryParseExact(
                value,
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTimeOffset parsed)
            || parsed == default
            || parsed.UtcDateTime == DateTime.MinValue)
        {
            return false;
        }

        bool canonical = string.Equals(parsed.ToString("O", CultureInfo.InvariantCulture), value, StringComparison.Ordinal)
            || (parsed.Offset == TimeSpan.Zero
                && value.EndsWith('Z')
                && string.Equals(parsed.UtcDateTime.ToString("O", CultureInfo.InvariantCulture), value, StringComparison.Ordinal));
        if (!canonical)
        {
            return false;
        }

        observedAt = parsed;
        return true;
    }
}
