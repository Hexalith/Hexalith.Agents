---
title: 'Stop first-seen replay on a null registration'
type: bugfix
ticket: 18
created: '2026-12-19'
status: built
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

Routed `oneshot` (`auto`): the fix is a single null guard in `src/Hexalith.Agents/TrustedEnvelopeReplay/TrustedEnvelopeReplayState.cs` plus focused regression tests in `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs`.

Added an early null check on `item.Registration` in `TrustedEnvelopeReplayState.Apply(TrustedEnvelopeFirstSeen)` right after `ArgumentNullException.ThrowIfNull(item)`, throwing `InvalidOperationException("First-seen replay event registration is missing.")` on both empty and populated state without mutating `Registration` or altering the `Replay history conflicts with the original registration.` path. `TrustedEnvelopeReplayAggregate`, contracts, and schemas are unchanged.

Added 22 new xUnit test cases in `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs` covering all Story 5.18 verification rows: 9 empty-state cases (`new`, `{}`, `{"Registration":null}` × `{}`, `{"Registration":null}`, direct null), 9 populated-state cases (`original`, distinct `alternate`, and `corrupt-non-utc` × `{}`, `{"Registration":null}`, direct null, verifying content-free message, unchanged JSON/reference, and no snapshot repair), and 4 null-event (`ArgumentNullException`) + rejection-replay preservation cases across empty and populated states.

Retained Debug/source verification under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-18-null-registration-replay` across two separate `run-with-temp bash` sessions (`/tmp/hexalith-job.AFseytLD` for `red`, `/tmp/hexalith-job.USjwQpg3` for `green`) at baseline `ce02841b486b9fe051e447487040a6db213cf4b9` (`mode: source`, `mappingHash: fee59e6d3a01d5c5a034ccb1cce9bef0b67690c6fd4a3b678497de3b0eeaebed`, non-blocking `HXW011` Platform-tag advisory, 0 build warnings/errors):
- `red.xml` (`TrustedEnvelopeReplayState.cs` SHA-256 `64d9835e...`, `TrustedEnvelopeReplayTests.cs` SHA-256 `f2acf2ef...`): 79 total, 61 passed, 18 failed, 0 skipped — all 9 empty-state cases silently succeeded and all 9 populated-state cases raised the history-conflict message.
- `green.xml` & `domain.xml` (`TrustedEnvelopeReplayState.cs` SHA-256 `f65b2006...`, `TrustedEnvelopeReplayAggregate.cs` SHA-256 `343d0454...`, `TrustedEnvelopeReplayTests.cs` SHA-256 `f2acf2ef...`): 79/79 focused `TrustedEnvelopeReplayTests` and 1,371/1,371 full `Hexalith.Agents.Tests` passed with 0 failures and 0 skips. Local replay verification only; all Live and dependency holds remain unchanged.

## Plan Change Log

## Review Triage Log

Quick review (`quick`) found 0 issues (0 high, 0 medium, 0 low, 0 false, 0 maybe-false) against R8, R10, R13, C1, C3, C4, and C5. No findings were deferred.

## Verification

- Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and the [Story 5.14 Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`. Retain commands, revision, source hashes, preparation receipts, logs, and xUnit XML under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-18-null-registration-replay`.
- Baseline (`phase=red`): demonstrate that `TrustedEnvelopeFirstSeen` deserialized from `{}` and `{"Registration":null}` (plus direct null registration) silently succeed on empty state (`new`, `{}`, `{"Registration":null}`) and raise the history-conflict message (`Replay history conflicts with the original registration.`) on populated state.
- Post-fix (`phase=green`): require nonempty, passing `TrustedEnvelopeReplayTests` and full `Hexalith.Agents.Tests` XML reports with zero failures and zero skips, covering all rows of the [Story 5.18 verification matrix](story-stop-first-seen-replay-on-a-null-registration.md#verification).
