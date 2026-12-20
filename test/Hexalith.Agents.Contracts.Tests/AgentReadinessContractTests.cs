using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Readiness;

using Shouldly;

namespace Hexalith.Agents.Contracts.Tests;

/// <summary>Offline tenant inspection contracts for a synthetic Agent and selected Provider.</summary>
public sealed class AgentReadinessContractTests
{
    private static readonly DateTimeOffset _evaluation = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly string[] _gateIds =
    [
        "LR-PROVIDER", "LR-SAFETY", "LR-TOPOLOGY", "LR-EVENTSTORE", "LR-TENANT-ACCESS", "LR-PARTY-IDENTITY",
        "LR-CONVERSATION-CONTEXT", "LR-TOKENIZER", "LR-SECRETS", "LR-COST", "LR-AUDIT-PROTECTION-DELETION", "LR-CAPACITY-FAIRNESS",
    ];

    /// <summary>A callable warning carries the original observation and one registry read to the consumer.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WarningAndCheckpointRoundTrip(bool web)
    {
        JsonSerializerOptions options = web ? JsonSerializerOptions.Web : JsonSerializerOptions.Default;
        var result = new AgentReadinessResult(ReadinessInspectionStatus.Success, Create());
        string json = JsonSerializer.Serialize(result, options);
        AgentReadinessView view = ReadinessJson.ReadAgent(json).Readiness!;
        view.Lifecycle.ShouldBe(AgentLifecycleStatus.Active);
        view.Suspended.ShouldBeFalse();
        view.Callability.ShouldBe(ReadinessCallability.Callable);
        view.Status.Provider.OperationalState.ShouldBe(ProviderOperationalState.Degraded);
        view.Status.Provider.Callability.ShouldBe(ReadinessCallability.Callable);
        view.Status.Provider.ReasonCode.ShouldBe(ProviderReadinessReasonCode.NonBlockingOperationalWarning);
        view.Freshness.EvaluatedAt.ShouldBe(_evaluation);
        view.Status.Provider.Freshness.EvaluatedAt.ShouldBe(_evaluation);
        view.RegistryRevision.ShouldBe(123);
        view.OperationGateMatrixVersion.ShouldBe(8);
        view.EnvironmentProfile.ShouldBe("fixture@1");
        view.ProjectionId.ShouldBe("agent-setup");
        view.ProjectionVersion.ShouldBe("projected-7");
        view.Blockers.ShouldBeEmpty();
        view.GateSet.ShouldBe("AgentCallAcceptance");
        view.Gates.Select(gate => gate.GateId).ShouldBe(_gateIds);
    }

    /// <summary>A later value cannot replace contradictory evidence in the raw response.</summary>
    [Theory]
    [InlineData(false, "Suspended", "Suspended", "true")]
    [InlineData(true, "suspended", "Suspended", "true")]
    [InlineData(false, "AuthorityUnresolved", "AuthorityUnresolved", "true")]
    [InlineData(true, "stale", "Stale", "true")]
    [InlineData(true, "state", "State", "\"Block\"")]
    [InlineData(false, "CapabilityVersion", "CapabilityVersion", "0")]
    public void RepeatedEvidenceIsRejected(bool web, string field, string duplicate, string conflict)
    {
        JsonSerializerOptions options = web ? JsonSerializerOptions.Web : JsonSerializerOptions.Default;
        string json = JsonSerializer.Serialize(new AgentReadinessResult(ReadinessInspectionStatus.Success, Create()), options);
        string repeated = json.Replace($"\"{field}\":", $"\"{duplicate}\":{conflict},\"{field}\":", StringComparison.Ordinal);
        Should.Throw<JsonException>(() => ReadinessJson.ReadAgent(repeated));
    }

    /// <summary>Agent and nested Provider timestamps require explicit UTC on the wire.</summary>
    [Theory]
    [InlineData("evaluatedAt", "2026-12-01T12:00:00")]
    [InlineData("observedAt", "2026-12-01T12:00:00")]
    [InlineData("validUntil", "2026-12-01T12:02:00")]
    public void AgentRequiresExplicitUtc(string name, string instant)
    {
        string json = JsonSerializer.Serialize(new AgentReadinessResult(ReadinessInspectionStatus.Success, Create()), JsonSerializerOptions.Web);
        string field = $"\"{name}\":\"{instant}";
        string missing = json.Replace(field + "+00:00", field, StringComparison.Ordinal);
        Should.Throw<JsonException>(() => ReadinessJson.ReadAgent(missing));
        ReadinessJson.ReadAgent(json.Replace("+00:00", "Z", StringComparison.Ordinal)).Readiness!.Freshness.EvaluatedAt.ShouldBe(_evaluation);
    }

