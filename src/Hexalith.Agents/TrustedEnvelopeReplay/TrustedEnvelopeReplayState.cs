using Hexalith.Agents.Contracts.TrustedEnvelopeReplay;

namespace Hexalith.Agents.TrustedEnvelopeReplay;

/// <summary>Immutable first-seen replay facts folded only from accepted events.</summary>
public sealed class TrustedEnvelopeReplayState
{
    /// <summary>Gets the first accepted registration.</summary>
    [System.Text.Json.Serialization.JsonInclude]
    public RegisterTrustedEnvelopeFirstSeen? Registration { get; private set; }

    /// <summary>Applies the original event; malformed or contradictory accepted history cannot silently overwrite it.</summary>
    /// <exception cref="ArgumentNullException">The event is null.</exception>
    /// <exception cref="InvalidOperationException">The event registration is missing, is malformed on first use, or conflicts with the original registration.</exception>
    public void Apply(TrustedEnvelopeFirstSeen item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Registration is null)
        {
            throw new InvalidOperationException("First-seen replay event registration is missing.");
        }

        if (Registration is null)
        {
            if (!TrustedEnvelopeReplayAggregate.IsValidFirstRegistration(item.Registration))
            {
                throw new InvalidOperationException("First-seen replay event registration is malformed.");
            }

            Registration = item.Registration;
            return;
        }

        // Record equality compares DateTimeOffset instants only. History must also preserve both offsets.
        if (Registration != item.Registration
            || Registration.FirstSeenAt.Offset != item.Registration.FirstSeenAt.Offset
            || Registration.RetainUntil.Offset != item.Registration.RetainUntil.Offset)
        {
            throw new InvalidOperationException("Replay history conflicts with the original registration.");
        }
    }

    /// <summary>Preserves original facts when a rejected command is replayed.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "EventStore requires instance Apply methods for replay discovery.")]
    public void Apply(TrustedEnvelopeReplayRejected item) => ArgumentNullException.ThrowIfNull(item);
}
