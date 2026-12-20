using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Effective state reported for a registry gate.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<ReadinessGateState>))]
public enum ReadinessGateState
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>Evidence meets the applicable contract.</summary>
    Pass = 1,

    /// <summary>The control recorded a failure.</summary>
    Block = 2,

    /// <summary>Required evidence is incomplete.</summary>
    InsufficientEvidence = 3,

    /// <summary>The observation has expired or been superseded.</summary>
    Stale = 4,
}
