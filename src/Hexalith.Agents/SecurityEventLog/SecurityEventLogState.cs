using System.Globalization;
using Hexalith.Agents.Contracts.SecurityEventLog;

namespace Hexalith.Agents.SecurityEventLog;

/// <summary>Daily immutable id-index folded from recorded security events.</summary>
public sealed class SecurityEventLogState
{
    /// <summary>Gets acknowledged original observations by exact id.</summary>
    public Dictionary<string, RecordSecurityEvent> Observations { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Records each original once and preserves it on exact replay.</summary>
    /// <exception cref="InvalidOperationException">
    /// The index is unavailable, the history conflicts, the daily scope or payload is invalid,
    /// or an exact key lookup misses and the incoming ID is stored under another key.
    /// </exception>
    public void Apply(SecurityEventRecorded item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Observations is null)
        {
            throw new InvalidOperationException("Security observation index is unavailable.");
        }

        const string invalidPayload = "Security observation payload is invalid.";
        RecordSecurityEvent incoming = item.Observation;
        if (incoming?.SecurityObservationId is null)
        {
            throw new InvalidOperationException(invalidPayload);
        }

        if (Observations.TryGetValue(incoming.SecurityObservationId, out RecordSecurityEvent? original))
        {
            if (original != incoming)
            {
                throw new InvalidOperationException("Security observation history conflicts with its original.");
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(incoming.RoutingTenantId)
            || incoming.ObservedAt == default || incoming.ObservedAt.Offset != TimeSpan.Zero
            || incoming.UtcDay != incoming.ObservedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            || Observations.Values.Any(stored => stored is null
                || stored.RoutingTenantId != incoming.RoutingTenantId
                || stored.UtcDay != incoming.UtcDay
                || stored.ObservedAt == default || stored.ObservedAt.Offset != TimeSpan.Zero
                || stored.ObservedAt.Date != incoming.ObservedAt.Date))
        {
            throw new InvalidOperationException("Security observation daily scope is invalid.");
        }

        if (!SecurityEventLogAggregate.IsObservationId(incoming.SecurityObservationId)
            || !SecurityEventLogAggregate.HasValidFacts(incoming))
        {
            throw new InvalidOperationException(invalidPayload);
        }

        if (Observations.Values.Any(stored => string.Equals(stored.SecurityObservationId, incoming.SecurityObservationId, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("Security observation ID is stored under another key.");
        }

        Observations.Add(incoming.SecurityObservationId, incoming);
    }

    /// <summary>Preserves acknowledged observations when a rejection is replayed.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "EventStore requires instance Apply methods for replay discovery.")]
    public void Apply(SecurityEventRejected item) => ArgumentNullException.ThrowIfNull(item);
}
