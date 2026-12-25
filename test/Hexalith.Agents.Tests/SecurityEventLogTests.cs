using System.Globalization;
using System.Text.Json;
using Hexalith.Agents.Contracts.SecurityEventLog;
using Hexalith.Agents.SecurityEventLog;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Shouldly;

namespace Hexalith.Agents.Tests;

/// <summary>Pure original daily recording and serialized deduplication; supplies no replicated spool or ACL evidence.</summary>
public sealed class SecurityEventLogTests
{
    /// <summary>Verifies that a first observation replays under its own ID.</summary>
    [Fact]
    public void FirstObservationIsRecordedUnderItsOwnId()
    {
        var command = Original();
        DomainResult result = SecurityEventLogAggregate.Handle(command, null, Envelope(command));

        result.IsSuccess.ShouldBeTrue();
        var recorded = result.Events.Single().ShouldBeOfType<SecurityEventRecorded>();
        recorded.Observation.ShouldBe(command);
        var state = new SecurityEventLogState();
        state.Apply(recorded);
        state.Observations.Single().Key.ShouldBe(command.SecurityObservationId);
        state.Observations[command.SecurityObservationId].ShouldBe(command);
    }

    /// <summary>Verifies that a missing observation index stops recovery without disclosing denial details.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RecordedReplayStopsOnExplicitlyNullIndex(bool otherScope, bool replayRejectionFirst)
    {
        var restored = JsonSerializer.Deserialize<SecurityEventLogState>("""{"Observations":null}""").ShouldNotBeNull();
        string before = JsonSerializer.Serialize(restored);
        var observation = otherScope ? ForeignObservation("tenant-b", 15) : Original();
        if (replayRejectionFirst)
        {
            restored.Apply(RoundTrip(new SecurityEventRejected("InvalidObservation")));
            JsonSerializer.Serialize(restored).ShouldBe(before);
        }

        var item = RoundTrip(new SecurityEventRecorded(observation));
        var error = Should.Throw<InvalidOperationException>(() => restored.Apply(item));

        error.ShouldBeOfType<InvalidOperationException>();
        error.Message.ShouldBe("Security observation index is unavailable.");
        restored.Observations.ShouldBeNull();
        JsonSerializer.Serialize(restored).ShouldBe(before);
    }

    /// <summary>Each empty index can establish either daily partition and retain both originals on duplicate replay.</summary>
    [Theory]
    [InlineData(null, "tenant-a")]
    [InlineData("{}", "tenant-a")]
    [InlineData("""{"Observations":{}}""", "tenant-a")]
    [InlineData(null, "system")]
    [InlineData("{}", "system")]
    [InlineData("""{"Observations":{}}""", "system")]
    public void RecordedReplayAddsFirstObservationToEmptyIndex(string? snapshot, string tenant)
    {
        var state = snapshot is null ? new SecurityEventLogState() : JsonSerializer.Deserialize<SecurityEventLogState>(snapshot).ShouldNotBeNull();
        var original = Original() with
        {
            RoutingTenantId = tenant,
            UntrustedFieldsHmac = "Af" + new string('0', 62),
            DigestKeyVersion = " v2 ",
        };
        var first = RoundTrip(new SecurityEventRecorded(original));
        var later = RoundTrip(new SecurityEventRecorded(original with { SecurityObservationId = new string('b', 64), ObservedAt = original.ObservedAt.AddHours(1) }));

        state.Apply(first);
        state.Observations.Single().Key.ShouldBe(original.SecurityObservationId);
        state.Observations[original.SecurityObservationId].ShouldBe(original);
        state.Apply(later);
        state.Observations.Count.ShouldBe(2);
        state.Observations[original.SecurityObservationId].ShouldBeSameAs(first.Observation);
        state.Observations[later.Observation.SecurityObservationId].ShouldBeSameAs(later.Observation);

        string before = JsonSerializer.Serialize(state);
        state.Apply(RoundTrip(first));
        JsonSerializer.Serialize(state).ShouldBe(before);
        state.Observations[original.SecurityObservationId].ShouldBeSameAs(first.Observation);
        state.Observations[later.Observation.SecurityObservationId].ShouldBeSameAs(later.Observation);
    }

