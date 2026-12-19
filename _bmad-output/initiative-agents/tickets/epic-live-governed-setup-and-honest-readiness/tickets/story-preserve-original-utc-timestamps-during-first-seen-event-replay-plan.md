---
title: Preserve original UTC timestamps during first-seen event replay
type: bugfix
ticket: 17
created: '2026-12-19'
status: built
baseline_revision: '2962859a0d05ece97d3e62a332c87cb8e2323f96'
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
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

A second first-seen event can replace either UTC offset while preserving the instant. That makes a legitimate retry fail recovered-state validation.

Store the exact first registration. Accept an independently restored duplicate unchanged. If a recorded event changes any of the six authenticated fields, either instant or either offset, throw `InvalidOperationException` with the message `Replay history conflicts with the original registration.` Preserve the full state JSON on conflict.

After recovery, a matching command must still produce a no-op with zero events regardless of verifier-local times. Changing only the target tenant on the same stream must produce exactly one `TrustedEnvelopeReplayRejected` with reason `ReplayConflict`. Preserve the original JSON through handling and rejection replay.

Keep the private system stream keyed by issuer and delivery nonce. Preserve command validation, the 604,800-second UTC interval and all event and snapshot schemas. Exclude normalization, snapshot repair, external calls and Live qualification. All existing holds remain in force.

</frozen-after-approval>

## Implementation Notes

The change fits one guard in `TrustedEnvelopeReplayState.Apply` and the existing `TrustedEnvelopeReplayTests` fixtures. Record equality already covers the authenticated fields and instants. Only recorded events require both offsets to match.

The new tests reproduced all three offset overwrites on the original fold. The exact duplicate and the other 37 controls passed. The fold now assigns only on first use and checks both offsets before accepting a duplicate. The command handler and schemas are unchanged.

The same test source passed all 41 focused cases and all 1,333 Domain cases with zero skips. The Debug/source build had zero warnings and errors. The module has no AppHost, and this verification covers local replay only.

## Plan Change Log

## Review Triage Log
Quick review found no issues against R8, R10, R13 or the four invariants. No findings were deferred.

## Verification

- Follow the [Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts. Keep the commands, revision, source hashes, preparation receipts, logs and XML under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-17-first-seen-replay`.
- On the baseline show the passing exact duplicate and the overwrites for +01:00 on first seen, −01:00 on retention and both together. After the fix verify the [replay matrix](story-preserve-original-utc-timestamps-during-first-seen-event-replay.md#verification) including one-tick shifts separately and together. Require nonempty `TrustedEnvelopeReplayTests` and full `Hexalith.Agents.Tests` reports with zero failures and skips.
