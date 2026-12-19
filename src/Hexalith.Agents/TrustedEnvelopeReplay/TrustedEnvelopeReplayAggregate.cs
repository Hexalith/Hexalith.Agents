using Hexalith.Agents.Contracts.TrustedEnvelopeReplay;
using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.Agents.TrustedEnvelopeReplay;

/// <summary>Pure issuer-wide first-seen admission. Only Platform's private registrar may invoke this domain.</summary>
[EventStoreDomain(TrustedEnvelopeReplayIdentity.Domain)]
public sealed class TrustedEnvelopeReplayAggregate : EventStoreAggregate<TrustedEnvelopeReplayState>
{
    /// <summary>Registers once, reuses original times on exact replay, and rejects any changed authenticated fields.</summary>
    public static DomainResult Handle(RegisterTrustedEnvelopeFirstSeen command, TrustedEnvelopeReplayState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.TenantId != TrustedEnvelopeReplayIdentity.Tenant || envelope.Domain != TrustedEnvelopeReplayIdentity.Domain
            || !HasValidStreamIdentity(command)
            || envelope.AggregateId != TrustedEnvelopeReplayIdentity.Create(command.Issuer, command.DeliveryNonce)
            || !HasValidAuthenticatedFields(command))
        {
            return DomainResult.Rejection([new TrustedEnvelopeReplayRejected("InvalidRegistration")]);
        }

        if (state?.Registration is { } original)
        {
            if (original.Issuer != command.Issuer || original.DeliveryNonce != command.DeliveryNonce
                || !HasValidAuthenticatedFields(original) || !HasValidRetention(original))
            {
                return DomainResult.Rejection([new TrustedEnvelopeReplayRejected("InvalidRegistration")]);
            }

            // Only the stored registration owns the times. Ignore verifier-local times on later deliveries.
            bool exact = command.TargetTenantId == original.TargetTenantId && command.LogicalCommandId == original.LogicalCommandId
                && command.SigningKeyVersion == original.SigningKeyVersion && command.CanonicalAndTagDigest == original.CanonicalAndTagDigest;
            return exact ? DomainResult.NoOp() : DomainResult.Rejection([new TrustedEnvelopeReplayRejected("ReplayConflict")]);
        }

        if (!HasValidRetention(command))
        {
            return DomainResult.Rejection([new TrustedEnvelopeReplayRejected("InvalidRegistration")]);
        }

        return DomainResult.Success([new TrustedEnvelopeFirstSeen(command)]);
    }

    /// <summary>Checks the first registration facts available during replay without a command envelope.</summary>
    internal static bool IsValidFirstRegistration(RegisterTrustedEnvelopeFirstSeen registration)
        => HasValidStreamIdentity(registration) && HasValidAuthenticatedFields(registration) && HasValidRetention(registration);

    private static bool HasValidStreamIdentity(RegisterTrustedEnvelopeFirstSeen registration)
        => !string.IsNullOrWhiteSpace(registration.Issuer) && !string.IsNullOrWhiteSpace(registration.DeliveryNonce);

    private static bool HasValidAuthenticatedFields(RegisterTrustedEnvelopeFirstSeen registration)
        => !string.IsNullOrWhiteSpace(registration.TargetTenantId) && !string.IsNullOrWhiteSpace(registration.LogicalCommandId)
            && !string.IsNullOrWhiteSpace(registration.SigningKeyVersion) && IsDigest(registration.CanonicalAndTagDigest);

    private static bool HasValidRetention(RegisterTrustedEnvelopeFirstSeen registration)
        => registration.FirstSeenAt != default && registration.FirstSeenAt.Offset == TimeSpan.Zero
            && registration.RetainUntil != default && registration.RetainUntil.Offset == TimeSpan.Zero
            && registration.RetainUntil - registration.FirstSeenAt == TimeSpan.FromSeconds(604800);

    private static bool IsDigest(string value) => value is { Length: 64 } && value.All(char.IsAsciiHexDigit);
}
