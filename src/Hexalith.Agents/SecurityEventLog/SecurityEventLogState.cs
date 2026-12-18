using Hexalith.Agents.Contracts.SecurityEventLog;

namespace Hexalith.Agents.SecurityEventLog;

/// <summary>Daily immutable id-index folded from recorded security events.</summary>
public sealed class SecurityEventLogState
{
    /// <summary>Gets acknowledged original observations by exact id.</summary>
    public Dictionary<string, RecordSecurityEvent> Observations { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Records each original once and preserves it on exact replay.</summary>
    /// <exception cref="InvalidOperationException">The index is unavailable or the recorded history conflicts.</exception>
    public void Apply(SecurityEventRecorded item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Observations is null)
        {
            throw new InvalidOperationException("Security observation index is unavailable.");
        }

        string id = item.Observation.SecurityObservationId;
        if (!Observations.TryAdd(id, item.Observation) && Observations[id] != item.Observation)
        {
            throw new InvalidOperationException("Security observation history conflicts with its original.");
        }
    }

    /// <summary>Preserves acknowledged observations when a rejection is replayed.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "EventStore requires instance Apply methods for replay discovery.")]
    public void Apply(SecurityEventRejected item) => ArgumentNullException.ThrowIfNull(item);
}