    /// <summary>Agent validity may end at the Provider deadline or earlier.</summary>
    [Fact]
    public void CallableAgentCannotOutlastProvider()
    {
        DateTimeOffset expiry = _evaluation.AddMinutes(2);
        Create(expiry: expiry).Freshness.ValidUntil.ShouldBe(expiry);
        Create(expiry: expiry.AddTicks(-1)).Callability.ShouldBe(ReadinessCallability.Callable);
        Should.Throw<ArgumentException>(() => Create(expiry: expiry.AddTicks(1)));
        RejectMutation(view => view["Freshness"]!["ValidUntil"] = expiry.AddTicks(1));
    }

    /// <summary>Only the public contract fields appear in the response.</summary>
    [Fact]
    public void InspectionWireKeysAreClosed()
    {
        JsonNode node = Wire();
        AssertKeys(node, "Status Readiness");
        JsonNode view = node["Readiness"]!;
        AssertKeys(view, "Lifecycle Suspended Callability Status ProjectionId ProjectionVersion Freshness "
            + "EnvironmentProfile OperationGateMatrixVersion RegistryRevision GateSet Gates Blockers");
        AssertKeys(view["Status"]!, "Provider ActiveNotProvenCallable Stale AuthorityUnresolved");
        AssertKeys(view["Gates"]![0]!, "GateId State");
    }

    /// <summary>No denied inspection can carry even a count or a scoped missing-entry reason.</summary>
    [Theory]
    [InlineData(ReadinessInspectionStatus.NotAuthorized)]
    [InlineData(ReadinessInspectionStatus.AgentNotFound)]
    [InlineData(ReadinessInspectionStatus.Unavailable)]
    public void FailedReadsNeverCarryEvidence(ReadinessInspectionStatus outcome)
    {
        var denied = new AgentReadinessResult(outcome);
        string json = JsonSerializer.Serialize(denied);
        json.ShouldBe($$"""{"Status":"{{outcome}}"}""");
        ReadinessJson.ReadAgent(json).Readiness.ShouldBeNull();
        Should.Throw<ArgumentException>(() => new AgentReadinessResult(outcome, Create()));
        JsonNode node = Wire();
        node["Status"] = outcome.ToString();
        AssertRejected(node);
    }

    /// <summary>Lifecycle and individual blocking conditions survive independently of the Provider verdict.</summary>
    [Fact]
    public void ActiveIsInsufficientWithoutExplicitProof()
    {
        Should.Throw<ArgumentException>(() => Create(suspended: true));
        Should.Throw<ArgumentException>(() => Create(lifecycle: AgentLifecycleStatus.Draft));
        Should.Throw<ArgumentException>(() => Create(lifecycle: AgentLifecycleStatus.Disabled));
        Should.Throw<ArgumentException>(() => Create(activeNotProven: true));
        Should.Throw<ArgumentException>(() => Create(stale: true));
        Should.Throw<ArgumentException>(() => Create(unresolved: true));
        Should.Throw<ArgumentException>(() => Create(verdict: ReadinessCallability.Unknown));
        Should.Throw<ArgumentException>(() => Create(verdict: (ReadinessCallability)123));
        AgentReadinessView blocked = Create(verdict: ReadinessCallability.Blocked, suspended: true, activeNotProven: true,
            stale: true, unresolved: true);
        AgentReadinessView copy = JsonSerializer.Deserialize<AgentReadinessView>(JsonSerializer.Serialize(blocked))!;
        copy.Lifecycle.ShouldBe(AgentLifecycleStatus.Active);
        copy.Suspended.ShouldBeTrue();
        copy.Status.ActiveNotProvenCallable.ShouldBeTrue();
        copy.Status.AuthorityUnresolved.ShouldBeTrue();
        copy.Status.Stale.ShouldBeTrue();
        copy.Callability.ShouldBe(ReadinessCallability.Blocked);
        copy.Status.Provider.Callability.ShouldBe(ReadinessCallability.Callable);
    }

