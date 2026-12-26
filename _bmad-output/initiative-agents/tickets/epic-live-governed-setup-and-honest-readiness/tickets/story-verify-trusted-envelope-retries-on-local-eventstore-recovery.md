---
id: 24
type: story
title: "Verify trusted envelope retries on local EventStore recovery"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-first-seen-events-on-empty-replay-state.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md
  - CONTRIBUTING.md
after: [19]
refined: true
hitl: false
risk: medium
---

# Verify trusted envelope retries on local EventStore recovery

## Description

After a lost acknowledgement, the Agents Runtime Maintainer needs proof that a delivery cannot renew its original registration or reuse the same nonce for a different tenant. The existing tests exercise the replay rules directly. Verify the decisions through the in-process EventStore command processor when it reconstructs the registration from events or a JSON snapshot.

## Requirements

- **R13 — First delivery.** WHEN a valid registration reaches an empty stream, the processor shall emit exactly one `TrustedEnvelopeFirstSeen` containing the command facts unchanged.
- **R13 — Lost acknowledgement.** WHEN all authenticated fields match a valid recovered registration, the processor shall return a zero-event no-op regardless of the retry’s verifier-local timestamps.
- **R8 — Nonce reuse.** IF a retry on the same issuer and nonce changes the target tenant, logical command ID, signing-key version or digest to another valid value after valid recovery, THEN the processor shall return only `TrustedEnvelopeReplayRejected("ReplayConflict")`.
- **R8 — Foreign registration.** IF a snapshot with no later events holds a registration for another issuer or nonce, THEN the processor shall return only `TrustedEnvelopeReplayRejected("InvalidRegistration")`.
- **R10 — Invalid snapshot.** IF a snapshot with no later events holds a registration with invalid authenticated fields or retention bounds, THEN the processor shall return only `TrustedEnvelopeReplayRejected("InvalidRegistration")` before comparing retry facts.
- **R10 — Missing registration.** IF a first-seen event lacks a registration, THEN the processor shall stop recovery with the missing-registration error.
- **R10 — Malformed first event.** IF a non-null malformed registration reaches empty state during replay, THEN the processor shall stop recovery with the malformed-registration error.
- **R10 — Contradictory history.** IF a later first-seen event carries a non-null registration that differs from the original in any field, instant or offset, THEN the processor shall stop recovery with the history-conflict error.
- **R13 — Original evidence.** WHEN replay encounters an exact duplicate first-seen event, the processor shall retain the original registration unchanged.
- **R13 — Preservation.** WHEN processing returns or recovery stops, the processor shall preserve the serialized recovery inputs byte for byte.

## Invariants & Boundaries

- C1 — issuer and nonce scope. C3 — exact-target availability. C4 — audit isolation. C5 — local evidence only.
- Limit delivery to Domain regression tests using synthetic, content-free facts. Preserve production behavior, schemas, routing and dependencies. Report any discrepancy with the failing case. Never normalize or repair history.
- Only the private registrar may append a first-seen event. This story performs no writes, signature checks, credential use, service calls or target dispatch. It supplies no proof of persistence, concurrency or installed recovery. No Live, Full, or owner qualification; existing fail-closed guards and `RQ-R0`/`RQ-R1` = NOT READY under the [2026-12-26 Staged V1 Scope Amendment](../../../scope-amendment-2026-12-26-staged-v1-claim-check.md) stand.

## Verification

Call `TrustedEnvelopeReplayAggregate.ProcessAsync` with a serialized `RegisterTrustedEnvelopeFirstSeen` in a `CommandEnvelope` on the reserved `system` tenant, domain `trusted-envelope-replay`, keyed by issuer and delivery nonce. Keep the stream fixed throughout. Give each call fresh `DomainServiceCurrentState` with matching sequence numbers, a `JsonElement` snapshot when present and ordered `EventEnvelope` records with JSON payload bytes. Direct calls to `Handle` or `Apply` alone cannot establish recovery.

