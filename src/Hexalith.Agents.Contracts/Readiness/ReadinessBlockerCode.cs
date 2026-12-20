using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Support-safe cross-gate blocker vocabulary from the launch register.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<ReadinessBlockerCode>))]
public enum ReadinessBlockerCode
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>A required observation is absent.</summary>
    GateRecordMissing = 1,

    /// <summary>No evidence was accepted.</summary>
    EvidenceNotRecorded = 2,

    /// <summary>Compatibility work awaits commitment.</summary>
    DependencyUncommitted = 3,

    /// <summary>A required dependency is unavailable.</summary>
    DependencyNotAvailable = 4,

    /// <summary>Evidence does not meet the required level.</summary>
    InsufficientEvidence = 5,

    /// <summary>An applicable assumption remains unresolved.</summary>
    UnretiredAssumption = 6,

    /// <summary>A required decision is missing, open, or unapproved.</summary>
    OpenDecision = 7,

    /// <summary>The requested gate is outside the authorized scope.</summary>
    GateOutOfScope = 8,

    /// <summary>A kill-switch review is overdue.</summary>
    TriggerReviewOverdue = 9,

    /// <summary>A suspension review is overdue.</summary>
    SuspensionReviewOverdue = 10,

    /// <summary>A deferred assumption still blocks the evaluation.</summary>
    DeferredAssumption = 11,

    /// <summary>Required payload protection is unavailable.</summary>
    PayloadProtectionUnavailable = 12,

    /// <summary>The recorded cost posture is prohibited.</summary>
    ProhibitedCostControlPosture = 13,
}
