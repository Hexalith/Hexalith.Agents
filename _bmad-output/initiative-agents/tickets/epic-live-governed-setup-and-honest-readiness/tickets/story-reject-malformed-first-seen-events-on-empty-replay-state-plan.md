---
title: 'Reject malformed first-seen events on empty replay state'
type: bugfix
ticket: 19
created: '2026-12-19'
status: built
baseline_revision: 'db26eaf984bab9207738de2de8e2a3ef4d476fa4'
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
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-first-seen-replay-on-a-null-registration.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

**Problem** — On empty state a malformed non-null first-seen registration can become the original evidence and cause legitimate retries to fail.

**Approach** — Apply the [approved first-registration rules](story-reject-malformed-first-seen-events-on-empty-replay-state.md#requirements) before storing a non-null registration on empty state. Require all five nonblank identifiers, a 64-character ASCII hexadecimal digest and nondefault UTC bounds exactly 604,800 seconds apart. Throw a distinct, fixed, content-free `InvalidOperationException` on failure and leave serialized state unchanged. Preserve valid facts exactly.

Keep the missing-registration and null-argument guards first. Preserve populated-history precedence including exact offsets, command and rejection behavior, schemas and private issuer/nonce routing. No snapshot repair, external calls or changes to [qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md).

</frozen-after-approval>

## Implementation Notes

The change fits one empty-state branch and reuses the aggregate’s existing checks. Regression tests extend the [local replay suite](../../../../../test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs) in the current checkout, preserving prior Story 5.18 edits.

The matrix crosses three empty states with 15 blank-field cases, an empty registration object, five malformed digests and six invalid time bounds. The tests share field and time fixtures with recovered command checks. Valid events cover lower, upper and mixed-case hexadecimal with a padded issuer. The history tests now include a malformed digest conflict and an independently deserialized duplicate of each corrupt offset snapshot.

[TrustedEnvelopeReplayState.Apply](../../../../../src/Hexalith.Agents/TrustedEnvelopeReplay/TrustedEnvelopeReplayState.cs) checks non-null facts only on empty state and throws `First-seen replay event registration is malformed.` before assignment. [TrustedEnvelopeReplayAggregate](../../../../../src/Hexalith.Agents/TrustedEnvelopeReplay/TrustedEnvelopeReplayAggregate.cs) shares the issuer/nonce check with command admission and reuses the authenticated-field and retention checks. Command routing, retry time handling, populated comparison and schemas are unchanged.

## Plan Change Log

Review strengthened rejection replay verification. The approved scope and production code remain unchanged.

## Review Triage Log

BMAD quick review found one medium issue, with zero high, low, false or uncertain findings.

- R8, R13 — Patched. `AssertRejectionPreservesState` applied the original command rejection directly, so the tests could miss a lost reason during serialization. It now round-trips both `InvalidRegistration` and `ReplayConflict` through JSON, checks the restored reason, applies that event and compares state JSON. No findings were deferred.

## Verification

Run the [story matrix](story-reject-malformed-first-seen-events-on-empty-replay-state.md#verification) using [Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts. Require only malformed first writes to fail on baseline. Compare focused case names and arguments across both phases and the full Domain suite. Require nonempty green reports with no failures, skips, runner errors or unrun cases.

### Local results

Evidence is in `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-19-empty-replay/run.ZpGA1a9f`. The top-level pair isolates the story changes on the baseline revision. The `checkout/` pair includes the existing Story 5.18 test edits. Each pair uses identical test sources between phases.

| Debug/source phase | Passed | Failed | Skipped | Runner errors | Unrun |
| --- | ---: | ---: | ---: | ---: | ---: |
| Baseline focused | 82 | 81 | 0 | 0 | 0 |
| Fixed focused | 163 | 0 | 0 | 0 | 0 |
| Fixed full Domain | 1,455 | 0 | 0 | 0 | 0 |

Both pairs produced these results. All 81 baseline failures showed a stored object replacing a null registration. They comprised 45 blank identifiers and 36 empty-object, digest or time cases. Both focused runs and the full suite matched by case name and arguments. All four builds had zero warnings and errors. Preparation reported the nonblocking HXW011 Platform tag advisory. No Live gate changed.

The run retains `run-phase.sh`, command logs, revisions, pins, diffs, source and assembly hashes, preparation receipts, build and test logs, exit codes, xUnit XML and `verify.py`. For reproduction, copy the script, verifier, baseline revision and isolated C# inputs into a fresh evidence directory under the same story root. From the module root, run `run-with-temp bash "$evidence/run-phase.sh" red` followed by `python3 "$evidence/verify.py" red`. Repeat both with `green` after confirming the baseline failures.