Register A for `tenant-a` with a 64-character ASCII hex digest and nondefault UTC bounds exactly 604,800 seconds apart. Use the actual returned event as sequence 1 and derive the snapshot from that event. Compare event-only recovery, a snapshot at 1 alone and that snapshot with a synthetic exact duplicate at 2. The duplicate tests replay tolerance only.

| Case | Input | Expected result |
| --- | --- | --- |
| R13 · First use | Submit A with no snapshot or events. | One first-seen event. Replaying it restores every field of A, including both UTC offsets. |
| R13 · Retry | On each of the three histories, retry A unchanged, then independently with both times one hour later, both default or both offset by +01:00 at the same instants. | Every retry emits nothing. The original retention deadline stays fixed. |
| R8 · Changed delivery | On each history, vary one valid command field at a time. Use `tenant-b` as the target, a different logical ID, a different key version or a different valid digest. | One `ReplayConflict` rejection per retry. |
| R8, R10 · Snapshot alone | Separately change the case of the stored issuer or nonce, shorten the digest to 63 characters or shorten retention by one tick. For each snapshot retry A and independently retry with a different target. | One `InvalidRegistration` rejection in every case. |
| R10 · Missing | Retry A with event payload `{}` or `{"Registration":null}`, first at sequence 1 and separately after snapshot A. | Stop with `First-seen replay event registration is missing.` |
| R10 · Malformed | Retry A with a 63-character digest in the first event at sequence 1. | Stop with `First-seen replay event registration is malformed.` |
| R10 · Conflict | After snapshot A, vary the next event one way at a time. Change the target, shorten the digest to 63 characters, shift both UTC times by one tick, or change either offset alone at the same instant. Retry A. | Stop with `Replay history conflicts with the original registration.` |

Compare snapshot JSON and event payload bytes before and after every call, including stops. Each stop requires the exact underlying `InvalidOperationException` and message, even if wrapped. Accept no command result. Never resume failed recovery.

For every returned result, independently restore a fresh copy from the serialized history. Round-trip each returned event through JSON and apply it to that copy only. Verify each rejection reason after deserialization. Every retry must leave the complete original registration JSON unchanged, including offsets and any corrupt values. No retry may emit a first-seen event.

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Story 5.14’s Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`. Use only the commands from Story 5.14. Set the phases to `baseline` and `expanded` and use fresh evidence directories under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-24-trusted-envelope-recovery`. Both phases must pass.

1. Capture the passing `TrustedEnvelopeReplayTests` baseline before adding cases.
2. Run the expanded class and the entire `Hexalith.Agents.Tests` project. Check names, arguments and counts against the baseline. Require every old and new case in both nonempty reports with zero failures, skips, unrun cases or runner errors.
3. Retain revisions, direct dependency pins, source and contract hashes, commands, preparation receipts, logs, exit codes and xUnit XML outside the disposable workspaces.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, R8, R10, R13 and Constraints
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-2 and AD-30 replay registration
- scope — _bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md, Section 1 (`RQ-R0` trusted-envelope replay admission) and Section 4 (binding guardrails)
- ownership — _bmad-output/initiative-agents/spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md, Active delivery disposition CAP-5 and Constraints
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-first-seen-events-on-empty-replay-state.md, Requirements and Verification
- command decisions — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md, Verification and Debug/source commands
- recorded offsets — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay.md, Verification
- build — CONTRIBUTING.md, Build and test

## Notes

- Medium risk because an incorrect recovery decision could extend the replay window or acknowledge a delivery for the wrong tenant.
- Decision: 2026-12-26 — Retained and prioritized first inside `RQ-R0` (immediate `ready_to_start`): hardens `TrustedEnvelopeReplayAggregate` processor recovery ahead of Story `5.26` live unbundled `RQ-R0` replay qualification with zero external blockers and all 10 atomic EARS requirements unchanged.
