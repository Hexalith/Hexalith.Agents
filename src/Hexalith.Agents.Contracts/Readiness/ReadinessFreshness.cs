namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>One versioned AD-17 observation evaluated by the server, independent of the consumer's clock.</summary>
public sealed class ReadinessFreshness
{
    /// <summary>Creates a validity window or a projection revision observation.</summary>
    public ReadinessFreshness(
        int version,
        FreshnessBasis basis,
        DateTimeOffset evaluatedAt,
        long? expectedRevision,
        long? observedRevision,
        DateTimeOffset? validUntil)
    {
        if (version != 1)
        {
            throw new ArgumentOutOfRangeException(nameof(version));
        }

        RequireUtc(evaluatedAt, nameof(evaluatedAt));
        switch (basis)
        {
            case FreshnessBasis.ValidityWindow when validUntil is { } expiry && expectedRevision is null && observedRevision is null:
                RequireUtc(expiry, nameof(validUntil));
                break;
            case FreshnessBasis.RevisionLag when observedRevision is >= 0 && expectedRevision is null or >= 0 && validUntil is null:
                break;
            default:
                throw new ArgumentException("Freshness fields must match the declared basis.", nameof(basis));
        }

        Version = version;
        Basis = basis;
        EvaluatedAt = evaluatedAt;
        ExpectedRevision = expectedRevision;
        ObservedRevision = observedRevision;
        ValidUntil = validUntil;
    }

    /// <summary>Gets the freshness schema version.</summary>
    public int Version { get; }

    /// <summary>Gets the evidence discriminator.</summary>
    public FreshnessBasis Basis { get; }

    /// <summary>Gets the original UTC evaluation instant.</summary>
    public DateTimeOffset EvaluatedAt { get; }

    /// <summary>Gets the optional accepted-write revision for revision lag.</summary>
    public long? ExpectedRevision { get; }

    /// <summary>Gets the projected revision for revision lag.</summary>
    public long? ObservedRevision { get; }

    /// <summary>Gets the exclusive UTC expiry for a validity window.</summary>
    public DateTimeOffset? ValidUntil { get; }

    /// <summary>Rejects missing instants and non-UTC observations.</summary>
    internal static void RequireUtc(DateTimeOffset instant, string parameter)
    {
        if (instant == default || instant.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("An explicit UTC instant is required.", parameter);
        }
    }
}
