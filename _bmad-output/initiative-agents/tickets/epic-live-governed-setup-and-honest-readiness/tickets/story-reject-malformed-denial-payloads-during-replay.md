---
id: 21
type: story
title: "Reject malformed denial payloads during replay"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day-plan.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-facts.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: [20]
refined: true
hitl: false
risk: medium
---

# Reject malformed denial payloads during replay

## Description

An unknown denial reason can enter a daily log during replay and invalidate a legitimate retry. The Agents Runtime Maintainer needs recovery to stop before a malformed first record or same-day append changes the log.

## Requirements

These rules cover incoming `SecurityEventRecorded` events after the null-event and null-index checks. A missing observation or ID prevents lookup. Resolve existing IDs as before. Only unseen IDs proceed through Story 5.20’s daily scope check and then the remaining payload checks.

A valid ID consists of exactly 64 lowercase ASCII hexadecimal digits, optionally prefixed once with `security-observation-`. A valid HMAC consists of exactly 64 ASCII hexadecimal digits in either case.

- **R10 — Missing observation.** IF `Observation` is absent or null, THEN the fold shall stop replay before lookup.
- **R10 — Missing ID.** IF `SecurityObservationId` is absent or null, THEN the fold shall stop replay before lookup.
- **R10 — Reason.** IF `ReasonCode` falls outside the six exact command reasons, THEN the fold shall stop replay before insertion.
- **R10 — Identity.** IF `SecurityObservationId` fails the ID format rule, THEN the fold shall stop replay before insertion.
- **R10 — Digest.** IF `UntrustedFieldsHmac` fails the HMAC format rule, THEN the fold shall stop replay before insertion.
- **R10 — Key version.** IF `DigestKeyVersion` is null, empty or whitespace, THEN the fold shall stop replay before insertion.
- **R8 — Disclosure.** WHEN a payload check stops replay, the fold shall throw `InvalidOperationException` with one fixed content-free message distinct from existing replay errors.
- **R13 — Evidence.** WHEN replay stops, the fold shall preserve the original index with every entry unchanged.
- **R13 — Recording.** WHEN a valid new observation establishes or matches the daily scope, the fold shall store the original once under its exact ID.
- **R13 — Retry.** WHEN the original command retries against the preserved valid log, the aggregate shall return a no-op with zero events.

## Invariants & Boundaries

- C1 — tenant scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence only.
- Keep the private daily fold pure. Preserve command validation, rejection replay, existing-ID equality (including same-instant timestamp comparisons), routing and schemas. Keep the existing scope checks on stored entries. Leave other stored facts and index keys to command validation.
- No normalization, repair, skipping, synthetic rejection, digest key lookup, HMAC recomputation, stream authentication, spool or host changes. All [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) remain. No Live, Full, Phase 0 or owner qualification.

## Verification

Round-trip events and snapshots through JSON. For each **Stop**, require exactly `InvalidOperationException` with the same message across distinct inputs, free of event and snapshot values. Compare serialized state, count, index identity and every original entry reference. Never continue failed recovery. Check commands independently against the preserved state.

| Case | Input | Expected result |
| --- | --- | --- |
| R8, R10, R13 · Deferred finding | Restore a valid `tenant-a` original. Replay a distinct ID on the same UTC day with reason `unknown`. | **Stop**. Only the original remains. Its exact command retry emits zero events. |
| R10 · Missing data | Omit `Observation` or set it to null. Separately omit the ID or set it to null on an otherwise valid observation. | **Stop** without a null dereference or dictionary argument error. |
| R10 · Reason | Missing, null, empty, whitespace, unknown, case-changed or padded reason. | **Stop**. |
| R10 · ID | Empty, whitespace, raw text, wrong or repeated prefix, 63 or 65 digits, uppercase hex, non-ASCII digit or nonhex final character. Exercise bare and prefixed IDs. | **Stop**. |
| R10 · Digest and version | Missing, null, short (63), long (65), non-ASCII or final nonhex HMAC. Separately omit the version or use null, empty or whitespace. | **Stop**. |
| R8, R13 · Valid controls | New state, omitted index or empty index, then another ID later that day. Cover `tenant-a` and `system`, bare and prefixed forms of the same digest, mixed-case HMAC and nonblank versions. | One unchanged observation per exact ID. Exercise all six reasons below. Exact duplicate preserves the first instance. |
| R8, R10 · Precedence | Null event, explicitly null index with missing payload, changed facts for a known ID (including unknown reason), or foreign tenant/day with unknown reason on a new ID. | Respectively `ArgumentNullException`, unavailable index, history conflict or `Security observation daily scope is invalid.` Preserve [Story 5.20’s diagnostics](story-keep-replayed-denials-in-one-tenant-and-utc-day.md#verification) and state. |
| R13 · Existing ID | Directly seed an unknown reason, then replay an identical record or independently change its reason. | Duplicate preserves the original reference. Changed facts raise the existing history conflict. Neither changes the snapshot. |
| R13 · Restored history | Seed an unknown reason alongside a valid original directly before JSON restoration. Replay a valid third ID in the same scope, then retry the original command. | Replay adds the third observation once without changing either prior entry. The command still yields only `InvalidObservation`. Rejection replay preserves the state. |
| R13 · Valid commands | Valid restored log, then same-scope append, exact retry or changed valid reason. | One recording, no-op or only `ObservationConflict` respectively. Rejection replay leaves state unchanged. |

Run each payload defect alone against empty and valid populated logs. Keep scope valid wherever present. Accept exactly `invalid-tag`, `scope-mismatch`, `unknown-principal`, `stale-authority`, `replay-conflict` and `unavailable-owner`.

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Story 5.13’s Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`.

1. On unchanged production code, run `SecurityEventLogTests` with the revised cases. Show the unknown reason enters the log and makes the original retry return `InvalidObservation`. Distinguish other insertions from missing observation or ID failures. Only **Stop** cases may fail.
2. Repeat the same cases after the fix, then run the full `Hexalith.Agents.Tests` project. Require nonempty passing xUnit reports with zero skips, unrun cases or runner errors.
3. Save revision, hashes, commands, preparation receipts, logs, exit codes and XML in fresh directories under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-21-denial-replay-payloads`.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, R8, R10, R13, Constraints and December 20 decisions
- baseline — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day-plan.md, Code Review
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day.md, Verification
- command facts — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-facts.md, Verification
- ID checks and build — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md, Requirements and Debug/source commands
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Decision: 2026-12-20 — Supersede the incoming acceptance in `RecordedReplayPreservesUnknownReason` at `7ea793b`. Keep its corrupt-snapshot command refusal as an independent control. Missing observation and ID checks must observe the fold’s exception without dereferencing missing data in the assertion.
- Medium risk because one malformed observation can invalidate every original retry in the daily log.
