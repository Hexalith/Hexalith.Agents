using System.Text.Json.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Tenant inspection envelope. Only a successful read can disclose a readiness observation.</summary>
/// <remarks>Untrusted JSON must be read with <see cref="ReadinessJson.ReadAgent"/> to reject duplicate fields.</remarks>
public sealed class AgentReadinessResult
{
    /// <summary>Requires a payload exactly when the inspection succeeded.</summary>
    public AgentReadinessResult(ReadinessInspectionStatus status, AgentReadinessView? readiness = null)
    {
        if (status == ReadinessInspectionStatus.Unknown || !Enum.IsDefined(status)
            || (status == ReadinessInspectionStatus.Success) != (readiness is not null))
        {
            throw new ArgumentException("Inspection status and payload must agree.", nameof(status));
        }

        Status = status;
        Readiness = readiness;
    }

    /// <summary>Gets the inspection outcome, independent of the Agent verdict.</summary>
    public ReadinessInspectionStatus Status { get; }

    /// <summary>Gets the tenant-safe observation for a successful inspection.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AgentReadinessView? Readiness { get; }
}
