using System.Collections.Immutable;
using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Agent;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>
/// One tenant observation. The server supplies the applicable gate set and verdict. Passing observations
/// alone establish neither Agent callability nor release qualification.
/// </summary>
public sealed class AgentReadinessView
{
    /// <summary>Checks the supplied verdict against a snapshot of the public evidence at one registry checkpoint.</summary>
    public AgentReadinessView(
        AgentLifecycleStatus lifecycle,
        bool suspended,
        ReadinessCallability callability,
        AgentReadinessStatus status,
        string projectionId,
        string projectionVersion,
        ReadinessFreshness freshness,
        string environmentProfile,
        int operationGateMatrixVersion,
        long registryRevision,
        string gateSet,
        IReadOnlyList<ReadinessGate> gates,
        IReadOnlyList<ReadinessBlockerCode> blockers)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(freshness);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectionVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentProfile);
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(blockers);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(registryRevision);

        if (projectionId is not ("agent-setup" or "launch-readiness"))
        {
            throw new ArgumentException("Expected an Agent readiness projection.", nameof(projectionId));
        }

        if (environmentProfile.Split('@') is not [{ Length: > 0 }, { Length: > 0 }]
            || environmentProfile.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("A versioned environment profile is required.", nameof(environmentProfile));
        }

        if (operationGateMatrixVersion != 8)
        {
            throw new ArgumentOutOfRangeException(nameof(operationGateMatrixVersion));
        }

        if (gateSet != "AgentCallAcceptance")
        {
            throw new ArgumentException("Expected the AgentCallAcceptance gate set.", nameof(gateSet));
        }

        if (lifecycle == AgentLifecycleStatus.Unknown || !Enum.IsDefined(lifecycle)
            || (status.ActiveNotProvenCallable && lifecycle != AgentLifecycleStatus.Active))
        {
            throw new ArgumentException("Invalid lifecycle evidence.", nameof(lifecycle));
        }

        if (freshness.Basis != FreshnessBasis.ValidityWindow
            || freshness.EvaluatedAt != status.Provider.Freshness.EvaluatedAt
            || (freshness.EvaluatedAt >= freshness.ValidUntil && !status.Stale))
        {
            throw new ArgumentException("Agent and Provider require consistent server observations.", nameof(freshness));
        }

        GateSet = gateSet;
        Gates = gates.ToImmutableList();
        Blockers = blockers.ToImmutableList();
        ValidateGateEvidence(status.Provider);

        if (lifecycle == AgentLifecycleStatus.Active && !status.ActiveNotProvenCallable
            && (Gates.Any(gate => gate.State is ReadinessGateState.Block or ReadinessGateState.InsufficientEvidence)
                || Blockers.Any(code => code is ReadinessBlockerCode.GateRecordMissing
                    or ReadinessBlockerCode.EvidenceNotRecorded or ReadinessBlockerCode.InsufficientEvidence)))
        {
            throw new ArgumentException("Active Agents without gate proof require ActiveNotProvenCallable.", nameof(status));
        }

        if (callability is not (ReadinessCallability.Blocked or ReadinessCallability.Callable)
            || (callability == ReadinessCallability.Callable
                && (lifecycle != AgentLifecycleStatus.Active || suspended || status.ActiveNotProvenCallable
                    || status.AuthorityUnresolved || status.Stale || status.Provider.Callability != ReadinessCallability.Callable
                    || freshness.ValidUntil > status.Provider.ValidUntil
                    || Blockers.Count != 0 || Gates.Any(gate => gate.State != ReadinessGateState.Pass))))
        {
            throw new ArgumentException("Agent verdict contradicts the supplied evidence.", nameof(callability));
        }

        Lifecycle = lifecycle;
        Suspended = suspended;
        Callability = callability;
        Status = status;
        ProjectionId = projectionId;
        ProjectionVersion = projectionVersion;
        Freshness = freshness;
        EnvironmentProfile = environmentProfile;
        OperationGateMatrixVersion = operationGateMatrixVersion;
        RegistryRevision = registryRevision;
    }

    /// <summary>Gets the independently recorded Agent lifecycle.</summary>
    public AgentLifecycleStatus Lifecycle { get; }

    /// <summary>Gets a value indicating whether calls are suspended.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool Suspended { get; private init; }

    /// <summary>Gets the explicit server verdict for this Agent.</summary>
    public ReadinessCallability Callability { get; }

    /// <summary>Gets the selected Provider and Agent conditions.</summary>
    public AgentReadinessStatus Status { get; }

    /// <summary>Gets the authoritative projection identifier.</summary>
    public string ProjectionId { get; }

    /// <summary>Gets the opaque projection version.</summary>
    public string ProjectionVersion { get; }

    /// <summary>Gets the server-evaluated validity window.</summary>
    public ReadinessFreshness Freshness { get; }

    /// <summary>Gets the versioned environment profile.</summary>
    public string EnvironmentProfile { get; }

    /// <summary>Gets the operation gate matrix version used by the producer.</summary>
    public int OperationGateMatrixVersion { get; }

    /// <summary>Gets the single registry checkpoint read across all supplied gates.</summary>
    public long RegistryRevision { get; }

    /// <summary>Gets the name of the gate set evaluated by the server.</summary>
    public string GateSet { get; }

    /// <summary>Gets one public effective state per applicable gate.</summary>
    public IReadOnlyList<ReadinessGate> Gates { get; }

    /// <summary>Gets the safe cross-gate blocker codes, including independent decision blockers.</summary>
    public IReadOnlyList<ReadinessBlockerCode> Blockers { get; }

    private void ValidateGateEvidence(ProviderReadinessResult provider)
    {
        // Matrix v8 inherits the register's AgentCallAcceptance set. Order is immaterial.
        var remaining = new HashSet<string>(StringComparer.Ordinal)
        {
            "LR-TOPOLOGY", "LR-EVENTSTORE", "LR-TENANT-ACCESS", "LR-PARTY-IDENTITY",
            "LR-CONVERSATION-CONTEXT", "LR-PROVIDER", "LR-TOKENIZER", "LR-SAFETY",
            "LR-SECRETS", "LR-COST", "LR-AUDIT-PROTECTION-DELETION", "LR-CAPACITY-FAIRNESS",
        };
        if (remaining.Count != Gates.Count || Gates.Any(gate => gate is null || !remaining.Remove(gate.GateId)))
        {
            throw new ArgumentException("Each AgentCallAcceptance gate requires exactly one observation.", nameof(Gates));
        }

        ReadinessGateState providerState = Gates.Single(gate => gate.GateId == "LR-PROVIDER").State;
        if ((providerState == ReadinessGateState.Stale) != (provider.ReasonCode == ProviderReadinessReasonCode.Stale)
            || (providerState == ReadinessGateState.Pass && provider.Callability == ReadinessCallability.Blocked))
        {
            throw new ArgumentException("LR-PROVIDER contradicts the selected Provider.", nameof(Gates));
        }

        if (Blockers.Any(code => code == ReadinessBlockerCode.Unknown || !Enum.IsDefined(code))
            || (Blockers.Count == 0 && Gates.Any(gate => gate.State == ReadinessGateState.Block))
            || (Gates.Any(gate => gate.State == ReadinessGateState.InsufficientEvidence)
                && !Blockers.Contains(ReadinessBlockerCode.InsufficientEvidence)))
        {
            throw new ArgumentException("Blocking gates require defined blocker codes.", nameof(Blockers));
        }
    }
}