    /// <summary>Replay uses the original Gregorian UTC day even under a Buddhist calendar.</summary>
    [Fact]
    public void RecordedReplayUsesInvariantUtcDay()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH", useUserOverride: false);
            var original = Original();
            string localDay = original.ObservedAt.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture);
            localDay.ShouldBe("2569-10-14");

            var restored = Restore(original);
            restored.Observations.Single().Key.ShouldBe(original.SecurityObservationId);
            restored.Observations[original.SecurityObservationId].ShouldBe(original);
            AssertScopeStop(Restore(), original with { UtcDay = localDay });
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>Replay compares tenant labels literally, including trailing whitespace.</summary>
    [Fact]
    public void RecordedReplayDoesNotTrimTenant()
    {
        var original = Original();
        var restored = Restore(original);

        AssertScopeStop(restored, ForeignObservation("tenant-a ", 14));

        var retry = SecurityEventLogAggregate.Handle(original, restored, Envelope(original));
        retry.IsNoOp.ShouldBeTrue();
        retry.Events.ShouldBeEmpty();
    }

    /// <summary>Crossing a daily partition stops replay and keeps the original retry available.</summary>
    [Theory]
    [InlineData("tenant-b", 14)]
    [InlineData("Tenant-a", 14)]
    [InlineData("tenant-a", 15)]
    [InlineData("tenant-b", 15)]
    public void ForeignRecordedReplayStopsBeforeInsertion(string tenant, int day)
    {
        var original = Original();
        var foreign = ForeignObservation(tenant, day);
        foreach (var command in new[] { original, foreign })
        {
            var result = SecurityEventLogAggregate.Handle(command, null, Envelope(command));
            result.Events.Single().ShouldBe(new SecurityEventRecorded(command));
        }

        var restored = Restore(original);
        restored.ShouldSatisfyAllConditions(
            state => AssertScopeStop(state, foreign),
            state =>
            {
                var retry = SecurityEventLogAggregate.Handle(original, state, Envelope(original));
                retry.Events.ShouldBeEmpty();
                retry.IsNoOp.ShouldBeTrue();
            });
    }

    /// <summary>One matching entry cannot authorize an append to a mixed log.</summary>
    [Theory]
    [InlineData("tenant-b", 14, false)]
    [InlineData("tenant-b", 14, true)]
    [InlineData("tenant-a", 15, false)]
    [InlineData("tenant-a", 15, true)]
    public void MixedHistoryStopsRecordedReplay(string tenant, int day, bool foreignFirst)
    {
        var original = Original();
        var foreign = ForeignObservation(tenant, day);
        var restored = foreignFirst ? RestoreCorrupt(foreign, original) : RestoreCorrupt(original, foreign);

        AssertScopeStop(restored, MatchingObservation('c'));
        AssertRejectionPreservesState(original, RoundTrip(restored), "InvalidObservation");
    }

    /// <summary>Matching entries at both ends cannot hide a foreign observation in the middle.</summary>
    [Fact]
    public void ForeignInteriorEntryStopsRecordedReplay()
    {
        var restored = RestoreCorrupt(Original(), ForeignObservation("tenant-b", 14), MatchingObservation('e'));

        AssertScopeStop(restored, MatchingObservation('c'));
    }

    /// <summary>Exercises missing JSON properties separately from explicit nulls.</summary>
    public static MatrixTheoryData<string, bool> OmittedPayloadCases => new(
        [nameof(SecurityEventRecorded.Observation), nameof(RecordSecurityEvent.SecurityObservationId),
            nameof(RecordSecurityEvent.ReasonCode), nameof(RecordSecurityEvent.UntrustedFieldsHmac), nameof(RecordSecurityEvent.DigestKeyVersion)],
        [false, true]);

    /// <summary>A missing observation or required field stops both first replay and append.</summary>
    [Theory]
    [MemberData(nameof(OmittedPayloadCases))]
    public void MissingPayloadStopsRecordedReplay(string property, bool append)
    {
        var json = JsonSerializer.SerializeToNode(new SecurityEventRecorded(MatchingObservation('e')))!.AsObject();
        var owner = property == nameof(SecurityEventRecorded.Observation) ? json : json[nameof(SecurityEventRecorded.Observation)]!.AsObject();
        owner.Remove(property).ShouldBeTrue();

        AssertPayloadStop(json.Deserialize<SecurityEventRecorded>().ShouldNotBeNull(), append);
    }

    /// <summary>Each defect is the only change to a valid in-scope observation.</summary>
    public static MatrixTheoryData<string, bool> InvalidPayloadCases => new(
        ["null-observation", "null-id", "empty-id", "blank-id", "raw-id", "wrong-prefix", "double-prefix",
            "null-reason", "empty-reason", "blank-reason", "unknown-reason", "case-reason", "padded-reason",
            "null-version", "empty-version", "blank-version", "null-digest", "short-digest", "long-digest", "non-ascii", "non-hex-ending"],
        [false, true]);

    /// <summary>Invalid payloads cannot establish a daily log or invalidate a prior acknowledgement.</summary>
    [Theory]
    [MemberData(nameof(InvalidPayloadCases))]
    public void InvalidPayloadStopsRecordedReplay(string defect, bool append)
    {
        var other = MatchingObservation('e');
        RecordSecurityEvent? malformed = defect switch
        {
            "null-observation" => null,
            "null-id" => other with { SecurityObservationId = null! },
            "empty-id" => other with { SecurityObservationId = "" },
            "blank-id" => other with { SecurityObservationId = " " },
            "raw-id" => other with { SecurityObservationId = "claimed:tenant-a" },
            "wrong-prefix" => other with { SecurityObservationId = "Security-observation-" + other.SecurityObservationId },
            "double-prefix" => other with { SecurityObservationId = "security-observation-security-observation-" + other.SecurityObservationId },
            "padded-reason" => other with { ReasonCode = other.ReasonCode + " " },
            _ => WithMalformedFact(other, defect),
        };

        AssertPayloadStop(RoundTrip(new SecurityEventRecorded(malformed!)), append);
    }

    /// <summary>Checks the same ID suffix boundaries with and without the spool prefix.</summary>
    public static MatrixTheoryData<string, string, bool> InvalidIdCases => new(
        [new string('e', 63), new string('e', 65), new string('e', 63) + "E", new string('e', 63) + "１", new string('e', 63) + "g",
            new string('e', 31) + "g" + new string('e', 32)],
        ["", "security-observation-"],
        [false, true]);

    /// <summary>Only a lowercase ASCII digest may identify an unseen observation.</summary>
    [Theory]
    [MemberData(nameof(InvalidIdCases))]
    public void InvalidIdStopsRecordedReplay(string suffix, string prefix, bool append)
    {
        var malformed = Original() with { SecurityObservationId = prefix + suffix };

        AssertPayloadStop(RoundTrip(new SecurityEventRecorded(malformed)), append);
    }

    /// <summary>A rejected append preserves both acknowledged originals and their independent retries.</summary>
    [Fact]
    public void InvalidPayloadPreservesEveryAcknowledgement()
    {
        var original = Original();
        var second = MatchingObservation('d');
        var restored = Restore(original, second);
        var item = RoundTrip(new SecurityEventRecorded(WithMalformedFact(MatchingObservation('e'), "unknown-reason")));

        var error = AssertReplayPreservesState(restored, item);

        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation payload is invalid.");
        foreach (var prior in new[] { original, second })
        {
            var retry = SecurityEventLogAggregate.Handle(prior, restored, Envelope(prior));
            retry.IsNoOp.ShouldBeTrue();
            retry.Events.ShouldBeEmpty();
        }
    }

    /// <summary>An unavailable index takes precedence over a missing observation.</summary>
    [Fact]
    public void MissingObservationOnNullIndexReportsUnavailableIndex()
    {
        var restored = JsonSerializer.Deserialize<SecurityEventLogState>("""{"Observations":null}""").ShouldNotBeNull();
        string before = JsonSerializer.Serialize(restored);
        var item = JsonSerializer.Deserialize<SecurityEventRecorded>("{}").ShouldNotBeNull();

        var error = Record.Exception(() => restored.Apply(item));

        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation index is unavailable.");
        restored.Observations.ShouldBeNull();
        JsonSerializer.Serialize(restored).ShouldBe(before);
    }

    /// <summary>A foreign daily scope takes precedence over an unknown reason.</summary>
    [Theory]
    [InlineData("tenant-b", 14)]
    [InlineData("tenant-a", 15)]
    public void ForeignScopePrecedesInvalidPayload(string tenant, int day)
        => AssertScopeStop(Restore(Original()), WithMalformedFact(ForeignObservation(tenant, day), "unknown-reason"));

    /// <summary>A malformed non-null ID cannot hide a foreign daily scope.</summary>
    [Theory]
    [InlineData("tenant-b", 14)]
    [InlineData("tenant-a", 15)]
    public void ForeignScopePrecedesInvalidId(string tenant, int day)
        => AssertScopeStop(Restore(Original()), ForeignObservation(tenant, day) with { SecurityObservationId = "invalid-id" });

    /// <summary>Lookup resolves even a malformed stored ID before validating a new payload.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KnownMalformedIdResolvesBeforePayloadValidation(bool changeReason)
    {
        var original = Original() with { SecurityObservationId = "invalid-id" };
        var restored = RestoreCorrupt(original);
        var incoming = changeReason ? original with { ReasonCode = "invalid-tag" } : original;

        var error = AssertReplayPreservesState(restored, RoundTrip(new SecurityEventRecorded(incoming)));

        if (changeReason)
        {
            error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation history conflicts with its original.");
        }
        else
        {
            error.ShouldBeNull();
        }
    }

    /// <summary>A known ID retains its original even when the stored reason is unknown.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateOfSeededUnknownReasonPreservesOriginal(bool changeOffset)
    {
        var unknown = WithMalformedFact(Original(), "unknown-reason");
        var restored = RestoreCorrupt(unknown);
        var entry = restored.Observations.Single().Value;
        string before = JsonSerializer.Serialize(restored);
        var duplicate = changeOffset ? WithMalformedFact(unknown, "offset") : unknown;

        restored.Apply(RoundTrip(new SecurityEventRecorded(duplicate)));

        JsonSerializer.Serialize(restored).ShouldBe(before);
        restored.Observations.Single().Value.ShouldBeSameAs(entry);
    }

    /// <summary>Replay checks stored scope while commands independently reject an unknown stored reason.</summary>
    [Fact]
    public void SeededUnknownReasonAllowsReplayButInvalidatesRetry()
    {
        var original = Original();
        var unknown = WithMalformedFact(MatchingObservation('e'), "unknown-reason");
        var restored = RestoreCorrupt(original, unknown);
        var first = restored.Observations[original.SecurityObservationId];
        var second = restored.Observations[unknown.SecurityObservationId];
        var item = RoundTrip(new SecurityEventRecorded(MatchingObservation('c')));

        restored.Apply(item);

        restored.Observations.Count.ShouldBe(3);
        restored.Observations[original.SecurityObservationId].ShouldBeSameAs(first);
        restored.Observations[unknown.SecurityObservationId].ShouldBeSameAs(second);
        restored.Observations[item.Observation.SecurityObservationId].ShouldBeSameAs(item.Observation);
        AssertRejectionPreservesState(original, restored, "InvalidObservation");
    }

    /// <summary>Exercises equal and changed facts for both key defects across the daily index.</summary>
    public static MatrixTheoryData<bool, bool, string, string, string> MisplacedIdCases => new(
        [false, true], [false, true], ["first", "middle", "last"], ["", "security-observation-"], ["tenant-a", "system"]);

    /// <summary>A lookup miss cannot append another copy of an ID already stored under a different key.</summary>
    [Theory]
    [MemberData(nameof(MisplacedIdCases))]
    public void MisplacedIdStopsRecordedReplay(bool caseOnlyKey, bool changeReason, string position, string prefix, string tenant)
    {
        var other = Original() with { SecurityObservationId = prefix + new string('e', 64), RoutingTenantId = tenant };
        var last = position == "middle" ? MatchingObservation('c') with { RoutingTenantId = tenant } : null;
        var restored = RestoreMisplaced(other, caseOnlyKey, position == "first", last);
        var incoming = changeReason ? other with { ReasonCode = "invalid-tag" } : other;

        AssertMisplacedIdStop(restored, incoming);
    }

    /// <summary>A malformed stored reason cannot hide a matching ID from replay.</summary>
    [Fact]
    public void MisplacedIdWithUnknownStoredReasonStopsReplay()
    {
        var incoming = MatchingObservation('e');
        var restored = RestoreMisplaced(WithMalformedFact(incoming, "unknown-reason"));

        AssertMisplacedIdStop(restored, incoming);
    }

    /// <summary>Multiple misplaced copies stop replay with the same error and preserve both originals.</summary>
    [Fact]
    public void MultipleMisplacedCopiesStopReplay()
    {
        var incoming = MatchingObservation('e');
        var restored = RestoreWithOriginal(
            (new string('f', 64), incoming),
            (new string('d', 64), incoming with { ReasonCode = "invalid-tag" }));

        AssertMisplacedIdStop(restored, incoming);
    }

    /// <summary>A null stored ID cannot end the search before a later misplaced match.</summary>
    [Fact]
    public void NullStoredIdDoesNotHideLaterMisplacedId()
    {
        var incoming = MatchingObservation('e');
        var restored = RestoreWithOriginal(
            (new string('d', 64), Original() with { SecurityObservationId = null! }),
            (new string('f', 64), incoming));

        AssertMisplacedIdStop(restored, incoming);
    }

    /// <summary>Both tenant and matching UTC day checks precede the misplaced ID check.</summary>
    [Theory]
    [InlineData("tenant-b", 14)]
    [InlineData("tenant-a", 15)]
    public void ForeignScopePrecedesMisplacedId(string tenant, int day)
    {
        var other = MatchingObservation('e');
        var incoming = ForeignObservation(tenant, day) with { SecurityObservationId = other.SecurityObservationId };

        AssertScopeStop(RestoreMisplaced(other), incoming);
    }

    /// <summary>A misplaced ID early in the index cannot hide a later foreign scope.</summary>
    [Fact]
    public void LaterScopeDefectPrecedesMisplacedId()
    {
        var other = MatchingObservation('e');
        var restored = RestoreMisplaced(other, first: true, last: ForeignObservation("tenant-b", 14));

        AssertScopeStop(restored, other);
    }

    /// <summary>A malformed incoming payload stops replay before checking stored IDs.</summary>
    [Fact]
    public void InvalidPayloadPrecedesMisplacedId()
    {
        var other = MatchingObservation('e');
        var item = RoundTrip(new SecurityEventRecorded(other with { ReasonCode = "unknown" }));

        var error = AssertReplayPreservesState(RestoreMisplaced(other), item);

        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation payload is invalid.");
    }

    /// <summary>A malformed ID on a lookup miss fails payload validation even when stored under another key.</summary>
    [Fact]
    public void InvalidIdPrecedesMisplacedId()
    {
        var malformed = MatchingObservation('E');
        var item = RoundTrip(new SecurityEventRecorded(malformed));

        var error = AssertReplayPreservesState(RestoreMisplaced(malformed), item);

        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation payload is invalid.");
    }

    /// <summary>The exact key decides retries and conflicts in either insertion order.</summary>
    [Theory]
    [InlineData("scope-mismatch", false, false)]
    [InlineData("scope-mismatch", true, false)]
    [InlineData("invalid-tag", false, false)]
    [InlineData("invalid-tag", true, false)]
    [InlineData("invalid-tag", false, true)]
    [InlineData("invalid-tag", true, true)]
    public void ExactKeyPrecedesMisplacedId(string misplacedReason, bool changeReason, bool exactFirst)
    {
        var exact = MatchingObservation('e');
        var correct = (exact.SecurityObservationId, exact);
        var misplaced = (new string('f', 64), exact with { ReasonCode = misplacedReason });
        var restored = exactFirst ? RestoreWithOriginal(correct, misplaced) : RestoreWithOriginal(misplaced, correct);
        var incoming = changeReason ? exact with { ReasonCode = "invalid-tag" } : exact;

        var error = AssertReplayPreservesState(restored, RoundTrip(new SecurityEventRecorded(incoming)));

        if (changeReason)
        {
            error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation history conflicts with its original.");
        }
        else
        {
            error.ShouldBeNull();
        }
    }

    /// <summary>Replay compares exact IDs and leaves unrelated key and case defects for command validation.</summary>
    [Theory]
    [InlineData("unrelated")]
    [InlineData("add-prefix")]
    [InlineData("remove-prefix")]
    [InlineData("lowercase")]
    [InlineData("null-stored-id")]
    [InlineData("case-only-key")]
    public void UnrelatedMismatchedKeyAllowsReplayButInvalidatesRetry(string variant)
    {
        var bare = MatchingObservation('e');
        var prefixed = bare with { SecurityObservationId = "security-observation-" + bare.SecurityObservationId };
        var (other, incoming) = variant switch
        {
            "unrelated" or "case-only-key" => (bare, MatchingObservation('c')),
            "add-prefix" => (bare, prefixed),
            "remove-prefix" => (prefixed, bare),
            "lowercase" => (MatchingObservation('E'), bare),
            "null-stored-id" => (bare with { SecurityObservationId = null! }, bare),
            _ => throw new ArgumentOutOfRangeException(nameof(variant)),
        };
        string keyForOther = variant == "case-only-key" ? incoming.SecurityObservationId.ToUpperInvariant() : new string('f', 64);
        var restored = RestoreWithOriginal((keyForOther, other));
        var index = restored.Observations;
        var entries = index.ToArray();
        var item = RoundTrip(new SecurityEventRecorded(incoming));

        restored.Apply(item);

        restored.Observations.ShouldBeSameAs(index);
        index.Count.ShouldBe(3);
        foreach (var (key, prior) in entries)
        {
            index[key].ShouldBeSameAs(prior);
        }

        index[incoming.SecurityObservationId].ShouldBeSameAs(item.Observation);
        AssertRejectionPreservesState(Original(), restored, "InvalidObservation");
    }

    /// <summary>An intact original can be acknowledged only when the rest of the restored index is valid.</summary>
    [Fact]
    public void MisplacedIdInvalidatesIndependentOriginalRetry()
    {
        var original = Original();
        var other = MatchingObservation('e');
        AssertRejectionPreservesState(original, RestoreMisplaced(other), "InvalidObservation");

        var valid = Restore(original, other);
        var retry = SecurityEventLogAggregate.Handle(original, valid, Envelope(original));
        retry.IsNoOp.ShouldBeTrue();
        retry.Events.ShouldBeEmpty();
    }

    /// <summary>Exercises each scope defect on first replay, append and both stored positions.</summary>
    public static MatrixTheoryData<string, string> InvalidScopeCases => new(
        ["null-tenant", "empty-tenant", "blank-tenant", "missing-day", "empty-day", "noncanonical-day",
            "default-time", "offset", "wrong-day", "wrong-month", "wrong-year"],
        ["first", "append", "stored-first", "stored-last"]);

    /// <summary>Unusable scope cannot establish a daily log or permit an insertion.</summary>
    [Theory]
    [MemberData(nameof(InvalidScopeCases))]
    public void InvalidScopeStopsRecordedReplay(string defect, string position)
    {
        var original = ValidObservationFor(defect);
        var other = original with { SecurityObservationId = new string('e', 64) };
        var malformed = defect switch
        {
            "null-tenant" => other with { RoutingTenantId = null! },
            "empty-tenant" => other with { RoutingTenantId = "" },
            "blank-tenant" => other with { RoutingTenantId = " " },
            "missing-day" => other with { UtcDay = null! },
            "empty-day" => other with { UtcDay = "" },
            "noncanonical-day" => other with { UtcDay = "2026/10/14" },
            "wrong-year" => other with { ObservedAt = other.ObservedAt.AddYears(1) },
            _ => WithMalformedFact(other, defect),
        };
        var restored = position switch
        {
            "first" => Restore(),
            "append" => Restore(original),
            "stored-first" => RestoreCorrupt(malformed, original),
            "stored-last" => RestoreCorrupt(original, malformed),
            _ => throw new ArgumentOutOfRangeException(nameof(position)),
        };
        var incoming = position is "first" or "append" ? malformed : original with { SecurityObservationId = new string('c', 64) };

        AssertScopeStop(restored, incoming);
    }

    /// <summary>A null stored observation has no daily scope.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullEntryStopsRecordedReplay(bool nullFirst)
    {
        var restored = nullFirst ? RestoreCorrupt(null, Original()) : RestoreCorrupt(Original(), null);
        AssertScopeStop(restored, MatchingObservation('c'));
    }

    /// <summary>A null recorded event remains an argument error.</summary>
    [Fact]
    public void NullRecordedEventPreservesOriginal()
    {
        var restored = Restore(Original());
        AssertReplayPreservesState(restored, null).ShouldBeOfType<ArgumentNullException>();
    }

    /// <summary>Verifies that replaying equal facts retains the restored original.</summary>
    [Fact]
    public void DuplicateRecordedReplayPreservesOriginal()
    {
        var original = Original();
        var restored = Restore(original);
        var entry = restored.Observations.Single().Value;
        string before = JsonSerializer.Serialize(restored);

        restored.Apply(RoundTrip(new SecurityEventRecorded(original)));

        JsonSerializer.Serialize(restored).ShouldBe(before);
        restored.Observations.Single().Value.ShouldBeSameAs(entry);
    }

    /// <summary>An exact duplicate preserves the restored original even in a mixed log.</summary>
    [Fact]
    public void DuplicateInMixedHistoryPreservesOriginal()
    {
        var original = Original();
        var restored = RestoreCorrupt(ForeignObservation("tenant-b", 14), original);
        var entry = restored.Observations[original.SecurityObservationId];
        string before = JsonSerializer.Serialize(restored);

        restored.Apply(RoundTrip(new SecurityEventRecorded(original)));

        JsonSerializer.Serialize(restored).ShouldBe(before);
        restored.Observations[original.SecurityObservationId].ShouldBeSameAs(entry);
    }

    /// <summary>Verifies that contradictory recorded facts stop recovery without replacing the original.</summary>
    [Theory]
    [InlineData("tenant")]
    [InlineData("blank-tenant")]
    [InlineData("day")]
    [InlineData("reason")]
    [InlineData("unknown-reason")]
    [InlineData("seeded-unknown-reason")]
    public void ConflictingRecordedReplayPreservesOriginal(string field)
    {
        var original = Original();
        var restored = field == "seeded-unknown-reason" ? RestoreCorrupt(WithMalformedFact(original, "unknown-reason")) : Restore(original);
        var changed = field switch
        {
            "tenant" => original with { RoutingTenantId = "tenant-b" },
            "blank-tenant" => original with { RoutingTenantId = " " },
            "day" => ForeignObservation("tenant-a", 15) with { SecurityObservationId = original.SecurityObservationId },
            "reason" => original with { ReasonCode = "invalid-tag" },
            "unknown-reason" => WithMalformedFact(original, field),
            "seeded-unknown-reason" => original,
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        var error = AssertReplayPreservesState(restored, RoundTrip(new SecurityEventRecorded(changed)));
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation history conflicts with its original.");
    }

    /// <summary>Retries each original independently after full replay, partial replay or snapshot-only recovery.</summary>
    public static MatrixTheoryData<string, int, string, bool> RecoveryRetryCases => new(
        ["tenant-a", "system"], [0, 1, 2], ["A", "B"], [false, true]);

    /// <summary>Only an exact retry can acknowledge a recovered denial without an event.</summary>
    [Theory]
    [MemberData(nameof(RecoveryRetryCases))]
    public async Task ProcessorResolvesRecoveredRetryAsync(string tenant, int snapshotSequence, string retry, bool changeReason)
    {
        var (a, b) = RecoveryObservations(tenant);
        var history = ValidHistory(a, b, snapshotSequence);
        var original = retry == "A" ? a : b;
        var command = changeReason ? original with { ReasonCode = "stale-authority" } : original;

        var result = await ProcessHistoryAsync(command, history);

        if (changeReason)
        {
            result.IsRejection.ShouldBeTrue();
            result.Events.Single().ShouldBeOfType<SecurityEventRejected>().Reason.ShouldBe("ObservationConflict");
        }
        else
        {
            result.IsNoOp.ShouldBeTrue();
            result.Events.ShouldBeEmpty();
        }

        AssertReplayedLog(history, result, (a.SecurityObservationId, a), (b.SecurityObservationId, b));
    }

    /// <summary>Exercises each snapshot boundary for both daily routes.</summary>
    public static MatrixTheoryData<string, int> RecoveryAppendCases => new(["tenant-a", "system"], [0, 1, 2]);

    /// <summary>Recovering the actual third recording resolves a lost acknowledgement without a second append.</summary>
    [Theory]
    [MemberData(nameof(RecoveryAppendCases))]
    public async Task ProcessorRecordsOnceAndAcknowledgesAfterFreshRecoveryAsync(string tenant, int snapshotSequence)
    {
        var (a, b) = RecoveryObservations(tenant);
        var c = MatchingObservation('c') with { RoutingTenantId = tenant, ReasonCode = "replay-conflict", ObservedAt = a.ObservedAt.AddHours(2) };
        var history = ValidHistory(a, b, snapshotSequence);

        var append = await ProcessHistoryAsync(c, history);

        append.IsSuccess.ShouldBeTrue();
        var recorded = append.Events.Single().ShouldBeOfType<SecurityEventRecorded>();
        JsonSerializer.Serialize(recorded.Observation).ShouldBe(JsonSerializer.Serialize(c));
        AssertReplayedLog(history, append, (a.SecurityObservationId, a), (b.SecurityObservationId, b), (c.SecurityObservationId, c));

        var recovered = ValidHistory(a, b, snapshotSequence, recorded);
        var retry = await ProcessHistoryAsync(c, recovered);

        retry.IsNoOp.ShouldBeTrue();
        retry.Events.ShouldBeEmpty();
        AssertReplayedLog(recovered, retry, (a.SecurityObservationId, a), (b.SecurityObservationId, b), (c.SecurityObservationId, c));
    }

    /// <summary>A foreign payload in the same stream stops recovery before the processor can acknowledge A.</summary>
    [Theory]
    [InlineData("tenant-a", "tenant")]
    [InlineData("tenant-a", "day")]
    [InlineData("system", "tenant")]
    [InlineData("system", "day")]
    public async Task ProcessorStopsOnForeignRecordingAsync(string tenant, string changedField)
    {
        var (a, b) = RecoveryObservations(tenant);
        var foreign = changedField == "tenant"
            ? b with { RoutingTenantId = "tenant-b" }
            : b with { UtcDay = "2026-10-15", ObservedAt = b.ObservedAt.AddDays(1) };
        var history = History(a, Restore(a), new SecurityEventRecorded(foreign));

        var error = await Record.ExceptionAsync(() => ProcessHistoryAsync(a, history));

        error.ShouldNotBeNull().GetBaseException().ShouldBeOfType<InvalidOperationException>()
            .Message.ShouldBe("Security observation daily scope is invalid.");
    }

    /// <summary>Replaying B when its ID is already under another key stops recovery even for identical facts.</summary>
    [Theory]
    [InlineData("tenant-a", false)]
    [InlineData("tenant-a", true)]
    [InlineData("system", false)]
    [InlineData("system", true)]
    public async Task ProcessorStopsOnMisplacedIdAsync(string tenant, bool changeReason)
    {
        var (a, b) = RecoveryObservations(tenant);
        var incoming = changeReason ? b with { ReasonCode = "stale-authority" } : b;
        var history = History(a, RestoreMisplaced(b), new SecurityEventRecorded(incoming));

        var error = await Record.ExceptionAsync(() => ProcessHistoryAsync(a, history));

        error.ShouldNotBeNull().GetBaseException().ShouldBeOfType<InvalidOperationException>()
            .Message.ShouldBe("Security observation ID is stored under another key.");
    }

    /// <summary>Without a tail, the command rejects the malformed snapshot and preserves B under its wrong key.</summary>
    [Theory]
    [InlineData("tenant-a")]
    [InlineData("system")]
    public async Task ProcessorRejectsMisindexedSnapshotWithoutTailAsync(string tenant)
    {
        var (a, b) = RecoveryObservations(tenant);
        var history = History(a, RestoreMisplaced(b));

        var result = await ProcessHistoryAsync(a, history);

        result.IsRejection.ShouldBeTrue();
        result.Events.Single().ShouldBeOfType<SecurityEventRejected>().Reason.ShouldBe("InvalidObservation");
        AssertReplayedLog(history, result, (a.SecurityObservationId, a), (new string('f', 64), b));
    }

    /// <summary>Verifies that lost acknowledgement retry after snapshot produces one original daily event.</summary>
    [Fact]
    public void LostAcknowledgementRetryAfterSnapshotProducesOneOriginalDailyEvent()
    {
        var command = Original();
        var recorded = SecurityEventLogAggregate.Handle(command, null, Envelope(command)).Events.Single().ShouldBeOfType<SecurityEventRecorded>();
        var restored = Restore(MatchingObservation('c'), recorded.Observation, MatchingObservation('e'));
        string before = JsonSerializer.Serialize(restored);

        DomainResult result = SecurityEventLogAggregate.Handle(command, restored, Envelope(command));

        result.IsNoOp.ShouldBeTrue();
        result.Events.ShouldBeEmpty();
        JsonSerializer.Serialize(restored).ShouldBe(before);
        restored.Observations.Count.ShouldBe(3);
        restored.Observations[command.SecurityObservationId].ShouldBe(command);
    }

    /// <summary>Verifies that changed observation never overwrites original.</summary>
    [Fact]
    public void ChangedObservationNeverOverwritesOriginal()
    {
        var original = Original();
        var restored = Restore(original);
        var changed = original with { ReasonCode = "invalid-tag" };

        AssertRejectionPreservesState(changed, restored, "ObservationConflict");
        restored.Observations[original.SecurityObservationId].ShouldBe(original);
    }

    /// <summary>Verifies that a new observation can be appended to matching restored state.</summary>
    [Fact]
    public void NewObservationAppendsToMatchingRestoredScope()
    {
        var original = Original();
        var second = MatchingObservation('e');
        var third = MatchingObservation('f');
        var restored = Restore(original, second, third);
        var next = MatchingObservation('c');

        DomainResult result = SecurityEventLogAggregate.Handle(next, restored, Envelope(next));

        result.IsSuccess.ShouldBeTrue();
        var recorded = result.Events.Single().ShouldBeOfType<SecurityEventRecorded>();
        recorded.Observation.ShouldBe(next);
        restored.Observations.Count.ShouldBe(3);
        restored.Apply(RoundTrip(recorded));
        restored.Observations.Count.ShouldBe(4);
        restored.Observations[original.SecurityObservationId].ShouldBe(original);
        restored.Observations[second.SecurityObservationId].ShouldBe(second);
        restored.Observations[third.SecurityObservationId].ShouldBe(third);
        restored.Observations[next.SecurityObservationId].ShouldBe(next);
    }

    /// <summary>Verifies that a new observation is refused when any restored observation has a foreign scope.</summary>
    [Theory]
    [InlineData("tenant-b", 14, null)]
    [InlineData("tenant-a", 15, null)]
    [InlineData("tenant-b", 14, false)]
    [InlineData("tenant-b", 14, true)]
    [InlineData("tenant-a", 15, false)]
    [InlineData("Tenant-a", 14, null)]
    public void NewObservationIsRejectedForForeignRestoredScope(string tenant, int day, bool? foreignFirst)
    {
        var original = Original();
        var foreign = ForeignObservation(tenant, day);
        var restored = foreignFirst switch
        {
            true => RestoreCorrupt(foreign, original),
            false => RestoreCorrupt(original, foreign),
            null => Restore(foreign),
        };

        AssertRejectionPreservesState(MatchingObservation('c'), restored, "InvalidObservation");
    }

    /// <summary>Verifies that foreign scope takes precedence over both exact and changed retries.</summary>
    [Theory]
    [InlineData("tenant-b", 14, false, false)]
    [InlineData("tenant-b", 14, false, true)]
    [InlineData("tenant-a", 15, false, false)]
    [InlineData("tenant-b", 14, true, false)]
    [InlineData("tenant-a", 15, true, false)]
    public void RetryIsRejectedForMixedRestoredScope(string tenant, int day, bool changeFacts, bool foreignFirst)
    {
        var original = Original();
        var foreign = ForeignObservation(tenant, day);
        var restored = foreignFirst ? RestoreCorrupt(foreign, original) : RestoreCorrupt(original, foreign);
        var retry = changeFacts ? original with { ReasonCode = "invalid-tag" } : original;

        AssertRejectionPreservesState(retry, restored, "InvalidObservation");
    }

    /// <summary>Verifies that a null entry before a foreign observation yields the typed scope rejection.</summary>
    [Fact]
    public void NullEntryBeforeForeignObservationIsRejectedWithoutChangingRestoredState()
    {
        var restored = RestoreCorrupt(null, ForeignObservation("tenant-b", 14));

        AssertRejectionPreservesState(MatchingObservation('c'), restored, "InvalidObservation");
    }

    /// <summary>Verifies that malformed recovered indexes prevent appends and retry acknowledgements.</summary>
    [Theory]
    [InlineData("null-index", false)]
    [InlineData("null-index", true)]
    [InlineData("wrong-key", false)]
    [InlineData("wrong-key", true)]
    [InlineData("swapped-keys", false)]
    [InlineData("swapped-keys", true)]
    [InlineData("case-only-key", false)]
    [InlineData("case-only-key", true)]
    [InlineData("malformed-id", false)]
    [InlineData("malformed-id", true)]
    [InlineData("non-hex-ending", false)]
    [InlineData("non-hex-ending", true)]
    public void MalformedRestoredIndexRejectsNewObservationAndRetry(string defect, bool retryOriginal)
    {
        var original = Original();
        var other = MatchingObservation('e');
        var malformed = other with
        {
            SecurityObservationId = defect == "non-hex-ending" ? "security-observation-" + new string('b', 63) + "g" : "invalid-id",
        };
        var state = new SecurityEventLogState
        {
            Observations = defect switch
            {
                "null-index" => null!,
                "wrong-key" => new() { [original.SecurityObservationId] = original, [new string('f', 64)] = other },
                "swapped-keys" => new() { [original.SecurityObservationId] = other, [other.SecurityObservationId] = original },
                "case-only-key" => new() { [original.SecurityObservationId] = original, [other.SecurityObservationId.ToUpperInvariant()] = other },
                "malformed-id" or "non-hex-ending" => new() { [original.SecurityObservationId] = original, [malformed.SecurityObservationId] = malformed },
                _ => throw new ArgumentOutOfRangeException(nameof(defect)),
            },
        };
        var command = retryOriginal ? original : MatchingObservation('c');

        AssertRejectionPreservesState(command, RoundTrip(state), "InvalidObservation");
    }

    /// <summary>Verifies that an unrelated malformed entry takes precedence over a retry conflict.</summary>
    [Fact]
    public void MalformedRestoredIndexTakesPrecedenceOverChangedFacts()
    {
        var original = Original();
        var state = new SecurityEventLogState();
        state.Observations.Add(original.SecurityObservationId, original);
        state.Observations.Add(new string('f', 64), MatchingObservation('e'));
        var changed = original with { ReasonCode = "invalid-tag" };

        AssertRejectionPreservesState(changed, RoundTrip(state), "InvalidObservation");
    }

    private static readonly string[] FactDefects =
        ["default-time", "offset", "wrong-day", "wrong-month", "null-reason", "empty-reason", "blank-reason", "unknown-reason", "case-reason",
         "null-version", "empty-version", "blank-version", "null-digest", "short-digest", "long-digest", "non-ascii", "non-hex-ending"];

    /// <summary>Supplies the same single-field defects for incoming observations.</summary>
    public static TheoryData<string> IncomingFactCases => new(FactDefects);

    /// <summary>Pairs each single-field defect with every command path and both index orders.</summary>
    public static MatrixTheoryData<string, string, bool> MalformedFactCases => new(
        FactDefects,
        ["append", "exact", "changed", "malformed-id-retry"],
        [false, true]);

    /// <summary>Verifies that any malformed facts take precedence over recording and retry decisions.</summary>
    [Theory]
    [MemberData(nameof(MalformedFactCases))]
    public void MalformedRestoredFactsRejectCommand(string defect, string operation, bool malformedFirst)
    {
        var original = ValidObservationFor(defect);
        var other = original with { SecurityObservationId = new string('e', 64) };
        var malformed = WithMalformedFact(other, defect);
        var restored = malformedFirst ? RestoreCorrupt(malformed, original) : RestoreCorrupt(original, malformed);
        var command = operation switch
        {
            "append" => original with { SecurityObservationId = new string('c', 64) },
            "exact" => original,
            "changed" => original with { ReasonCode = "invalid-tag" },
            "malformed-id-retry" => other,
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        AssertRejectionPreservesState(command, restored, "InvalidObservation");
    }

    /// <summary>Rejects malformed commands before first recording, append or retry lookup.</summary>
    [Theory]
    [MemberData(nameof(IncomingFactCases))]
    public void MalformedIncomingFactsRejectCommand(string defect)
    {
        var original = ValidObservationFor(defect);
        var command = WithMalformedFact(original, defect);
        var other = original with { SecurityObservationId = new string('e', 64) };

        AssertRejectionPreservesState(command, null, "InvalidObservation");
        AssertRejectionPreservesState(command, Restore(other), "InvalidObservation");
        AssertRejectionPreservesState(command, Restore(original), "InvalidObservation");
    }

    /// <summary>Valid changes to individual facts conflict even when the digest differs only in case.</summary>
    [Theory]
    [InlineData("time")]
    [InlineData("version")]
    [InlineData("digest-case")]
    public void ChangedDenialFactConflictsAfterRecovery(string field)
    {
        var original = Original();
        var changed = field switch
        {
            "time" => original with { ObservedAt = original.ObservedAt.AddTicks(1) },
            "version" => original with { DigestKeyVersion = "another-key" },
            "digest-case" => original with { UntrustedFieldsHmac = original.UntrustedFieldsHmac.ToUpperInvariant() },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        AssertRejectionPreservesState(changed, Restore(original), "ObservationConflict");
    }

    /// <summary>Verifies that all supported reasons and mixed-case digests survive recording, recovery and retries.</summary>
    [Theory]
    [InlineData("invalid-tag")]
    [InlineData("scope-mismatch")]
    [InlineData("unknown-principal")]
    [InlineData("stale-authority")]
    [InlineData("replay-conflict")]
    [InlineData("unavailable-owner")]
    public void ValidDenialFactsSurviveRecovery(string reason)
    {
        var original = Original() with { ReasonCode = reason, UntrustedFieldsHmac = "Af" + new string('0', 62), DigestKeyVersion = "v2" };
        var first = SecurityEventLogAggregate.Handle(original, null, Envelope(original));
        first.Events.Single().ShouldBe(new SecurityEventRecorded(original));
        var restored = Restore(original);
        var next = MatchingObservation('e') with { ObservedAt = original.ObservedAt.AddHours(1) };

        string beforeAppend = JsonSerializer.Serialize(restored);
        var append = SecurityEventLogAggregate.Handle(next, restored, Envelope(next));
        JsonSerializer.Serialize(restored).ShouldBe(beforeAppend);

        restored.Apply(RoundTrip(append.Events.Single().ShouldBeOfType<SecurityEventRecorded>()));
        JsonSerializer.Serialize(restored).ShouldBe(JsonSerializer.Serialize(Restore(original, next)));
        string before = JsonSerializer.Serialize(restored);
        var retry = SecurityEventLogAggregate.Handle(original, restored, Envelope(original));
        retry.IsNoOp.ShouldBeTrue();
        retry.Events.ShouldBeEmpty();
        JsonSerializer.Serialize(restored).ShouldBe(before);
        var changed = original with { ReasonCode = reason == "invalid-tag" ? "scope-mismatch" : "invalid-tag" };
        AssertRejectionPreservesState(changed, restored, "ObservationConflict");
    }

    /// <summary>Verifies that recording is restricted to original authenticated route and day.</summary>
    [Theory]
    [InlineData("tenant-b", "2026-10-14")]
    [InlineData("tenant-a", "2026-10-15")]
    public void RecordingIsRestrictedToOriginalAuthenticatedRouteAndDay(string tenant, string day)
    {
        var command = Original();
        var envelope = Envelope(command) with { TenantId = tenant, AggregateId = SecurityEventLogIdentity.Create(tenant, day) };
        SecurityEventLogAggregate.Handle(command, null, envelope).IsRejection.ShouldBeTrue();
    }

    /// <summary>Verifies that only a derived observation digest can identify a recorded observation.</summary>
    [Theory]
    [InlineData("observation", false)]
    [InlineData("claimed:tenant-a/hexa", false)]
    [InlineData("security-observation-claimed:tenant-a", false)]
    [InlineData("security-observation-BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB", false)]
    [InlineData("security-observation-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", false)]
    [InlineData("security-observation-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", false)]
    [InlineData("SECURITY-OBSERVATION-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", false)]
    [InlineData("security-observation-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", true)]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", true)]
    public void OnlyADerivedObservationDigestIdentifiesARecordedObservation(string observationId, bool accepted)
    {
        var command = Original() with { SecurityObservationId = observationId };
        DomainResult result = SecurityEventLogAggregate.Handle(command, null, Envelope(command));
        result.IsSuccess.ShouldBe(accepted);
        result.IsRejection.ShouldBe(!accepted);
    }

    private static (RecordSecurityEvent A, RecordSecurityEvent B) RecoveryObservations(string tenant)
    {
        var a = Original() with { RoutingTenantId = tenant };
        var b = MatchingObservation('b') with { RoutingTenantId = tenant, ReasonCode = "invalid-tag", ObservedAt = a.ObservedAt.AddHours(1) };
        return (a, b);
    }

    private static DomainServiceCurrentState ValidHistory(RecordSecurityEvent a, RecordSecurityEvent b, int snapshotSequence, SecurityEventRecorded? third = null)
    {
        var snapshot = snapshotSequence switch
        {
            0 => null,
            1 => Restore(a),
            2 => Restore(a, b),
            _ => throw new ArgumentOutOfRangeException(nameof(snapshotSequence)),
        };
        SecurityEventRecorded[] recordings = third is null ? [new(a), new(b)] : [new(a), new(b), third];
        return History(a, snapshot, recordings[snapshotSequence..]);
    }

    private static DomainServiceCurrentState History(RecordSecurityEvent original, SecurityEventLogState? snapshot, params SecurityEventRecorded[] tail)
    {
        // All snapshots in these histories contain one original per sequence, including the misplaced entry.
        int snapshotSequence = snapshot?.Observations.Count ?? 0;
        var stream = Envelope(original);
        var events = new EventEnvelope[tail.Length];
        for (int i = 0; i < tail.Length; i++)
        {
            int sequence = snapshotSequence + i + 1;
            var metadata = new EventMetadata($"recording-{sequence}", stream.AggregateId, nameof(SecurityEventLogAggregate),
                stream.TenantId, stream.Domain, sequence, sequence, original.ObservedAt.AddHours(sequence - 1),
                stream.CorrelationId, stream.MessageId, stream.UserId, "1.0", typeof(SecurityEventRecorded).FullName!, 1, "json");
            events[i] = new EventEnvelope(metadata, JsonSerializer.SerializeToUtf8Bytes(tail[i]), null);
        }

        return new DomainServiceCurrentState(snapshot is null ? null : JsonSerializer.SerializeToElement(snapshot),
            events, snapshotSequence, snapshotSequence + events.Length);
    }

    private static async Task<DomainResult> ProcessHistoryAsync(RecordSecurityEvent command, DomainServiceCurrentState history)
    {
        var envelope = Envelope(command) with { Payload = JsonSerializer.SerializeToUtf8Bytes(command) };
        string? snapshot = ((JsonElement?)history.SnapshotState)?.GetRawText();
        var payloads = history.Events.Select(item => item.Payload.ToArray()).ToArray();
        try
        {
            return await new SecurityEventLogAggregate().ProcessAsync(envelope, history);
        }
        finally
        {
            string? after = ((JsonElement?)history.SnapshotState)?.GetRawText();
            after.ShouldBe(snapshot);
            history.Events.Count.ShouldBe(payloads.Length);
            for (int i = 0; i < payloads.Length; i++)
            {
                history.Events[i].Payload.ShouldBe(payloads[i]);
            }
        }
    }

    private static void AssertReplayedLog(DomainServiceCurrentState history, DomainResult result, params (string Key, RecordSecurityEvent Observation)[] expected)
    {
        var state = history.SnapshotState is JsonElement snapshot
            ? snapshot.Deserialize<SecurityEventLogState>().ShouldNotBeNull()
            : new SecurityEventLogState();
        foreach (var item in history.Events)
        {
            state.Apply(JsonSerializer.Deserialize<SecurityEventRecorded>(item.Payload).ShouldNotBeNull());
        }

        foreach (var item in result.Events)
        {
            if (item is SecurityEventRecorded recorded)
            {
                state.Apply(RoundTrip(recorded));
            }
            else
            {
                state.Apply(RoundTrip(item.ShouldBeOfType<SecurityEventRejected>()));
            }
        }

        state.Observations.Count.ShouldBe(expected.Length);
        foreach (var (key, observation) in expected)
        {
            var actual = state.Observations.Single(entry => entry.Key == key).Value;
            JsonSerializer.Serialize(actual).ShouldBe(JsonSerializer.Serialize(observation));
        }
    }

    private static RecordSecurityEvent ValidObservationFor(string defect)
        => defect == "default-time"
            ? Original() with { UtcDay = "0001-01-01", ObservedAt = DateTimeOffset.MinValue.AddHours(1) }
            : Original();

    private static RecordSecurityEvent WithMalformedFact(RecordSecurityEvent observation, string defect)
        => defect switch
        {
            "default-time" => observation with { ObservedAt = default },
            "offset" => observation with { ObservedAt = observation.ObservedAt.ToOffset(TimeSpan.FromHours(1)) },
            "wrong-day" => observation with { ObservedAt = observation.ObservedAt.AddDays(1) },
            "wrong-month" => observation with { ObservedAt = observation.ObservedAt.AddMonths(-1) },
            "null-reason" => observation with { ReasonCode = null! },
            "empty-reason" => observation with { ReasonCode = "" },
            "blank-reason" => observation with { ReasonCode = " " },
            "unknown-reason" => observation with { ReasonCode = "unknown" },
            "case-reason" => observation with { ReasonCode = "Scope-mismatch" },
            "null-version" => observation with { DigestKeyVersion = null! },
            "empty-version" => observation with { DigestKeyVersion = "" },
            "blank-version" => observation with { DigestKeyVersion = " " },
            "null-digest" => observation with { UntrustedFieldsHmac = null! },
            "short-digest" => observation with { UntrustedFieldsHmac = new string('a', 63) },
            "long-digest" => observation with { UntrustedFieldsHmac = new string('a', 65) },
            "non-ascii" => observation with { UntrustedFieldsHmac = "１" + new string('a', 63) },
            "non-hex-ending" => observation with { UntrustedFieldsHmac = new string('a', 63) + "g" },
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };

    private static RecordSecurityEvent Original()
        => new("security-observation-" + new string('b', 64), "tenant-a", "2026-10-14", new(2026, 10, 14, 10, 0, 0, TimeSpan.Zero),
            "scope-mismatch", new string('a', 64), "retained-key");

    private static RecordSecurityEvent MatchingObservation(char digestCharacter)
        => Original() with { SecurityObservationId = new string(digestCharacter, 64) };

    private static RecordSecurityEvent ForeignObservation(string tenant, int day)
        => Original() with
        {
            SecurityObservationId = new string('d', 64),
            RoutingTenantId = tenant,
            UtcDay = day == 14 ? "2026-10-14" : "2026-10-15",
            ObservedAt = new(2026, 10, day, 10, 0, 0, TimeSpan.Zero),
        };

    private static SecurityEventLogState Restore(params RecordSecurityEvent[] observations)
    {
        var state = new SecurityEventLogState();
        foreach (var observation in observations)
        {
            state.Apply(RoundTrip(new SecurityEventRecorded(observation)));
        }

        return RoundTrip(state);
    }

    private static SecurityEventLogState RestoreCorrupt(params RecordSecurityEvent?[] observations)
    {
        var state = new SecurityEventLogState();
        foreach (var observation in observations)
        {
            state.Observations.Add(observation?.SecurityObservationId ?? new string('e', 64), observation!);
        }

        return RoundTrip(state);
    }

    private static SecurityEventLogState RestoreWithOriginal(params (string Key, RecordSecurityEvent Observation)[] entries)
    {
        var original = Original();
        var state = new SecurityEventLogState();
        state.Observations.Add(original.SecurityObservationId, original);
        foreach (var (key, observation) in entries)
        {
            state.Observations.Add(key, observation);
        }

        return RoundTrip(state);
    }

    private static SecurityEventLogState RestoreMisplaced(RecordSecurityEvent misplaced, bool caseOnlyKey = false, bool first = false, RecordSecurityEvent? last = null)
    {
        var original = Original() with { RoutingTenantId = misplaced.RoutingTenantId };
        string key = caseOnlyKey ? misplaced.SecurityObservationId.ToUpperInvariant() : new string('f', 64);
        var state = new SecurityEventLogState
        {
            Observations = first
                ? new() { [key] = misplaced, [original.SecurityObservationId] = original }
                : new() { [original.SecurityObservationId] = original, [key] = misplaced },
        };
        if (last is not null)
        {
            state.Observations.Add(last.SecurityObservationId, last);
        }

        return RoundTrip(state);
    }

    private static T RoundTrip<T>(T value) where T : class
        => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value)).ShouldNotBeNull();

    private static void AssertPayloadStop(SecurityEventRecorded item, bool append)
    {
        var original = Original();
        var restored = append ? Restore(original) : Restore();
        restored.ShouldSatisfyAllConditions(
            state => AssertReplayPreservesState(state, item).ShouldBeOfType<InvalidOperationException>()
                .Message.ShouldBe("Security observation payload is invalid."),
            state =>
            {
                if (append)
                {
                    var retry = SecurityEventLogAggregate.Handle(original, state, Envelope(original));
                    retry.Events.ShouldBeEmpty();
                    retry.IsNoOp.ShouldBeTrue();
                }
            });
    }

    private static void AssertMisplacedIdStop(SecurityEventLogState state, RecordSecurityEvent incoming)
    {
        var item = RoundTrip(new SecurityEventRecorded(incoming));
        var error = AssertReplayPreservesState(state, item);
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation ID is stored under another key.");
    }

    private static void AssertScopeStop(SecurityEventLogState state, RecordSecurityEvent incoming)
    {
        var item = RoundTrip(new SecurityEventRecorded(incoming));
        var error = AssertReplayPreservesState(state, item);
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Security observation daily scope is invalid.");
    }

    private static Exception? AssertReplayPreservesState(SecurityEventLogState state, SecurityEventRecorded? item)
    {
        string before = JsonSerializer.Serialize(state);
        var index = state.Observations;
        var entries = index.ToArray();

        var error = Record.Exception(() => state.Apply(item!));

        state.Observations.ShouldBeSameAs(index);
        if (item?.Observation?.SecurityObservationId is { } incomingId && entries.All(entry => entry.Key != incomingId))
        {
            int priorCopies = entries.Count(entry => entry.Value?.SecurityObservationId == incomingId);
            index.Values.Count(stored => stored?.SecurityObservationId == incomingId).ShouldBe(priorCopies);
            index.ContainsKey(incomingId).ShouldBeFalse();
        }

        index.Count.ShouldBe(entries.Length);
        JsonSerializer.Serialize(state).ShouldBe(before);
        foreach (var (id, original) in entries)
        {
            index[id].ShouldBeSameAs(original);
        }

        return error;
    }

    private static void AssertRejectionPreservesState(RecordSecurityEvent command, SecurityEventLogState? restored, string reason)
    {
        string before = JsonSerializer.Serialize(restored);

        DomainResult result = SecurityEventLogAggregate.Handle(command, restored, Envelope(command));

        JsonSerializer.Serialize(restored).ShouldBe(before);
        result.IsRejection.ShouldBeTrue();
        var rejected = result.Events.Single().ShouldBeOfType<SecurityEventRejected>();
        rejected.Reason.ShouldBe(reason);
        restored?.Apply(RoundTrip(rejected));
        JsonSerializer.Serialize(restored).ShouldBe(before);
    }

    private static CommandEnvelope Envelope(RecordSecurityEvent command)
        => new("receipt", command.RoutingTenantId, SecurityEventLogIdentity.Domain,
            SecurityEventLogIdentity.Create(command.RoutingTenantId, command.UtcDay), nameof(RecordSecurityEvent), [],
            "correlation", null, "private-drain", null);
}
