---
id: 18
type: story
title: "Stop first-seen replay on a null registration"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/deferred-work.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
after: [17]
refined: true
hitl: false
risk: medium
---

# Stop first-seen replay on a null registration

## Description

Deserializing a malformed `TrustedEnvelopeFirstSeen` event with an omitted or null registration currently succeeds silently on empty state, leaving the stream open to later registration. The Agents Runtime Maintainer will make the private replay fold stop deterministically whenever a replayed first-seen event has a null registration.

## Requirements

- **R10 — Reject null registration on empty state.** IF a first-seen event with a null registration reaches empty state, THEN the fold shall throw `InvalidOperationException`.
- **R10 — Reject null registration on populated state.** IF a first-seen event with a null registration reaches populated state, THEN the fold shall throw `InvalidOperationException`.
- **R8 — Protect replay details.** WHEN replay stops on a null registration, the fold shall report a fixed, content-free message distinct from the history-conflict message.
- **R13 — Preserve empty state.** WHEN replay stops on a null registration against empty state, the fold shall leave serialized state unchanged.
- **R13 — Preserve populated state.** WHEN replay stops on a null registration against populated state, the fold shall leave serialized state unchanged.
- **R13 — Record valid first event.** WHEN a valid first-seen event reaches empty state, the fold shall store its exact registration.
- **R13 — Accept exact duplicate.** WHEN a non-null first-seen event matches populated state including both offsets, the fold shall leave serialized state unchanged.
- **R10 — Preserve history conflict.** IF a non-null first-seen event differs from populated state in facts, instants, or offsets, THEN the fold shall raise the history conflict.
- **R13 — Preserve rejection replay.** WHEN replaying a trusted-envelope rejection event, the fold shall leave serialized state unchanged.

## Invariants & Boundaries

- C1 — issuer and nonce scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence limits.
- Keep the private `system` stream keyed by issuer and delivery nonce pure and content-free. Preserve `ArgumentNullException` for a null event argument, Story 5.14 command validation, Story 5.17 exact-offset conflict checks, and existing event and snapshot schemas.
- Limit this slice to null-registration validation on `TrustedEnvelopeFirstSeen` replay. Do not add full field validation for non-null registrations on empty-state event replay, snapshot repair, normalization, external calls, or Live qualification. All [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) remain in force.

## Verification

| Case | Input | Expected result |
| --- | --- | --- |
| R10, R8, R13 · Empty state | Restore empty state (`new`, `{}`, and `{"Registration":null}` snapshots). Replay `TrustedEnvelopeFirstSeen` deserialized from `{}` and `{"Registration":null}`, plus direct null registration. | Throws `InvalidOperationException` with a fixed, content-free message distinct from `Replay history conflicts with the original registration.`. Serialized state JSON stays identical. |
| R10, R8, R13 · Populated state | Restore distinct valid UTC snapshots (varying issuer, nonce, tenant, logical command ID, key version, and digest) and separately a corrupt non-UTC snapshot. Replay `TrustedEnvelopeFirstSeen` deserialized from `{}` and `{"Registration":null}`. | Throws the exact same fixed, content-free `InvalidOperationException` as empty state, distinct from the history-conflict message and containing no snapshot field values. Serialized state JSON and original `Registration` reference stay identical; no snapshot repair occurs. |
| R13 · Null event and rejection | Replay a null first-seen event argument, and separately replay `TrustedEnvelopeReplayRejected` over empty and populated state. | Null event throws `ArgumentNullException`. Rejection replay succeeds with unchanged serialized state JSON. |
| R13 · Valid first and duplicate | Apply a valid UTC `TrustedEnvelopeFirstSeen` to empty state, restore from JSON, and replay an independently deserialized duplicate. | First event stores exact registration JSON. Duplicate succeeds with identical state JSON and retains the original `Registration` reference. |
| R10, R13 · Conflicts and retries | Replay a non-null first-seen event changing facts, instants, or offsets over populated state, then submit matching and changed-tenant commands. | History conflicts throw `InvalidOperationException` with `Replay history conflicts with the original registration.` and leave state JSON unchanged. Matching command returns no-op; changed-tenant retry emits one `ReplayConflict` rejection with unchanged state JSON. |

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and the [Story 5.14 Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands). Use separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`. Set the evidence directory for both runs to `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-18-null-registration-replay`.

On the baseline, demonstrate that `{}` and `{"Registration":null}` silently succeed on empty state and raise the history-conflict message on populated state. After the fix, require nonempty, passing `TrustedEnvelopeReplayTests` and full `Hexalith.Agents.Tests` reports with zero skips. Retain the commands, revision, source hashes, preparation receipts, logs, and XML outside the temporary workspace.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13, Constraints, and Notes
- finding — _bmad-output/initiative-agents/deferred-work.md, Story 5.17 code review dated 2026-12-19
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md, Requirements and Verification
- sibling pattern — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md, Debug/source commands
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Risk is medium because silently accepting a null-registration first-seen event leaves stream state empty and allows later events or commands to overwrite replay history.
- Decision: 2026-12-19 — Approved the local replay requirements, medium risk, and verification for a separate build. A null registration stops `TrustedEnvelopeFirstSeen` replay on both empty and populated state with a fixed, content-free `InvalidOperationException` distinct from `Replay history conflicts with the original registration.`, leaving exact wording to implementation and serialized state unchanged.
