namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Public state of an applicable gate at the enclosing inspection's registry revision.</summary>
public sealed class ReadinessGate
{
    /// <summary>Accepts only published GateIds and effective states.</summary>
    public ReadinessGate(string gateId, ReadinessGateState state)
    {
        if (gateId is not ("LR-TOPOLOGY" or "LR-EVENTSTORE" or "LR-TENANT-ACCESS" or "LR-PARTY-IDENTITY"
            or "LR-CONVERSATION-CONTEXT" or "LR-CONVERSATIONS-MEMBERSHIP-POSTING" or "LR-PROVIDER"
            or "LR-TOKENIZER" or "LR-SAFETY" or "LR-SECRETS" or "LR-COST" or "LR-AUDIT-PROTECTION-DELETION"
            or "LR-RECOVERY" or "LR-CAPACITY-FAIRNESS" or "LR-UI-CONFORMANCE" or "LR-RUNTIME-PERFORMANCE"
            or "LR-UI-PERFORMANCE" or "LR-PRODUCT-METRICS"))
        {
            throw new ArgumentException("Unknown readiness gate.", nameof(gateId));
        }

        if (state == ReadinessGateState.Unknown || !Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        GateId = gateId;
        State = state;
    }

    /// <summary>Gets the stable register identifier.</summary>
    public string GateId { get; }

    /// <summary>Gets the effective state at evaluation.</summary>
    public ReadinessGateState State { get; }
}
