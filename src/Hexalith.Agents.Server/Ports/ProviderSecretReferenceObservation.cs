using System;

namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Server-internal observation of whether an opaque provider configuration reference currently resolves
/// (<c>EXT-SECRETS-BASE-1</c>; AD-9, AD-14). Carries only the safe classification and observation timestamp — never
/// a secret value or vault address.
/// </summary>
/// <param name="Outcome">The safe resolvability outcome.</param>
/// <param name="ObservedAt">The UTC instant when the observation completed.</param>
public sealed record ProviderSecretReferenceObservation(
    ProviderSecretObservationOutcome Outcome,
    DateTimeOffset ObservedAt)
{
    /// <summary>
    /// Gets a value indicating whether the observation carries a non-default timestamp.
    /// </summary>
    public bool HasValidTimestamp => ObservedAt != default && ObservedAt.UtcDateTime != DateTime.MinValue;

    /// <summary>
    /// Gets a value indicating whether the observation proves a resolvable secret with a valid observation timestamp.
    /// </summary>
    public bool IsResolvable => Outcome == ProviderSecretObservationOutcome.Resolvable && HasValidTimestamp;

    /// <summary>Creates a <see cref="ProviderSecretObservationOutcome.Resolvable"/> observation.</summary>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <returns>The observation record.</returns>
    public static ProviderSecretReferenceObservation Resolvable(DateTimeOffset observedAt)
        => new(ProviderSecretObservationOutcome.Resolvable, observedAt);

    /// <summary>Creates a <see cref="ProviderSecretObservationOutcome.Missing"/> observation.</summary>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <returns>The observation record.</returns>
    public static ProviderSecretReferenceObservation Missing(DateTimeOffset observedAt)
        => new(ProviderSecretObservationOutcome.Missing, observedAt);

    /// <summary>Creates a <see cref="ProviderSecretObservationOutcome.Denied"/> observation.</summary>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <returns>The observation record.</returns>
    public static ProviderSecretReferenceObservation Denied(DateTimeOffset observedAt)
        => new(ProviderSecretObservationOutcome.Denied, observedAt);

    /// <summary>Creates an <see cref="ProviderSecretObservationOutcome.Unresolved"/> observation.</summary>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <returns>The observation record.</returns>
    public static ProviderSecretReferenceObservation Unresolved(DateTimeOffset observedAt)
        => new(ProviderSecretObservationOutcome.Unresolved, observedAt);

    /// <summary>Creates an <see cref="ProviderSecretObservationOutcome.Unavailable"/> observation.</summary>
    /// <param name="observedAt">The observation timestamp.</param>
    /// <returns>The observation record.</returns>
    public static ProviderSecretReferenceObservation Unavailable(DateTimeOffset observedAt)
        => new(ProviderSecretObservationOutcome.Unavailable, observedAt);
}
