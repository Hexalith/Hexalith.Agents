using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Outcome of a tenant readiness read, independent of callability.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<ReadinessInspectionStatus>))]
public enum ReadinessInspectionStatus
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>The inspection returned an observation.</summary>
    Success = 1,

    /// <summary>The read was denied.</summary>
    NotAuthorized = 2,

    /// <summary>The requested Agent was not found.</summary>
    AgentNotFound = 3,

    /// <summary>No trustworthy read was available.</summary>
    Unavailable = 4,
}
