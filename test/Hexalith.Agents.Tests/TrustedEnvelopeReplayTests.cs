using System.Reflection;
using System.Text;
using System.Text.Json;
using Hexalith.Agents.Contracts.TrustedEnvelopeReplay;
using Hexalith.Agents.TrustedEnvelopeReplay;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Shouldly;

namespace Hexalith.Agents.Tests;

/// <summary>Pure local replay folds and serialized end-state; no private host or live seam is exercised.</summary>
public sealed class TrustedEnvelopeReplayTests
{
    private const string MissingRegistrationMessage = "First-seen replay event registration is missing.";
    private const string MalformedRegistrationMessage = "First-seen replay event registration is malformed.";
    private const string HistoryConflictMessage = "Replay history conflicts with the original registration.";

    private static readonly string[] EmptyStates = ["new", "{}", """{"Registration":null}"""];
    private static readonly string[] RecoveryHistories = ["events-only", "snapshot-only", "snapshot-plus-duplicate"];

    /// <summary>Pairs each blank identifier with every empty state representation.</summary>
    public static MatrixTheoryData<string, string, string?> BlankIdentityCases => new(
        EmptyStates, ["issuer", "nonce", "tenant", "logical", "key"], [null, "", " \t"]);

    /// <summary>A blank stream or authenticated identifier cannot establish replay history.</summary>
    [Theory]
    [MemberData(nameof(BlankIdentityCases))]
    public void BlankIdentityStopsFirstSeenReplay(string stateKind, string field, string? value)
    {
        var original = Original();
        var malformed = field switch
        {
            "issuer" => original with { Issuer = value! },
            "nonce" => original with { DeliveryNonce = value! },
            "tenant" => original with { TargetTenantId = value! },
            "logical" => original with { LogicalCommandId = value! },
            "key" => original with { SigningKeyVersion = value! },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        AssertMalformedRegistration(stateKind, JsonSerializer.Serialize(new TrustedEnvelopeFirstSeen(malformed)));
    }

    /// <summary>Pairs missing facts, malformed digests and invalid bounds with each empty state.</summary>
    public static MatrixTheoryData<string, string> MalformedRegistrationCases => new(
        EmptyStates, ["empty-object", "short-digest", "long-digest", "unicode-digit", "non-hex", "null-digest",
            "default-first", "default-end", "offset-first", "offset-end", "offset-both", "short", "long"]);

    /// <summary>Malformed non-null registrations must stop replay before the first write.</summary>
    [Theory]
    [MemberData(nameof(MalformedRegistrationCases))]
    public void MalformedRegistrationStopsFirstSeenReplay(string stateKind, string defect)
    {
        string json = defect switch
        {
            "empty-object" => """{"Registration":{}}""",
            "short-digest" or "long-digest" or "unicode-digit" or "non-hex" or "null-digest"
                => JsonSerializer.Serialize(new TrustedEnvelopeFirstSeen(WithInvalidField(Original(), defect))),
            _ => JsonSerializer.Serialize(new TrustedEnvelopeFirstSeen(WithInvalidRetention(Original(), defect))),
        };

        AssertMalformedRegistration(stateKind, json);
    }

    private static void AssertMalformedRegistration(string stateKind, string json)
    {
        var item = JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(json).ShouldNotBeNull();
        item.Registration.ShouldNotBeNull();
        var state = CreateState(stateKind);
        state.Registration.ShouldBeNull();
        string before = JsonSerializer.Serialize(state);

        var error = Record.Exception(() => state.Apply(item));

        JsonSerializer.Serialize(state).ShouldBe(before);
        state.Registration.ShouldBeNull();
        string message = error.ShouldBeOfType<InvalidOperationException>().Message;
        message.ShouldBe(MalformedRegistrationMessage);
        message.ShouldNotBe(MissingRegistrationMessage);
        message.ShouldNotBe(HistoryConflictMessage);
    }

    /// <summary>First delivery on an empty stream emits one first-seen event that restores every field and UTC offset.</summary>
    [Fact]
    public async Task ProcessorRegistersFirstUseOnEmptyStreamAsync()
    {
        var a = Original();
        var empty = new DomainServiceCurrentState(null, [], 0, 0);

        var result = await ProcessHistoryAsync(a, a, empty);

        result.IsSuccess.ShouldBeTrue();
        result.Events.Count.ShouldBe(1);
        _ = result.Events.Single().ShouldBeOfType<TrustedEnvelopeFirstSeen>();
        AssertReplayedRegistration(empty, result, a, isRetry: false);
    }

    /// <summary>Pairs every recovered history shape with matching retry timestamp variations.</summary>
    public static MatrixTheoryData<string, string> ProcessorValidRetryCases => new(
        RecoveryHistories, ["unchanged", "one-hour-later", "default-times", "offset-plus-one-hour"]);

    /// <summary>Matching retries return a zero-event no-op across all recovery shapes and keep original retention fixed.</summary>
    [Theory]
    [MemberData(nameof(ProcessorValidRetryCases))]
    public async Task ProcessorAcknowledgesMatchingRetryAcrossRecoveryHistoriesAsync(string historyKind, string retryTimeKind)
    {
        var (a, recorded, snapshotAtOne) = await RegisterOriginalAsync();
        var history = ValidRecoveryHistory(a, recorded, snapshotAtOne, historyKind);
        var retry = retryTimeKind switch
        {
            "unchanged" => a,
            "one-hour-later" => a with
            {
                FirstSeenAt = a.FirstSeenAt.AddHours(1),
                RetainUntil = a.RetainUntil.AddHours(1),
            },
            "default-times" => a with { FirstSeenAt = default, RetainUntil = default },
            "offset-plus-one-hour" => a with
            {
                FirstSeenAt = a.FirstSeenAt.ToOffset(TimeSpan.FromHours(1)),
                RetainUntil = a.RetainUntil.ToOffset(TimeSpan.FromHours(1)),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(retryTimeKind)),
        };

        var result = await ProcessHistoryAsync(a, retry, history);

        result.IsNoOp.ShouldBeTrue();
        result.Events.ShouldBeEmpty();
        AssertReplayedRegistration(history, result, a, isRetry: true);
    }

    /// <summary>Pairs every recovered history shape with single-field valid retry changes.</summary>
    public static MatrixTheoryData<string, string> ProcessorChangedDeliveryCases => new(
        RecoveryHistories, ["tenant", "logical", "key", "digest"]);

    /// <summary>Nonce reuse with any changed valid authenticated field rejects with ReplayConflict on every history shape.</summary>
    [Theory]
    [MemberData(nameof(ProcessorChangedDeliveryCases))]
    public async Task ProcessorRejectsChangedDeliveryAcrossRecoveryHistoriesAsync(string historyKind, string changedField)
    {
        var (a, recorded, snapshotAtOne) = await RegisterOriginalAsync();
        var history = ValidRecoveryHistory(a, recorded, snapshotAtOne, historyKind);
        var changed = changedField switch
        {
            "tenant" => a with { TargetTenantId = "tenant-b" },
            "logical" => a with { LogicalCommandId = "logical-b" },
            "key" => a with { SigningKeyVersion = "key-b" },
            "digest" => a with { CanonicalAndTagDigest = new string('b', 64) },
            _ => throw new ArgumentOutOfRangeException(nameof(changedField)),
        };

        var result = await ProcessHistoryAsync(a, changed, history);

        AssertReplayedRegistration(history, result, a, isRetry: true, expectedRejectionReason: "ReplayConflict");
    }

    /// <summary>Pairs foreign or invalid snapshot-only records with matching and different-target retries.</summary>
    public static MatrixTheoryData<string, bool> ProcessorInvalidSnapshotCases => new(
        ["issuer-case", "nonce-case", "short-digest", "short-retention"], [false, true]);

    /// <summary>Foreign or invalid snapshots without later events reject as InvalidRegistration before comparing retry facts.</summary>
    [Theory]
    [MemberData(nameof(ProcessorInvalidSnapshotCases))]
    public async Task ProcessorRejectsInvalidOrForeignSnapshotAloneAsync(string snapshotDefect, bool differentTarget)
    {
        var (a, recorded, _) = await RegisterOriginalAsync();
        var storedBase = recorded.Registration.ShouldNotBeNull();
        var corrupt = snapshotDefect switch
        {
            "issuer-case" => storedBase with { Issuer = "Issuer-a" },
            "nonce-case" => storedBase with { DeliveryNonce = "Nonce-a" },
            "short-digest" => storedBase with { CanonicalAndTagDigest = new string('a', 63) },
            "short-retention" => storedBase with { RetainUntil = storedBase.RetainUntil.AddTicks(-1) },
            _ => throw new ArgumentOutOfRangeException(nameof(snapshotDefect)),
        };
        var history = ProcessorHistory(a, Restore(corrupt));
        var retry = differentTarget ? a with { TargetTenantId = "tenant-b" } : a;

        var result = await ProcessHistoryAsync(a, retry, history);

        AssertReplayedRegistration(history, result, corrupt, isRetry: true, expectedRejectionReason: "InvalidRegistration");
    }

    /// <summary>Pairs empty-stream and post-snapshot positions with both missing-registration JSON payloads.</summary>
    public static MatrixTheoryData<bool, string> ProcessorMissingRegistrationCases => new(
        [false, true], ["{}", """{"Registration":null}"""]);

    /// <summary>A first-seen event lacking a registration stops processor recovery at sequence 1 or after snapshot A.</summary>
    [Theory]
    [MemberData(nameof(ProcessorMissingRegistrationCases))]
    public async Task ProcessorStopsOnMissingFirstSeenRegistrationAsync(bool afterSnapshot, string payloadJson)
    {
        var (a, _, snapshotAtOne) = await RegisterOriginalAsync();
        var history = ProcessorHistoryFromRawPayloads(
            a,
            afterSnapshot ? snapshotAtOne : null,
            Encoding.UTF8.GetBytes(payloadJson));

        DomainResult? unexpectedResult = null;
        var error = await Record.ExceptionAsync(async () => unexpectedResult = await ProcessHistoryAsync(a, a, history));

        unexpectedResult.ShouldBeNull();
        AssertRecoveryStop(error, MissingRegistrationMessage);
    }

    /// <summary>A malformed non-null first-seen event at sequence 1 stops processor recovery before command dispatch.</summary>
    [Fact]
    public async Task ProcessorStopsOnMalformedFirstSeenEventAtSequenceOneAsync()
    {
        var a = Original();
        var malformed = new TrustedEnvelopeFirstSeen(a with { CanonicalAndTagDigest = new string('a', 63) });
        var history = ProcessorHistory(a, null, malformed);

        DomainResult? unexpectedResult = null;
        var error = await Record.ExceptionAsync(async () => unexpectedResult = await ProcessHistoryAsync(a, a, history));

        unexpectedResult.ShouldBeNull();
        AssertRecoveryStop(error, MalformedRegistrationMessage);
    }

    /// <summary>A conflicting later first-seen event after snapshot A stops processor recovery without returning a result.</summary>
    [Theory]
    [InlineData("tenant")]
    [InlineData("short-digest")]
    [InlineData("both-times-tick")]
    [InlineData("first-offset")]
    [InlineData("retention-offset")]
    public async Task ProcessorStopsOnConflictingFirstSeenEventAfterSnapshotAsync(string conflictKind)
    {
        var (a, _, snapshotAtOne) = await RegisterOriginalAsync();
        var conflicting = conflictKind switch
        {
            "tenant" => a with { TargetTenantId = "tenant-b" },
            "short-digest" => a with { CanonicalAndTagDigest = new string('a', 63) },
            "both-times-tick" => a with
            {
                FirstSeenAt = a.FirstSeenAt.AddTicks(1),
                RetainUntil = a.RetainUntil.AddTicks(1),
            },
            "first-offset" => a with { FirstSeenAt = a.FirstSeenAt.ToOffset(TimeSpan.FromHours(1)) },
            "retention-offset" => a with { RetainUntil = a.RetainUntil.ToOffset(TimeSpan.FromHours(-1)) },
            _ => throw new ArgumentOutOfRangeException(nameof(conflictKind)),
        };
        var history = ProcessorHistory(a, snapshotAtOne, new TrustedEnvelopeFirstSeen(conflicting));

        DomainResult? unexpectedResult = null;
        var error = await Record.ExceptionAsync(async () => unexpectedResult = await ProcessHistoryAsync(a, a, history));

        unexpectedResult.ShouldBeNull();
        AssertRecoveryStop(error, HistoryConflictMessage);
    }

    /// <summary>First use records the command once for both absent and empty state.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FirstRegistrationRecordsOriginalCommand(bool emptySnapshot)
    {
        var command = Original();
        var state = emptySnapshot ? Restore(null) : null;
        var result = TrustedEnvelopeReplayAggregate.Handle(command, state, Envelope(command));

        var recorded = result.Events.Single().ShouldBeOfType<TrustedEnvelopeFirstSeen>();
        state ??= new TrustedEnvelopeReplayState();
        state.Registration.ShouldBeNull();
        state.Apply(recorded);
        JsonSerializer.Serialize(state.Registration).ShouldBe(JsonSerializer.Serialize(command));
    }

    /// <summary>Replaying a null-registration first-seen event stops on empty state without mutating it.</summary>
    [Theory]
    [InlineData("new", "{}")]
    [InlineData("new", "{\"Registration\":null}")]
    [InlineData("new", "direct")]
    [InlineData("{}", "{}")]
    [InlineData("{}", "{\"Registration\":null}")]
    [InlineData("{}", "direct")]
    [InlineData("{\"Registration\":null}", "{}")]
    [InlineData("{\"Registration\":null}", "{\"Registration\":null}")]
    [InlineData("{\"Registration\":null}", "direct")]
    public void NullFirstSeenRegistrationStopsReplayOnEmptyState(string stateKind, string eventKind)
    {
        var state = CreateState(stateKind);
        string before = JsonSerializer.Serialize(state);

        _ = AssertMissingRegistration(state, before, CreateNullRegistrationEvent(eventKind));

        state.Registration.ShouldBeNull();
    }

    /// <summary>Replaying a null-registration first-seen event stops on populated state with the same fixed message.</summary>
    [Theory]
    [InlineData("original", "{}")]
    [InlineData("original", "{\"Registration\":null}")]
    [InlineData("original", "direct")]
    [InlineData("alternate", "{}")]
    [InlineData("alternate", "{\"Registration\":null}")]
    [InlineData("alternate", "direct")]
    [InlineData("corrupt-non-utc", "{}")]
    [InlineData("corrupt-non-utc", "{\"Registration\":null}")]
    [InlineData("corrupt-non-utc", "direct")]
    public void NullFirstSeenRegistrationStopsReplayOnPopulatedState(string snapshotKind, string eventKind)
    {
        var original = Original();
        var registration = snapshotKind switch
        {
            "original" => original,
            "alternate" => new RegisterTrustedEnvelopeFirstSeen(
                "issuer-z",
                "nonce-z",
                "tenant-z",
                "logical-z",
                "key-z",
                new string('f', 64),
                original.FirstSeenAt.AddDays(1),
                original.FirstSeenAt.AddDays(1).AddSeconds(604800)),
            "corrupt-non-utc" => original with
            {
                FirstSeenAt = original.FirstSeenAt.ToOffset(TimeSpan.FromHours(1)),
                RetainUntil = original.RetainUntil.ToOffset(TimeSpan.FromHours(-1)),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(snapshotKind)),
        };
        var state = Restore(registration);
        var beforeRegistration = state.Registration.ShouldNotBeNull();
        JsonSerializer.Serialize(beforeRegistration).ShouldBe(JsonSerializer.Serialize(registration));
        string before = JsonSerializer.Serialize(state);

        var error = AssertMissingRegistration(state, before, CreateNullRegistrationEvent(eventKind));

        state.Registration.ShouldBeSameAs(beforeRegistration);
        error.Message.ShouldNotContain(registration.Issuer);
        error.Message.ShouldNotContain(registration.DeliveryNonce);
        error.Message.ShouldNotContain(registration.TargetTenantId);
        error.Message.ShouldNotContain(registration.LogicalCommandId);
        error.Message.ShouldNotContain(registration.SigningKeyVersion);
        error.Message.ShouldNotContain(registration.CanonicalAndTagDigest);
        if (snapshotKind == "corrupt-non-utc")
        {
            AssertRejectionPreservesState(original, state, "InvalidRegistration", Envelope(original));
        }
    }

    /// <summary>Null first-seen event throws ArgumentNullException and rejection replay preserves state.</summary>
    [Theory]
    [InlineData("new")]
    [InlineData("{}")]
    [InlineData("{\"Registration\":null}")]
    [InlineData("populated")]
    public void NullFirstSeenEventAndRejectionReplayPreserveState(string stateKind)
    {
        var state = stateKind == "populated" ? Restore(Original()) : CreateState(stateKind);
        string before = JsonSerializer.Serialize(state);
        var beforeRegistration = state.Registration;

        Record.Exception(() => state.Apply((TrustedEnvelopeFirstSeen)null!)).ShouldBeOfType<ArgumentNullException>();
        JsonSerializer.Serialize(state).ShouldBe(before);
        state.Registration.ShouldBeSameAs(beforeRegistration);

        state.Apply(new TrustedEnvelopeReplayRejected("InvalidRegistration"));
        JsonSerializer.Serialize(state).ShouldBe(before);
        state.Registration.ShouldBeSameAs(beforeRegistration);

        state.Apply(new TrustedEnvelopeReplayRejected("ReplayConflict"));
        JsonSerializer.Serialize(state).ShouldBe(before);
        state.Registration.ShouldBeSameAs(beforeRegistration);
    }

    /// <summary>An independently deserialized first-seen event is an exact duplicate after recovery.</summary>
    [Theory]
    [InlineData('a', 'f')]
    [InlineData('A', 'F')]
    [InlineData('a', 'F')]
    public void ExactFirstSeenEventPreservesRestoredState(char start, char end)
    {
        var original = Original() with { Issuer = " issuer-a ", CanonicalAndTagDigest = "0123456789" + new string(start, 53) + end };
        string json = JsonSerializer.Serialize(new TrustedEnvelopeFirstSeen(original));
        var recorded = JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(json).ShouldNotBeNull();
        JsonSerializer.Serialize(recorded.Registration).ShouldBe(JsonSerializer.Serialize(original));
        string snapshot = FirstSeenSnapshot(recorded);
        AssertExactDuplicate(snapshot, json);
    }

    private static void AssertExactDuplicate(string snapshot, string json)
    {
        var restored = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(snapshot).ShouldNotBeNull();
        var original = restored.Registration.ShouldNotBeNull();
        var duplicate = JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(json).ShouldNotBeNull();
        duplicate.Registration.ShouldNotBeSameAs(original);

        restored.Apply(duplicate);

        JsonSerializer.Serialize(restored).ShouldBe(snapshot);
        restored.Registration.ShouldBeSameAs(original);
    }

    /// <summary>Offset changes conflict in recorded history but remain irrelevant to command retries.</summary>
    [Theory]
    [InlineData(60, 0)]
    [InlineData(0, -60)]
    [InlineData(60, -60)]
    [InlineData(-60, 60)]
    [InlineData(30, 0)]
    [InlineData(0, -30)]
    [InlineData(30, -30)]
    public void ChangedEventOffsetsPreserveOriginalEvidenceForRetries(int firstMinutes, int retentionMinutes)
    {
        var original = Original();
        var changed = original with
        {
            FirstSeenAt = original.FirstSeenAt.ToOffset(TimeSpan.FromMinutes(firstMinutes)),
            RetainUntil = original.RetainUntil.ToOffset(TimeSpan.FromMinutes(retentionMinutes)),
        };
        string snapshot = FirstSeenSnapshot(new TrustedEnvelopeFirstSeen(original));
        var preserved = AssertHistoryConflict(snapshot, changed);
        AssertRetriesAfterConflict(preserved, changed);
    }

    /// <summary>Replaying a UTC event over a corrupt non-UTC snapshot conflicts without repairing the snapshot.</summary>
    [Theory]
    [InlineData(60, 0)]
    [InlineData(0, -60)]
    [InlineData(60, -60)]
    public void UtcEventDoesNotRepairCorruptNonUtcSnapshot(int firstMinutes, int retentionMinutes)
    {
        var original = Original();
        var corrupt = original with
        {
            FirstSeenAt = original.FirstSeenAt.ToOffset(TimeSpan.FromMinutes(firstMinutes)),
            RetainUntil = original.RetainUntil.ToOffset(TimeSpan.FromMinutes(retentionMinutes)),
        };
        string corruptSnapshot = JsonSerializer.Serialize(Restore(corrupt));
        AssertExactDuplicate(corruptSnapshot, JsonSerializer.Serialize(new TrustedEnvelopeFirstSeen(corrupt)));
        string preserved = AssertHistoryConflict(corruptSnapshot, original);

        var restored = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(preserved).ShouldNotBeNull();
        AssertRejectionPreservesState(original, restored, "InvalidRegistration", Envelope(original));
    }

    /// <summary>Changes to any authenticated field or instant conflict even with a valid retention interval.</summary>
    [Theory]
    [InlineData("issuer")]
    [InlineData("nonce")]
    [InlineData("tenant")]
    [InlineData("logical")]
    [InlineData("key")]
    [InlineData("digest")]
    [InlineData("malformed-digest")]
    [InlineData("digest-case")]
    [InlineData("first-tick")]
    [InlineData("retention-tick")]
    [InlineData("both-ticks")]
    public void ChangedFirstSeenFactsCannotReplaceRecordedHistory(string mutation)
    {
        var original = Original();
        string snapshot = FirstSeenSnapshot(new TrustedEnvelopeFirstSeen(original));
        var changed = mutation switch
        {
            "issuer" => original with { Issuer = "Issuer-a" },
            "nonce" => original with { DeliveryNonce = "Nonce-a" },
            "tenant" => original with { TargetTenantId = "tenant-b" },
            "logical" => original with { LogicalCommandId = "logical-b" },
            "key" => original with { SigningKeyVersion = "key-b" },
            "digest" => original with { CanonicalAndTagDigest = new string('b', 64) },
            "malformed-digest" => original with { CanonicalAndTagDigest = "short" },
            "digest-case" => original with { CanonicalAndTagDigest = new string('A', 64) },
            "first-tick" => original with { FirstSeenAt = original.FirstSeenAt.AddTicks(1) },
            "retention-tick" => original with { RetainUntil = original.RetainUntil.AddTicks(1) },
            "both-ticks" => original with { FirstSeenAt = original.FirstSeenAt.AddTicks(1), RetainUntil = original.RetainUntil.AddTicks(1) },
            _ => throw new ArgumentOutOfRangeException(nameof(mutation)),
        };

        var preserved = AssertHistoryConflict(snapshot, changed);
        AssertRetriesAfterConflict(preserved, original);
    }

    /// <summary>Foreign stream identities and malformed authenticated fields invalidate recovered state.</summary>
    [Theory]
    [InlineData("issuer")]
    [InlineData("issuer-case")]
    [InlineData("nonce")]
    [InlineData("nonce-case")]
    [InlineData("tenant")]
    [InlineData("logical")]
    [InlineData("key")]
    [InlineData("short-digest")]
    [InlineData("long-digest")]
    [InlineData("unicode-digit")]
    [InlineData("non-hex")]
    [InlineData("null-digest")]
    public void InvalidRecoveredFieldsRejectReplay(string defect)
    {
        var command = Original();
        var recovered = WithInvalidField(command, defect);

        AssertRejectionPreservesState(command, Restore(recovered), "InvalidRegistration");
    }

    private static RegisterTrustedEnvelopeFirstSeen WithInvalidField(RegisterTrustedEnvelopeFirstSeen command, string defect)
        => defect switch
        {
            "issuer" => command with { Issuer = "issuer-b" },
            "issuer-case" => command with { Issuer = "Issuer-a" },
            "nonce" => command with { DeliveryNonce = "nonce-b" },
            "nonce-case" => command with { DeliveryNonce = "Nonce-a" },
            "tenant" => command with { TargetTenantId = " " },
            "logical" => command with { LogicalCommandId = " " },
            "key" => command with { SigningKeyVersion = " " },
            "short-digest" => command with { CanonicalAndTagDigest = new string('a', 63) },
            "long-digest" => command with { CanonicalAndTagDigest = new string('a', 65) },
            "unicode-digit" => command with { CanonicalAndTagDigest = new string('a', 63) + "\u0661" },
            "non-hex" => command with { CanonicalAndTagDigest = 'g' + new string('a', 63) },
            "null-digest" => command with { CanonicalAndTagDigest = null! },
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };

    /// <summary>Malformed command fields fail validation on first use and retry.</summary>
    [Fact]
    public void InvalidIncomingFieldsCannotRegisterOrConflict()
    {
        var original = Original();
        var envelope = Envelope(original);
        foreach (var invalid in new[]
        {
            original with { Issuer = null! },
            original with { Issuer = "" },
            original with { Issuer = " " },
            original with { DeliveryNonce = null! },
            original with { DeliveryNonce = "" },
            original with { DeliveryNonce = " " },
            original with { TargetTenantId = " " },
            original with { LogicalCommandId = " " },
            original with { SigningKeyVersion = " " },
            original with { CanonicalAndTagDigest = "short" },
        })
        {
            AssertRejectionPreservesState(invalid, Restore(null), "InvalidRegistration", envelope);
            AssertRejectionPreservesState(invalid, Restore(original), "InvalidRegistration", envelope);
        }
    }

    /// <summary>Invalid stored bounds take precedence over both exact replay and conflict.</summary>
    [Theory]
    [InlineData("default-first", false)]
    [InlineData("default-first", true)]
    [InlineData("default-end", false)]
    [InlineData("default-end", true)]
    [InlineData("offset-first", false)]
    [InlineData("offset-first", true)]
    [InlineData("offset-end", false)]
    [InlineData("offset-end", true)]
    [InlineData("short", false)]
    [InlineData("short", true)]
    [InlineData("long", false)]
    [InlineData("long", true)]
    public void InvalidRecoveredRetentionRejectsReplay(string defect, bool changed)
    {
        var command = Original();
        var recovered = WithInvalidRetention(command, defect);
        var retry = changed ? command with { TargetTenantId = "tenant-b" } : command;
        AssertRejectionPreservesState(retry, Restore(recovered), "InvalidRegistration");
    }

    private static RegisterTrustedEnvelopeFirstSeen WithInvalidRetention(RegisterTrustedEnvelopeFirstSeen command, string defect)
        => defect switch
        {
            "default-first" => command with { FirstSeenAt = default, RetainUntil = DateTimeOffset.MinValue.AddDays(7) },
            "default-end" => command with { RetainUntil = default },
            "offset-first" => command with { FirstSeenAt = command.FirstSeenAt.ToOffset(TimeSpan.FromHours(1)) },
            "offset-end" => command with { RetainUntil = command.RetainUntil.ToOffset(TimeSpan.FromHours(1)) },
            "offset-both" => command with
            {
                FirstSeenAt = command.FirstSeenAt.ToOffset(TimeSpan.FromHours(-1)),
                RetainUntil = command.RetainUntil.ToOffset(TimeSpan.FromHours(-1)),
            },
            "short" => command with { RetainUntil = command.RetainUntil.AddTicks(-1) },
            "long" => command with { RetainUntil = command.RetainUntil.AddTicks(1) },
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };

    /// <summary>Verifies that exact later replay retains original first seen and retention after snapshot.</summary>
    [Fact]
    public void ExactLaterReplayRetainsOriginalFirstSeenAndRetentionAfterSnapshot()
    {
        var command = Original() with { CanonicalAndTagDigest = new string('A', 64) };
        var state = new TrustedEnvelopeReplayState();
        state.Apply(TrustedEnvelopeReplayAggregate.Handle(command, null, Envelope(command)).Events.Single().ShouldBeOfType<TrustedEnvelopeFirstSeen>());
        var restored = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(JsonSerializer.Serialize(state)).ShouldNotBeNull();
        var later = command with { FirstSeenAt = command.FirstSeenAt.AddHours(1), RetainUntil = command.RetainUntil.AddHours(1) };
        TrustedEnvelopeReplayAggregate.Handle(later, restored, Envelope(command)).IsNoOp.ShouldBeTrue();
        restored.Registration.ShouldBe(command);
    }

    /// <summary>Verifies that a later exact delivery never compares or revalidates verifier-local time.</summary>
    [Theory]
    [InlineData("default")]
    [InlineData("non-utc")]
    [InlineData("changed-retention")]
    public void ExactLaterReplayIgnoresVerifierLocalTimeAndKeepsOriginalFacts(string time)
    {
        var command = Original();
        var state = Restore(command);
        var later = time switch
        {
            "default" => command with { FirstSeenAt = default, RetainUntil = default },
            "non-utc" => command with
            {
                FirstSeenAt = command.FirstSeenAt.ToOffset(TimeSpan.FromHours(2)),
                RetainUntil = command.RetainUntil.ToOffset(TimeSpan.FromHours(2)),
            },
            _ => command with { RetainUntil = command.RetainUntil.AddSeconds(1) },
        };

        string before = JsonSerializer.Serialize(state);
        var replay = TrustedEnvelopeReplayAggregate.Handle(later, state, Envelope(command));
        replay.IsNoOp.ShouldBeTrue();
        replay.Events.ShouldBeEmpty();
        JsonSerializer.Serialize(state).ShouldBe(before);
        TrustedEnvelopeReplayAggregate.Handle(later, null, Envelope(command)).IsRejection.ShouldBeTrue();
        state.Registration.ShouldBe(command);
    }

    /// <summary>Verifies that reused nonce with any changed authenticated field rejects and preserves state.</summary>
    [Theory]
    [InlineData("tenant-b", "logical-a", "key-a", "a")]
    [InlineData("tenant-a", "logical-b", "key-a", "a")]
    [InlineData("tenant-a", "logical-a", "key-b", "a")]
    [InlineData("tenant-a", "logical-a", "key-a", "b")]
    public void ReusedNonceWithAnyChangedAuthenticatedFieldRejectsAndPreservesState(string tenant, string logical, string key, string digest)
    {
        ArgumentNullException.ThrowIfNull(digest);
        var original = Original();
        var changed = original with { TargetTenantId = tenant, LogicalCommandId = logical, SigningKeyVersion = key, CanonicalAndTagDigest = new string(digest[0], 64) };
        AssertRejectionPreservesState(changed, Restore(original), "ReplayConflict");
        AssertRejectionPreservesState(changed with { FirstSeenAt = default, RetainUntil = default }, Restore(original), "ReplayConflict");
    }

    /// <summary>Verifies that replay is issuer wide and cannot be registered in a target tenant.</summary>
    [Fact]
    public void ReplayIsIssuerWideAndCannotBeRegisteredInATargetTenant()
    {
        var command = Original();
        TrustedEnvelopeReplayAggregate.Handle(command, null, Envelope(command) with { TenantId = "tenant-a" }).IsRejection.ShouldBeTrue();
        var envelope = Envelope(command);
        AssertRejectionPreservesState(command, Restore(command), "InvalidRegistration", envelope with { TenantId = "tenant-a" });
        AssertRejectionPreservesState(command, Restore(command), "InvalidRegistration", envelope with { Domain = "other" });
        AssertRejectionPreservesState(command, Restore(command), "InvalidRegistration", envelope with { AggregateId = "other" });
        TrustedEnvelopeReplayIdentity.Create("issuer-a", "nonce-a").ShouldNotBe(TrustedEnvelopeReplayIdentity.Create("issuer-b", "nonce-a"));
    }

    private static string FirstSeenSnapshot(TrustedEnvelopeFirstSeen recorded)
    {
        var state = new TrustedEnvelopeReplayState();
        state.Apply(recorded);
        JsonSerializer.Serialize(state.Registration).ShouldBe(JsonSerializer.Serialize(recorded.Registration));
        return JsonSerializer.Serialize(state);
    }

    private static string AssertHistoryConflict(string snapshot, RegisterTrustedEnvelopeFirstSeen changed)
    {
        var state = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(snapshot).ShouldNotBeNull();
        var before = state.Registration;
        var replayed = JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(
            JsonSerializer.Serialize(new TrustedEnvelopeFirstSeen(changed))).ShouldNotBeNull();
        var error = Record.Exception(() => state.Apply(replayed));

        string preserved = JsonSerializer.Serialize(state);
        preserved.ShouldBe(snapshot);
        state.Registration.ShouldBeSameAs(before);
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe(HistoryConflictMessage);
        return preserved;
    }

    private static void AssertRetriesAfterConflict(string snapshot, RegisterTrustedEnvelopeFirstSeen matching)
    {
        var restored = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(snapshot).ShouldNotBeNull();
        var envelope = Envelope(matching);
        var retry = TrustedEnvelopeReplayAggregate.Handle(matching, restored, envelope);
        retry.IsNoOp.ShouldBeTrue();
        retry.Events.ShouldBeEmpty();
        JsonSerializer.Serialize(restored).ShouldBe(snapshot);
        AssertRejectionPreservesState(matching with { TargetTenantId = "tenant-b" }, restored, "ReplayConflict", envelope);
    }

    private static TrustedEnvelopeReplayState CreateState(string stateKind)
        => stateKind == "new"
            ? new TrustedEnvelopeReplayState()
            : JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(stateKind).ShouldNotBeNull();

    private static TrustedEnvelopeFirstSeen CreateNullRegistrationEvent(string eventKind)
    {
        var malformed = eventKind == "direct"
            ? new TrustedEnvelopeFirstSeen(null!)
            : JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(eventKind).ShouldNotBeNull();
        malformed.Registration.ShouldBeNull();
        return malformed;
    }

    private static InvalidOperationException AssertMissingRegistration(
        TrustedEnvelopeReplayState state,
        string expectedJson,
        TrustedEnvelopeFirstSeen malformed)
    {
        var error = Record.Exception(() => state.Apply(malformed)).ShouldBeOfType<InvalidOperationException>();
        error.Message.ShouldBe(MissingRegistrationMessage);
        error.Message.ShouldNotBe(HistoryConflictMessage);
        JsonSerializer.Serialize(state).ShouldBe(expectedJson);
        return error;
    }

    private static TrustedEnvelopeReplayState Restore(RegisterTrustedEnvelopeFirstSeen? registration)
        => JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(JsonSerializer.Serialize(new { Registration = registration })).ShouldNotBeNull();

    private static void AssertRejectionPreservesState(RegisterTrustedEnvelopeFirstSeen command, TrustedEnvelopeReplayState state, string reason,
        CommandEnvelope? envelope = null)
    {
        string before = JsonSerializer.Serialize(state);
        var result = TrustedEnvelopeReplayAggregate.Handle(command, state, envelope ?? Envelope(command));

        JsonSerializer.Serialize(state).ShouldBe(before);
        result.IsRejection.ShouldBeTrue();
        var rejected = result.Events.Single().ShouldBeOfType<TrustedEnvelopeReplayRejected>();
        rejected.Reason.ShouldBe(reason);
        var replayed = JsonSerializer.Deserialize<TrustedEnvelopeReplayRejected>(JsonSerializer.Serialize(rejected)).ShouldNotBeNull();
        replayed.Reason.ShouldBe(reason);
        state.Apply(replayed);
        JsonSerializer.Serialize(state).ShouldBe(before);
    }

    private static async Task<(RegisterTrustedEnvelopeFirstSeen OriginalCommand, TrustedEnvelopeFirstSeen RecordedEvent, TrustedEnvelopeReplayState SnapshotAtOne)>
        RegisterOriginalAsync()
    {
        var a = Original();
        var empty = new DomainServiceCurrentState(null, [], 0, 0);
        var result = await ProcessHistoryAsync(a, a, empty);
        result.IsSuccess.ShouldBeTrue();
        var recorded = result.Events.Single().ShouldBeOfType<TrustedEnvelopeFirstSeen>();
        var snapshotState = new TrustedEnvelopeReplayState();
        snapshotState.Apply(RoundTrip(recorded));
        AssertExactRegistration(snapshotState.Registration, a);
        return (a, recorded, snapshotState);
    }

    private static DomainServiceCurrentState ValidRecoveryHistory(
        RegisterTrustedEnvelopeFirstSeen a,
        TrustedEnvelopeFirstSeen recorded,
        TrustedEnvelopeReplayState snapshotAtOne,
        string historyKind)
        => historyKind switch
        {
            "events-only" => ProcessorHistory(a, null, recorded),
            "snapshot-only" => ProcessorHistory(a, snapshotAtOne),
            "snapshot-plus-duplicate" => ProcessorHistory(a, snapshotAtOne, RoundTrip(recorded)),
            _ => throw new ArgumentOutOfRangeException(nameof(historyKind)),
        };

    private static DomainServiceCurrentState ProcessorHistory(
        RegisterTrustedEnvelopeFirstSeen streamOriginal,
        TrustedEnvelopeReplayState? snapshot,
        params TrustedEnvelopeFirstSeen[] tail)
        => ProcessorHistoryFromRawPayloads(
            streamOriginal,
            snapshot,
            [.. tail.Select(item => JsonSerializer.SerializeToUtf8Bytes(item))]);

    private static DomainServiceCurrentState ProcessorHistoryFromRawPayloads(
        RegisterTrustedEnvelopeFirstSeen streamOriginal,
        TrustedEnvelopeReplayState? snapshot,
        params byte[][] tailPayloads)
    {
        int snapshotSequence = snapshot is null ? 0 : 1;
        var stream = Envelope(streamOriginal);
        var events = new EventEnvelope[tailPayloads.Length];
        for (int i = 0; i < tailPayloads.Length; i++)
        {
            int sequence = snapshotSequence + i + 1;
            var metadata = new EventMetadata(
                $"first-seen-{sequence}",
                stream.AggregateId,
                nameof(TrustedEnvelopeReplayAggregate),
                stream.TenantId,
                stream.Domain,
                sequence,
                sequence,
                streamOriginal.FirstSeenAt.AddMinutes(sequence - 1),
                stream.CorrelationId,
                stream.MessageId,
                stream.UserId,
                "1.0",
                typeof(TrustedEnvelopeFirstSeen).FullName!,
                1,
                "json");
            events[i] = new EventEnvelope(metadata, tailPayloads[i], null);
        }

        return new DomainServiceCurrentState(
            snapshot is null ? null : JsonSerializer.SerializeToElement(snapshot),
            events,
            snapshotSequence,
            snapshotSequence + events.Length);
    }

    private static async Task<DomainResult> ProcessHistoryAsync(
        RegisterTrustedEnvelopeFirstSeen streamOriginal,
        RegisterTrustedEnvelopeFirstSeen command,
        DomainServiceCurrentState history)
    {
        var envelope = Envelope(streamOriginal) with { Payload = JsonSerializer.SerializeToUtf8Bytes(command) };
        byte[]? snapshotBefore = history.SnapshotState is JsonElement beforeSnapshot
            ? Encoding.UTF8.GetBytes(beforeSnapshot.GetRawText())
            : null;
        byte[][] payloadsBefore = [.. history.Events.Select(item => item.Payload.ToArray())];
        byte[] commandPayloadBefore = envelope.Payload.ToArray();
        try
        {
            return await new TrustedEnvelopeReplayAggregate().ProcessAsync(envelope, history);
        }
        finally
        {
            byte[]? snapshotAfter = history.SnapshotState is JsonElement afterSnapshot
                ? Encoding.UTF8.GetBytes(afterSnapshot.GetRawText())
                : null;
            snapshotAfter.ShouldBe(snapshotBefore);
            history.Events.Count.ShouldBe(payloadsBefore.Length);
            for (int i = 0; i < payloadsBefore.Length; i++)
            {
                history.Events[i].Payload.ShouldBe(payloadsBefore[i]);
            }

            envelope.Payload.ShouldBe(commandPayloadBefore);
        }
    }

    private static void AssertReplayedRegistration(
        DomainServiceCurrentState history,
        DomainResult result,
        RegisterTrustedEnvelopeFirstSeen expectedRegistration,
        bool isRetry,
        string? expectedRejectionReason = null)
    {
        var state = history.SnapshotState is JsonElement snapshot
            ? JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(snapshot.GetRawText()).ShouldNotBeNull()
            : new TrustedEnvelopeReplayState();
        foreach (var item in history.Events)
        {
            state.Apply(JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(item.Payload).ShouldNotBeNull());
        }

        string? beforeStateJson = isRetry ? JsonSerializer.Serialize(state) : null;
        string? beforeRegistrationJson = isRetry ? JsonSerializer.Serialize(state.Registration) : null;
        if (isRetry)
        {
            AssertExactRegistration(state.Registration, expectedRegistration);
        }

        if (expectedRejectionReason is not null)
        {
            result.IsRejection.ShouldBeTrue();
            result.Events.Count.ShouldBe(1);
        }

        foreach (var item in result.Events)
        {
            if (isRetry)
            {
                item.ShouldNotBeOfType<TrustedEnvelopeFirstSeen>();
            }

            if (item is TrustedEnvelopeFirstSeen recorded)
            {
                state.Apply(RoundTrip(recorded));
            }
            else
            {
                var rejected = RoundTrip(item.ShouldBeOfType<TrustedEnvelopeReplayRejected>());
                if (expectedRejectionReason is not null)
                {
                    rejected.Reason.ShouldBe(expectedRejectionReason);
                }

                state.Apply(rejected);
            }
        }

        AssertExactRegistration(state.Registration, expectedRegistration);
        if (isRetry)
        {
            JsonSerializer.Serialize(state).ShouldBe(beforeStateJson);
            JsonSerializer.Serialize(state.Registration).ShouldBe(beforeRegistrationJson);
        }
    }

    private static void AssertExactRegistration(
        RegisterTrustedEnvelopeFirstSeen? actual,
        RegisterTrustedEnvelopeFirstSeen expected)
    {
        var registration = actual.ShouldNotBeNull();
        JsonSerializer.Serialize(registration).ShouldBe(JsonSerializer.Serialize(expected));
        registration.FirstSeenAt.Offset.ShouldBe(expected.FirstSeenAt.Offset);
        registration.RetainUntil.Offset.ShouldBe(expected.RetainUntil.Offset);
        registration.FirstSeenAt.ShouldBe(expected.FirstSeenAt);
        registration.RetainUntil.ShouldBe(expected.RetainUntil);
        registration.ShouldBe(expected);
    }

    private static void AssertRecoveryStop(Exception? error, string expectedMessage)
    {
        error.ShouldNotBeNull();
        Exception underlying = error is TargetInvocationException wrapped
            ? wrapped.InnerException.ShouldNotBeNull()
            : error;
        var invalidOperation = underlying.ShouldBeOfType<InvalidOperationException>();
        invalidOperation.InnerException.ShouldBeNull();
        invalidOperation.Message.ShouldBe(expectedMessage);
        error.GetBaseException().ShouldBeSameAs(invalidOperation);
    }

    private static T RoundTrip<T>(T value)
        where T : class
        => JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(value)).ShouldNotBeNull();

    private static RegisterTrustedEnvelopeFirstSeen Original()
    {
        var first = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.Zero);
        return new("issuer-a", "nonce-a", "tenant-a", "logical-a", "key-a", new string('a', 64), first, first.AddSeconds(604800));
    }

    private static CommandEnvelope Envelope(RegisterTrustedEnvelopeFirstSeen command)
        => new("receipt", "system", TrustedEnvelopeReplayIdentity.Domain,
            TrustedEnvelopeReplayIdentity.Create(command.Issuer, command.DeliveryNonce), nameof(RegisterTrustedEnvelopeFirstSeen),
            [], "correlation", null, "private-registrar", null);
}