    /// <summary>A stale Provider must be carried with a stale LR-PROVIDER gate and a blocked Agent.</summary>
    [Fact]
    public void StaleProviderRequiresMatchingGate()
    {
        JsonNode node = Wire();
        JsonNode view = node["Readiness"]!;
        view["Callability"] = "Blocked";
        view["Status"]!["Provider"]!["ObservedAt"] = _evaluation.AddTicks(1);
        AssertRejected(node);
        view["Gates"]![0]!["State"] = "Stale";
        AgentReadinessView blocked = ReadinessJson.ReadAgent(node.ToJsonString()).Readiness!;
        blocked.Status.Provider.ReasonCode.ShouldBe(ProviderReadinessReasonCode.Stale);
        blocked.Gates[0].State.ShouldBe(ReadinessGateState.Stale);
        blocked.Callability.ShouldBe(ReadinessCallability.Blocked);
        view["Callability"] = "Callable";
        AssertRejected(node);
    }

    /// <summary>Checks profile, matrix, checkpoint, inventory and gate completeness.</summary>
    [Fact]
    public void IncompleteOrConflictingRegistryEvidenceIsRejected()
    {
        Should.Throw<ArgumentException>(() => Create(matrixVersion: 7));
        Should.Throw<ArgumentException>(() => Create(matrixVersion: 9));
        Should.Throw<ArgumentException>(() => Create(revision: 0));
        Should.Throw<ArgumentException>(() => Create(profile: "fixture"));
        Should.Throw<ArgumentException>(() => Create(profile: "fixture@@1"));
        Should.Throw<ArgumentException>(() => Create(gateSet: "Unknown"));
        ReadinessGate[] gates = PassingGates();
        Should.Throw<ArgumentException>(() => Create(gates: gates[..1]));
        Should.Throw<ArgumentException>(() => Create(gates: gates[..^1]));
        Should.Throw<ArgumentException>(() => Create(gates: [.. gates, Pass("LR-SAFETY")]));
        gates[1] = Pass("LR-RECOVERY");
        Should.Throw<ArgumentException>(() => Create(gates: gates));
        gates[1] = Pass("LR-PROVIDER");
        Should.Throw<ArgumentException>(() => Create(gates: gates));
        gates[1] = null!;
        Should.Throw<ArgumentException>(() => Create(gates: gates));
        Should.Throw<ArgumentException>(() => Pass("LR-UNKNOWN"));
        Should.Throw<ArgumentException>(() => Create(blockers: [ReadinessBlockerCode.OpenDecision]));
        Should.Throw<ArgumentException>(() => Create(blockers: [(ReadinessBlockerCode)999]));
        foreach (ReadinessGateState state in Enum.GetValues<ReadinessGateState>().Where(s => s != ReadinessGateState.Pass))
        {
            Should.Throw<ArgumentException>(() => Create(gates: [gates[0], new("LR-SAFETY", state), .. gates[2..]]));
        }
    }

    /// <summary>Independent decision blockers cannot explain a gate's insufficient evidence.</summary>
    [Fact]
    public void InsufficientEvidenceRequiresItsOwnBlocker()
    {
        ReadinessGate[] gates = PassingGates();
        gates[1] = new("LR-SAFETY", ReadinessGateState.InsufficientEvidence);
        Should.Throw<ArgumentException>(() => Create(verdict: ReadinessCallability.Blocked, activeNotProven: true, gates: gates));
        Should.Throw<ArgumentException>(() => Create(verdict: ReadinessCallability.Blocked, activeNotProven: true, gates: gates,
            blockers: [ReadinessBlockerCode.OpenDecision]));
        RejectMutation(view =>
        {
            view["Callability"] = "Blocked";
            view["Status"]!["ActiveNotProvenCallable"] = true;
            view["Gates"]![1]!["State"] = "InsufficientEvidence";
            view["Blockers"]!.AsArray().Add("OpenDecision");
        });
    }

