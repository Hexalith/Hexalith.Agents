---
id: 19
type: story
title: "Reject malformed first-seen events on empty replay state"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-first-seen-replay-on-a-null-registration.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
after: [18]
refined: true
hitl: false
risk: medium
---

# Reject malformed first-seen events on empty replay state

## Description

The Agents Runtime Maintainer needs recovery to stop before a malformed `TrustedEnvelopeFirstSeen` event becomes the original registration. After Story 5.18’s missing-registration check, the local fold will apply the existing first-registration rules to non-null facts on empty state.

## Requirements

These rules apply only when the stored registration is null and the event carries a non-null registration. Blank means null, empty or whitespace-only.

- **R8 — Stream identity.** IF `Issuer` or `DeliveryNonce` is blank, THEN the fold shall throw `InvalidOperationException`.
- **R10 — Authenticated fields.** IF `TargetTenantId`, `LogicalCommandId` or `SigningKeyVersion` is blank, THEN the fold shall throw `InvalidOperationException`.
- **R10 — Digest.** IF `CanonicalAndTagDigest` fails the 64-character ASCII hexadecimal rule, THEN the fold shall throw `InvalidOperationException`.
- **R10 — Timestamps.** IF either `FirstSeenAt` or `RetainUntil` is default or has a nonzero offset, THEN the fold shall throw `InvalidOperationException`.
- **R10 — Retention.** IF the interval from `FirstSeenAt` to `RetainUntil` differs from 604,800 seconds, THEN the fold shall throw `InvalidOperationException`.
- **R8 — Safe failure.** WHEN malformed facts stop replay, the fold shall report one fixed content-free message distinct from missing-registration and history-conflict messages.
- **R13 — Preserve evidence.** WHEN malformed facts stop replay, the fold shall preserve the exact serialized empty state.
- **R13 — First event.** WHEN all first-registration rules pass, the fold shall store the exact registration without normalization.

## Invariants & Boundaries

- C1 — issuer and nonce scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence limits.
- Keep the private `system` stream keyed by issuer and delivery nonce. Replay has no command envelope to check against a stream key. Preserve command validation, routing, schemas, populated-history comparison and rejection replay. No snapshot repair, external calls or Live qualification.
- All [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) remain in force.

## Verification

Round-trip each event through JSON. For each identity, digest and bounds case use fresh empty state (new, restored from `{}`, and restored from `{"Registration":null}`). Compare serialized state immediately before and after replay. **Malformed** below means an `InvalidOperationException` with the same fixed message across all defects. Assert that it contains no event values and differs from both existing messages below. The stored registration stays null and the state JSON stays identical.

| Case | Input | Expected result |
| --- | --- | --- |
| R8, R10, R13 · Identity | Set each of the five identity fields separately to null, empty and whitespace-only values. Also replay `{"Registration":{}}`. | Malformed. |
| R10, R13 · Digest | Null, 63 or 65 hex characters, or 64 characters including a non-hex letter or a non-ASCII digit. | Malformed. |
| R10, R13 · Bounds | Default first with end seven days later, default end, either offset changed at equal instants, or retention short or long by one tick. | Malformed. |
| R13 · Valid first and duplicate | Nonblank fields, 64 ASCII hex characters in lower, upper and mixed case, nondefault UTC bounds exactly seven days apart. Restore and replay an independent copy. | First registration matches event JSON exactly. Duplicate preserves state JSON and stored reference. |
| R8, R10 · Earlier guards | On empty and populated state, replay a null event argument, then separately an event with omitted or null registration. | `ArgumentNullException` for the argument. Otherwise `InvalidOperationException` with `First-seen replay event registration is missing.` State stays unchanged. |
| R10, R13 · Populated history | Against a valid snapshot, change a field, instant or offset, including a malformed digest. Against a corrupt non-UTC snapshot, replay its exact duplicate and separately its UTC correction. | Exact duplicate preserves history. Every difference throws `InvalidOperationException` with `Replay history conflicts with the original registration.` JSON and reference stay unchanged. |
| R8, R13 · Commands | Retry valid history with changed verifier times, then a different target tenant. Retry corrupt history. Replay each rejection. | Matching retry returns no-op with zero events. The other retries return one rejection each, `ReplayConflict` and `InvalidRegistration` respectively. State JSON stays unchanged throughout. |

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Story 5.14’s Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands). Replace its evidence path with a fresh run directory under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-19-empty-replay`. Use separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`.

With the same tests in both phases, prove only malformed empty-state cases fail on the baseline because the fold stores them. After the fix, require identical focused case names and arguments, all passing in both `TrustedEnvelopeReplayTests` and the full `Hexalith.Agents.Tests` suite. Require nonempty reports with zero skips, runner errors or unrun cases. Retain commands, revisions, source hashes, preparation receipts, logs, exit codes and xUnit XML outside the disposable workspaces.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, R8, R10, R13, Constraints and Notes
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-first-seen-replay-on-a-null-registration.md, Invariants & Boundaries
- populated history — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md, Verification
- registration rules — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md, Requirements and Debug/source commands
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-2 and AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Medium risk because accepting corrupt replay history can cause a later legitimate retry to fail recovered-state validation.
- Decision: 2026-12-19 — Product approved the local requirements, risk and verification for a separate build after Story 5.18. Leave the exact malformed-registration message to implementation.
