using System.Text.Json;
using Hexalith.Agents.Contracts.TrustedEnvelopeReplay;
using Hexalith.Agents.TrustedEnvelopeReplay;
using Hexalith.EventStore.Contracts.Commands;
using Shouldly;

namespace Hexalith.Agents.Tests;

/// <summary>Pure local replay folds and serialized end-state; no private host or live seam is exercised.</summary>
public sealed class TrustedEnvelopeReplayTests
{
    private const string MissingRegistrationMessage = "First-seen replay event registration is missing.";
    private const string HistoryConflictMessage = "Replay history conflicts with the original registration.";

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
        string before = JsonSerializer.Serialize(state);
        var beforeRegistration = state.Registration;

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
        state.Apply(new TrustedEnvelopeReplayRejected("ReplayConflict"));
        JsonSerializer.Serialize(state).ShouldBe(before);
        state.Registration.ShouldBeSameAs(beforeRegistration);
    }

    /// <summary>An independently deserialized first-seen event is an exact duplicate after recovery.</summary>
    [Fact]
    public void ExactFirstSeenEventPreservesRestoredState()
    {
        var recorded = new TrustedEnvelopeFirstSeen(Original());
        string snapshot = FirstSeenSnapshot(recorded);
        var restored = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(snapshot).ShouldNotBeNull();
        var original = restored.Registration;
        var duplicate = JsonSerializer.Deserialize<TrustedEnvelopeFirstSeen>(JsonSerializer.Serialize(recorded)).ShouldNotBeNull();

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

        var restored = JsonSerializer.Deserialize<TrustedEnvelopeReplayState>(preserved).ShouldNotBeNull();
        var envelope = Envelope(original);
        var retry = TrustedEnvelopeReplayAggregate.Handle(changed, restored, envelope);
        retry.IsNoOp.ShouldBeTrue();
        retry.Events.ShouldBeEmpty();
        JsonSerializer.Serialize(restored).ShouldBe(snapshot);
        AssertRejectionPreservesState(changed with { TargetTenantId = "tenant-b" }, restored, "ReplayConflict", envelope);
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
            "digest-case" => original with { CanonicalAndTagDigest = new string('A', 64) },
            "first-tick" => original with { FirstSeenAt = original.FirstSeenAt.AddTicks(1) },
            "retention-tick" => original with { RetainUntil = original.RetainUntil.AddTicks(1) },
            "both-ticks" => original with { FirstSeenAt = original.FirstSeenAt.AddTicks(1), RetainUntil = original.RetainUntil.AddTicks(1) },
            _ => throw new ArgumentOutOfRangeException(nameof(mutation)),
        };

        AssertHistoryConflict(snapshot, changed);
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
        var recovered = defect switch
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
            "non-hex" => command with { CanonicalAndTagDigest = new string('g', 64) },
            "null-digest" => command with { CanonicalAndTagDigest = null! },
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };

        AssertRejectionPreservesState(command, Restore(recovered), "InvalidRegistration");
    }

    /// <summary>Malformed command fields fail validation on first use and retry.</summary>
    [Fact]
    public void InvalidIncomingFieldsCannotRegisterOrConflict()
    {
        var original = Original();
        foreach (var invalid in new[]
        {
            original with { TargetTenantId = " " },
            original with { LogicalCommandId = " " },
            original with { SigningKeyVersion = " " },
            original with { CanonicalAndTagDigest = "short" },
        })
        {
            AssertRejectionPreservesState(invalid, Restore(null), "InvalidRegistration");
            AssertRejectionPreservesState(invalid, Restore(original), "InvalidRegistration");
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
        var recovered = defect switch
        {
            "default-first" => command with { FirstSeenAt = default, RetainUntil = DateTimeOffset.MinValue.AddDays(7) },
            "default-end" => command with { RetainUntil = default },
            "offset-first" => command with { FirstSeenAt = command.FirstSeenAt.ToOffset(TimeSpan.FromHours(1)) },
            "offset-end" => command with { RetainUntil = command.RetainUntil.ToOffset(TimeSpan.FromHours(1)) },
            "short" => command with { RetainUntil = command.RetainUntil.AddTicks(-1) },
            "long" => command with { RetainUntil = command.RetainUntil.AddTicks(1) },
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };
        var retry = changed ? command with { TargetTenantId = "tenant-b" } : command;
        AssertRejectionPreservesState(retry, Restore(recovered), "InvalidRegistration");
    }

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
        state.Apply(rejected);
        JsonSerializer.Serialize(state).ShouldBe(before);
    }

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
