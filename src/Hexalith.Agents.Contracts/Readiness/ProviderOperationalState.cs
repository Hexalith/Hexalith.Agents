using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Operational state of the selected catalog entry.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<ProviderOperationalState>))]
public enum ProviderOperationalState
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>The entry passed all required checks.</summary>
    Ready = 1,

    /// <summary>The entry passed with a non-blocking warning.</summary>
    Degraded = 2,

    /// <summary>At least one required check failed.</summary>
    Blocked = 3,
}
