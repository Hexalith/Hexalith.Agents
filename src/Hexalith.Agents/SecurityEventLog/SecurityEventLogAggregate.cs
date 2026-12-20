using System.Globalization;
using Hexalith.Agents.Contracts.SecurityEventLog;
using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.Agents.SecurityEventLog;

/// <summary>Pure daily security recording, invoked only by the Platform private exact-target worker.</summary>
[EventStoreDomain(SecurityEventLogIdentity.Domain)]
public sealed class SecurityEventLogAggregate : EventStoreAggregate<SecurityEventLogState>
{
    /// <summary>Appends an original once; exact lost-ack recovery is a no-op and changed facts conflict.</summary>
    public static DomainResult Handle(RecordSecurityEvent command, SecurityEventLogState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        if (!IsObservationId(command.SecurityObservationId) || string.IsNullOrWhiteSpace(command.RoutingTenantId)
            || !HasValidFacts(command)
            || command.UtcDay != command.ObservedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            || envelope.Domain != SecurityEventLogIdentity.Domain || envelope.TenantId != command.RoutingTenantId
            || envelope.AggregateId != SecurityEventLogIdentity.Create(command.RoutingTenantId, command.UtcDay))
        {
            return DomainResult.Rejection([new SecurityEventRejected("InvalidObservation")]);
        }

        if (state is not null && (state.Observations is null
            || state.Observations.Any(entry => entry.Value is not { } observation
                || !string.Equals(entry.Key, observation.SecurityObservationId, StringComparison.Ordinal)
                || !IsObservationId(observation.SecurityObservationId)
                || observation.RoutingTenantId != command.RoutingTenantId
                || observation.UtcDay != command.UtcDay
                || !HasValidFacts(observation)
                || observation.ObservedAt.Date != command.ObservedAt.Date)))
        {
            return DomainResult.Rejection([new SecurityEventRejected("InvalidObservation")]);
        }

        if (state?.Observations.TryGetValue(command.SecurityObservationId, out RecordSecurityEvent? original) == true)
        {
            return original == command ? DomainResult.NoOp() : DomainResult.Rejection([new SecurityEventRejected("ObservationConflict")]);
        }

        return DomainResult.Success([new SecurityEventRecorded(command)]);
    }

    /// <summary>Checks UTC time, the denial reason, digest format and key version for commands and replay.</summary>
    internal static bool HasValidFacts(RecordSecurityEvent observation)
    {
        if (observation.ObservedAt == default || observation.ObservedAt.Offset != TimeSpan.Zero
            || string.IsNullOrWhiteSpace(observation.DigestKeyVersion)
            || observation.ReasonCode is not ("invalid-tag" or "scope-mismatch" or "unknown-principal" or "stale-authority" or "replay-conflict" or "unavailable-owner")
            || observation.UntrustedFieldsHmac is not { Length: 64 })
        {
            return false;
        }

        foreach (char character in observation.UntrustedFieldsHmac)
        {
            if (!char.IsAsciiHexDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Accepts only a derived lowercase SHA-256 identity, optionally with the spool's purpose prefix, so no raw or claimed text is stored.</summary>
    internal static bool IsObservationId(string? value)
    {
        const string prefix = "security-observation-";
        if (value is null)
        {
            return false;
        }

        ReadOnlySpan<char> digest = value.StartsWith(prefix, StringComparison.Ordinal) ? value.AsSpan(prefix.Length) : value.AsSpan();
        if (digest.Length != 64)
        {
            return false;
        }

        foreach (char character in digest)
        {
            if (!char.IsAsciiHexDigitLower(character))
            {
                return false;
            }
        }

        return true;
    }
}
