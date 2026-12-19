---
id: 17
type: story
title: "Preserve original UTC timestamps during first-seen event replay"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
after: [14]
refined: true
hitl: false
risk: medium
---

# Preserve original UTC timestamps during first-seen event replay

## Description

The Agents Runtime Maintainer will protect the original UTC registration when replaying `TrustedEnvelopeFirstSeen`. A conflicting event must stop recovery without corrupting the evidence needed to recognize a legitimate retry.

## Requirements

- **R13 — First event.** WHEN a valid first-seen event reaches empty state, the fold shall store its exact registration.
- **R13 — Exact duplicate.** WHEN all recorded fields match, including both offsets, the fold shall accept replay without changing serialized state.
- **R10 — Offset conflict.** IF a recorded event changes either timestamp’s offset at the same instant, THEN the fold shall raise the history conflict.
- **R10 — Other conflicts.** IF a recorded event changes any authenticated field or either instant, THEN the fold shall raise the history conflict.
- **R13 — Preserve evidence.** WHEN replay stops on a history conflict, the fold shall leave serialized state unchanged.
- **R13 — Matching command.** WHEN a valid retry matches all authenticated fields, the fold shall return a no-op regardless of verifier-local timestamps.
- **R8 — Changed tenant.** IF a valid retry changes only the target tenant, THEN the fold shall reject it as `ReplayConflict`.
- **R13 — Preserve retry evidence.** WHEN handling either retry or replaying its rejection, the fold shall preserve the original serialized state.

## Invariants & Boundaries

- C1 — issuer and nonce scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence limits.
- Limit the new check to recorded events replayed against a valid registration. Keep the private `system` stream keyed by issuer and delivery nonce. Preserve Story 5.14 command validation, UTC retention and event and snapshot schemas.
- No normalization, snapshot repair, external calls or Live qualification. All existing holds remain in force.

## Verification

Apply a valid event with UTC `FirstSeenAt` and `RetainUntil` 604,800 seconds apart. Save the full state JSON. Restore a fresh copy for each replay case. Compare serialized state exactly so an offset change cannot pass an instant-only check.

The history conflict is `InvalidOperationException` with exactly `Replay history conflicts with the original registration.`

| Case | Input | Expected result |
| --- | --- | --- |
| R13 · First and duplicate | Apply the first event to empty state. Replay an independently deserialized copy after restoration. | The first registration matches the event’s registration JSON. The duplicate succeeds with identical state JSON. |
| R10, R13 · Equal instants | Keep authenticated fields and both instants fixed. Change only the first offset to `+01:00`, only the retention offset to `-01:00`, then both together in separate cases. | All three raise the history conflict. State JSON matches the original after each exception. |
| R10, R13 · Other differences | Change one authenticated field at a time, including the target tenant and digest. Separately shift each UTC instant by one tick, then shift both together. | Each raises the same history conflict with unchanged state JSON, even when the retention interval stays valid. |
| R13 · Retry after conflict | After each offset conflict, restore the preserved state. Submit a matching command with the same offset variation as the conflicting event. | No-op with zero events and unchanged state JSON. |
| R8, R13 · Tenant isolation | On that same stream, change only the retry’s target to another valid tenant. Replay the rejection. | Only one `TrustedEnvelopeReplayRejected` with reason `ReplayConflict`. State JSON remains identical after handling and after rejection replay. |

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and the [Story 5.14 Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands). Use separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`. Set the evidence directory for both runs to `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-17-first-seen-replay`.

On the baseline, demonstrate all three offset overwrites and the passing exact duplicate. After the fix, require nonempty, passing `TrustedEnvelopeReplayTests` and full `Hexalith.Agents.Tests` reports with zero skips. Retain the commands, revision, source hashes, preparation receipts, logs and XML outside the temporary workspace.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13 and Notes
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md, Requirements and Verification
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Decision: 2026-12-19 — Approved the local replay requirements and verification for a separate build. Story 5.14, recovered replay records, is the sole prerequisite and is complete.
- Medium risk because replacing UTC evidence with a nonzero offset causes later valid deliveries to fail recovered-state validation.
