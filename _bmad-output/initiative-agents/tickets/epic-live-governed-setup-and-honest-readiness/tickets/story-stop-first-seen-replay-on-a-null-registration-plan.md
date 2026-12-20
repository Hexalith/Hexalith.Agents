---
title: 'Stop first-seen replay on a null registration'
type: bugfix
ticket: 18
created: '2026-12-19'
status: done
baseline_revision: 'ce02841b486b9fe051e447487040a6db213cf4b9'
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/deferred-work.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

**Problem:** Replaying a deserialized `TrustedEnvelopeFirstSeen` event with an omitted or null `Registration` (`{}` or `{"Registration":null}`) silently succeeds on empty `TrustedEnvelopeReplayState`, leaving the stream open to later registration, and raises the history-conflict message on populated state.

**Approach:** Reject any null `Registration` in `TrustedEnvelopeReplayState.Apply(TrustedEnvelopeFirstSeen)` on both empty and populated state by throwing `InvalidOperationException` with one fixed, content-free message distinct from `Replay history conflicts with the original registration.`, leaving serialized state JSON and any existing `Registration` reference unchanged.

Preserve `ArgumentNullException` for a null event argument, valid first-seen recording on empty state, exact-duplicate acceptance including both UTC offsets (preserving original `Registration` reference), history-conflict errors on differing facts/instants/offsets, `TrustedEnvelopeReplayRejected` replay, Story 5.14 command validation, Story 5.17 exact-offset conflict checks, and all existing event and snapshot schemas on the private `system` `(Issuer, DeliveryNonce)` stream.

Limit this slice strictly to null-registration validation on `TrustedEnvelopeFirstSeen` replay. Do not add full field validation for non-null registrations on empty-state event replay, snapshot repair, normalization, external calls, or Live qualification; all [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) remain in force.

</frozen-after-approval>

## Implementation Notes

In `c924411`, [TrustedEnvelopeReplayState.Apply](../../../../../src/Hexalith.Agents/TrustedEnvelopeReplay/TrustedEnvelopeReplayState.cs) checks `item.Registration` immediately after the null-event check. A missing registration throws `InvalidOperationException("First-seen replay event registration is missing.")` before any state change or history comparison. The aggregate, contracts and schemas are unchanged.

[TrustedEnvelopeReplayTests](../../../../../test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs) covers the [Story 5.18 verification matrix](story-stop-first-seen-replay-on-a-null-registration.md#verification).

- **Rows 1–3, 22 new cases.** Replay events deserialized from `{}` and `{"Registration":null}`, plus `new TrustedEnvelopeFirstSeen(null!)`, against three empty states and three populated snapshots (18 cases). Four more cases cover a null event argument and both rejection reasons.
- **Row 4, existing tests.** `FirstRegistrationRecordsOriginalCommand` and `ExactFirstSeenEventPreservesRestoredState` check first use and exact duplicates.
- **Row 5, extended tests.** `ChangedFirstSeenFactsCannotReplaceRecordedHistory` and `ChangedEventOffsetsPreserveOriginalEvidenceForRetries` check both a matching retry and a changed-tenant retry after each fact, instant or offset conflict.

## Plan Change Log

The review strengthened tests and verification instructions. The approved scope and production code remain unchanged.

## Review Triage Log

The quick review found no issues against the listed requirements and invariants. No findings were deferred.

The follow-up BMAD review added checks for restored fixture values, state preservation after each rejection and both retry outcomes. It also clarified test coverage, isolated rerun evidence and reconciled the [Story 5.17 follow-up](../../../deferred-work.md#deferred-from-code-review-of-story-preserve-original-utc-timestamps-during-first-seen-event-replay-plan-2026-12-19).

## Verification

Debug/source run `run.Iemiu8jK` reproduced all 18 expected baseline failures. Replay silently succeeded in all nine empty-state cases and threw the history-conflict exception in all nine populated-state cases. The other 61 tests passed.

After the fix, **79/79 focused tests and 1,371/1,371 domain tests passed** with zero skips. Both builds had zero warnings and errors. Preparation reported the non-blocking `HXW011` Platform tag advisory. This is local evidence only. All Live and dependency holds remain unchanged.

### Reproduce the checks

1. Create a fresh directory for each pair of runs and export it before opening separate `run-with-temp bash` sessions for red and green.

   ```bash
   root="${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-18-null-registration-replay"
   mkdir -p "$root"
   evidence=$(mktemp -d "$root/run.XXXXXXXX")
   export evidence
   ```

2. Use disposable checkouts and fresh artifacts under each session's `$TMPDIR`. Use `ce02841` for red and `c924411` for green. Copy the same reviewed `TrustedEnvelopeReplayTests.cs` into both checkouts. The original run used the test file from `c924411` in both phases.
3. Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and the [Story 5.14 Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands). **Omit the Story 5.14 `evidence=` assignment** and use the checks below. Retain commands, revisions, source hashes, preparation receipts, logs, exit codes and xUnit XML in `$evidence`. Match each assembly path to its session and receipt.
4. For `phase=red`, require exit code 1 and exactly the nine missing exceptions and nine wrong messages described above. Reject any other failures, runner errors, skips or unrun cases before starting green.
5. For `phase=green`, require nonempty, fully passing focused and domain reports with zero errors, skips or unrun cases. Compare names and theory arguments across both focused reports. Every case must match and pass in the domain report too.
