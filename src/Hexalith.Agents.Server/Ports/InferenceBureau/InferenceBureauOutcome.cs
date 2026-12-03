namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>A content-free qualification verdict. This is not a settlement or release instruction.</summary>
internal enum InferenceBureauOutcome
{
    /// <summary>Transport or terminal evidence is missing, unverified, or inconclusive.</summary>
    Indeterminate,

    /// <summary>Local validation refused transport. No conclusion about a previous execution is implied.</summary>
    NotDispatched,

    /// <summary>One externally evidenced execution succeeded; output bytes are not returned.</summary>
    SucceededOutputUnavailable,

    /// <summary>One externally evidenced success was handed to the transport-local consumer.</summary>
    SucceededOutputDelivered,

    /// <summary>One externally evidenced execution failed with independently confirmed usage and final cost.</summary>
    FailedWithConfirmedUsage,
}