    /// <summary>Active lifecycle with missing or failed gate proof requires the explicit sibling flag.</summary>
    [Theory]
    [InlineData(ReadinessGateState.Block, ReadinessBlockerCode.DependencyNotAvailable)]
    [InlineData(ReadinessGateState.Block, ReadinessBlockerCode.GateRecordMissing)]
    [InlineData(ReadinessGateState.InsufficientEvidence, ReadinessBlockerCode.InsufficientEvidence)]
    public void ActiveGateFailureRequiresUnprovenFlag(ReadinessGateState state, ReadinessBlockerCode blocker)
    {
        ReadinessGate[] gates = PassingGates();
        gates[1] = new("LR-SAFETY", state);
        Should.Throw<ArgumentException>(() => Create(verdict: ReadinessCallability.Blocked, gates: gates, blockers: [blocker]));
        AgentReadinessView active = Create(verdict: ReadinessCallability.Blocked, activeNotProven: true, gates: gates, blockers: [blocker]);
        JsonNode node = JsonSerializer.SerializeToNode(new AgentReadinessResult(ReadinessInspectionStatus.Success, active))!;
        node["Readiness"]!["Status"]!["ActiveNotProvenCallable"] = false;
        AssertRejected(node);
        Create(lifecycle: AgentLifecycleStatus.Disabled, verdict: ReadinessCallability.Blocked, gates: gates, blockers: [blocker])
            .Status.ActiveNotProvenCallable.ShouldBeFalse();
    }

    /// <summary>Gate and blocker snapshots remain unchanged after caller mutation.</summary>
    [Fact]
    public void SnapshotPreservesSafeBlockersAndPreventsMutation()
    {
        ReadinessGate[] gates = PassingGates();
        gates[1] = new("LR-SAFETY", ReadinessGateState.InsufficientEvidence);
        ReadinessBlockerCode[] blockers = [ReadinessBlockerCode.OpenDecision, ReadinessBlockerCode.InsufficientEvidence];
        AgentReadinessView view = Create(verdict: ReadinessCallability.Blocked, activeNotProven: true, gates: gates, blockers: blockers);
        gates[1] = Pass("LR-SAFETY");
        blockers[0] = ReadinessBlockerCode.Unknown;
        Should.Throw<NotSupportedException>(() => ((IList<ReadinessGate>)view.Gates).Clear());
        Should.Throw<NotSupportedException>(() => ((IList<ReadinessBlockerCode>)view.Blockers).Clear());
        ((ICollection)view.Gates).SyncRoot.ShouldBeSameAs(view.Gates);
        ((ICollection)view.Blockers).SyncRoot.ShouldBeSameAs(view.Blockers);
        AgentReadinessView copy = JsonSerializer.Deserialize<AgentReadinessView>(JsonSerializer.Serialize(view))!;
        copy.Gates[1].GateId.ShouldBe("LR-SAFETY");
        copy.Gates[1].State.ShouldBe(ReadinessGateState.InsufficientEvidence);
        copy.Blockers[0].ShouldBe(ReadinessBlockerCode.OpenDecision);
        copy.Callability.ShouldBe(ReadinessCallability.Blocked);
    }

    /// <summary>Missing required data, including false-valued flags, must never default to successful evidence.</summary>
    [Fact]
    public void MissingFieldsCannotBecomeCallable()
    {
        foreach (string path in new[] { "", "Readiness", "Readiness.Status", "Readiness.Gates.0" })
        {
            JsonNode wire = Wire();
            JsonObject target = path switch
            {
                "" => wire.AsObject(),
                "Readiness" => wire["Readiness"]!.AsObject(),
                "Readiness.Status" => wire["Readiness"]!["Status"]!.AsObject(),
                _ => wire["Readiness"]!["Gates"]![0]!.AsObject(),
            };
            foreach (string key in target.Select(pair => pair.Key).ToArray())
            {
                JsonNode? saved = target[key];
                target.Remove(key);
                AssertRejected(wire);
                target[key] = saved;
            }
        }
    }

