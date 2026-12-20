using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Explicit server verdict for the evaluated Agent or Provider.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<ReadinessCallability>))]
public enum ReadinessCallability
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>The server found the subject callable.</summary>
    Callable = 1,

    /// <summary>The subject cannot be called.</summary>
    Blocked = 2,
}