    /// <summary>Mutating the JSON bypasses neither checkpoint validation nor the cross-field checks.</summary>
    [Fact]
    public void ContradictoryWireProofIsRejected()
    {
        JsonNode node = Wire();
        node["Status"] = "Future";
        AssertRejected(node);
        RejectMutation(view => view["Callability"] = "Future");
        RejectMutation(view => view["Lifecycle"] = 999);
        RejectMutation(view => view["Status"]!["Stale"] = true);
        RejectMutation(view => view["Suspended"] = true);
        RejectMutation(view => view["OperationGateMatrixVersion"] = 7);
        RejectMutation(view => view["RegistryRevision"] = -1);
        RejectMutation(view => view["Freshness"]!["EvaluatedAt"] = _evaluation.AddSeconds(1));
        RejectMutation(view => view["Freshness"]!["ValidUntil"] = _evaluation);
        RejectMutation(view => view["Gates"]![0]!["State"] = "Future");
        RejectMutation(view => view["GateSet"] = "Unknown");
        RejectMutation(view => view["Gates"]!.AsArray().RemoveAt(1));
        RejectMutation(view => view["Gates"]![1]!["GateId"] = "LR-RECOVERY");
        RejectMutation(view => view["Gates"]![1]!["GateId"] = "LR-PROVIDER");
        RejectMutation(view => view["Gates"]![1]!["State"] = "Stale");
        RejectMutation(view => view["Status"]!["Provider"]!["ObservedAt"] = _evaluation.AddSeconds(1));
        RejectMutation(view => view["Blockers"]!.AsArray().Add("UnknownBlocker"));
        RejectMutation(view => view["Blockers"]!.AsArray().Add("OpenDecision"));
    }

    /// <summary>Pins additive inspection and registry names and numeric values.</summary>
    [Fact]
    public void RegistryOrdinalsAreStable()
    {
        ProviderReadinessContractTests.Pin<ReadinessInspectionStatus>("Unknown Success NotAuthorized AgentNotFound Unavailable");
        ProviderReadinessContractTests.Pin<ReadinessGateState>("Unknown Pass Block InsufficientEvidence Stale");
        ProviderReadinessContractTests.Pin<ReadinessBlockerCode>("Unknown GateRecordMissing EvidenceNotRecorded DependencyUncommitted "
            + "DependencyNotAvailable InsufficientEvidence UnretiredAssumption OpenDecision GateOutOfScope TriggerReviewOverdue "
            + "SuspensionReviewOverdue DeferredAssumption PayloadProtectionUnavailable ProhibitedCostControlPosture");
    }

    private static JsonNode Wire()
        => JsonSerializer.SerializeToNode(new AgentReadinessResult(ReadinessInspectionStatus.Success, Create()))!;

    private static void RejectMutation(Action<JsonNode> mutation)
    {
        JsonNode wire = Wire();
        mutation(wire["Readiness"]!);
        AssertRejected(wire);
    }

    private static void AssertRejected(JsonNode wire)
    {
        Exception? error = Record.Exception(() => { _ = ReadinessJson.ReadAgent(wire.ToJsonString()); });
        (error is JsonException or ArgumentException).ShouldBeTrue(wire.ToJsonString());
    }

    private static void AssertKeys(JsonNode node, string keys)
        => node.AsObject().Select(pair => pair.Key).Order().ShouldBe(keys.Split(' ').Order());

    private static ReadinessGate Pass(string id) => new(id, ReadinessGateState.Pass);

    private static ReadinessGate[] PassingGates() => _gateIds.Select(Pass).ToArray();

    private static AgentReadinessView Create(
        AgentLifecycleStatus lifecycle = AgentLifecycleStatus.Active,
        bool suspended = false,
        ReadinessCallability verdict = ReadinessCallability.Callable,
        bool activeNotProven = false,
        bool stale = false,
        bool unresolved = false,
        string profile = "fixture@1",
        int matrixVersion = 8,
        long revision = 123,
        string gateSet = "AgentCallAcceptance",
        DateTimeOffset? expiry = null,
        IReadOnlyList<ReadinessGate>? gates = null,
        IReadOnlyList<ReadinessBlockerCode>? blockers = null)
    {
        var freshness = new ReadinessFreshness(1, FreshnessBasis.ValidityWindow, _evaluation, null, null, _evaluation.AddMinutes(2));
        var provider = new ProviderReadinessResult(ProviderOperationalState.Degraded, ReadinessCallability.Callable,
            ProviderReadinessReasonCode.NonBlockingOperationalWarning, 3, 5, 5, null, _evaluation, freshness.ValidUntil!.Value, freshness);
        var status = new AgentReadinessStatus(provider, activeNotProven, stale, unresolved);
        var agentWindow = new ReadinessFreshness(1, FreshnessBasis.ValidityWindow, _evaluation, null, null, expiry ?? freshness.ValidUntil);
        return new AgentReadinessView(lifecycle, suspended, verdict, status, "agent-setup", "projected-7", agentWindow, profile,
            matrixVersion, revision, gateSet, gates ?? PassingGates(), blockers ?? []);
    }
}
