---
id: 23
type: story
title: "Verify denial retries after local EventStore recovery"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-replay-of-a-denial-id-stored-under-another-key.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: [22]
refined: true
hitl: false
risk: medium
---

# Verify denial retries after local EventStore recovery

## Description

When an acknowledgement is lost, the Agents Runtime Maintainer needs proof that a retry recognizes the original denial whether recovery starts from the first event or from a snapshot. The existing tests exercise the fold directly. This story verifies the same decisions through the EventStore command processor in memory.

## Requirements

- **R13 — Retry.** WHEN an exact retry matches an original in a valid recovered log, the daily log shall return a no-op with zero events.
- **R13 — Conflict.** IF a retry in a valid recovered log changes only the reason to another allowed value, THEN the daily log shall return only `SecurityEventRejected("ObservationConflict")`.
- **R13 — New ID.** WHEN a valid command introduces a distinct ID in a valid log for the same tenant and UTC day, the daily log shall return exactly one `SecurityEventRecorded` carrying the original command facts.
- **R8 — Partition.** IF a later recorded event introduces a new ID from another tenant or UTC day, THEN the processor shall stop recovery with the daily scope error before answering the retry.
- **R10 — Misplaced ID.** IF a valid same-scope event misses its exact key but matches an ID stored under another key, THEN the processor shall stop recovery with the misplaced-ID error before answering the retry.
- **R10 — Snapshot alone.** IF a retry reaches a snapshot with a mismatched key and no later events, THEN the daily log shall return only `SecurityEventRejected("InvalidObservation")`.
- **R13 — Preservation.** WHEN command processing returns or recovery stops, the processor shall preserve the serialized recovery input byte for byte.

## Invariants & Boundaries

- C1 — tenant and UTC day. C3 — exact-target availability. C4 — audit isolation. C5 — local evidence only.
- Add Domain regression tests for existing Agents behavior only. Preserve the private command, schemas, routing, comparison rules and [Story 5.22 precedence](story-stop-replay-of-a-denial-id-stored-under-another-key.md#requirements). Report any discrepancy with the failing case. Do not repair snapshots, change production behavior or implement EventStore plumbing.
- Use only synthetic content-free observations. Platform retains the spool, worker, credentials, conditional append and installed recovery proof. No service calls, real writes, host changes, Live, Full, Phase 0 or owner qualification. All [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) stand.

## Verification

Call `SecurityEventLogAggregate.ProcessAsync` locally with a serialized `RecordSecurityEvent` in its exact daily `CommandEnvelope`. Supply fresh `DomainServiceCurrentState` inputs with snapshot JSON as a `JsonElement` when present and ordered `EventEnvelope` records with JSON payload bytes. Exercise the real processor on each row. Direct `Handle` or `Apply` calls alone cannot establish recovery.

Record A and B on one UTC day with different valid reasons. Use bare and prefixed IDs for the same digest. Compare three histories at sequence 2 — events A then B, a snapshot of A plus event B, and a snapshot of A and B with no later event. Repeat for a named tenant and reserved `system`.

| Case | Input | Expected result |
| --- | --- | --- |
| R13 · Lost acknowledgement | Independently retry A and B on each history. Change only the reason to another valid reason on separate retries. | Both exact retries emit nothing. Each change yields only `ObservationConflict`. Replaying the rejection against a restored copy leaves both originals intact. |
| R13 · Append | Submit a valid third ID C on each history. Include its returned recording as sequence 3 in a fresh recovery, then retry C. | One recording with C unchanged. The recovered log contains A, B and C once each. Retrying C emits nothing. |
| R8 · Wrong partition | Keep snapshot A and the stream fixed. Change B’s payload tenant alone or move B to the next day with its matching UTC timestamp. Retry A. | Recovery stops with `Security observation daily scope is invalid.` |
| R10 · Misplaced ID | At sequence 2, put A under its own ID and B only under an unused key K. Supply B at sequence 3 with equal facts or another valid reason. Retry A. | Both stop with `Security observation ID is stored under another key.` |
| R10 · No later event | Independently retry A on that same misindexed snapshot without a later B. | Only `InvalidObservation`. Rejection replay preserves the wrong key and both originals. |

For each stop, assert the underlying `InvalidOperationException` and exact content-free message even if wrapped by the SDK. No command result is valid. Never resume a failed recovery. For every case compare snapshot JSON and event bytes before and after. Independently replay each successful history with its returned events into a fresh copy. Check the exact keys, expected count and every original field.

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Story 5.13’s Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) using separate `run-with-temp bash` sessions and fresh artifacts under `$TMPDIR`.

1. Capture the passing `SecurityEventLogTests` baseline before adding cases. Use only the commands from Story 5.13. Set the phases to `baseline` and `expanded` with the Story 5.23 evidence root below. Both runs must pass.
2. Run the expanded `SecurityEventLogTests` class and the entire `Hexalith.Agents.Tests` project. Confirm every prior case remains, each new scenario ran and both XML reports have zero failures, skips, unrun cases or runner errors.
3. Save revisions, dependency pins, source hashes, commands, preparation receipts, logs, exit codes and XML in fresh directories under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-23-denial-recovery`.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, R8, R10, R13 and Constraints
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30 denial recording and lost acknowledgement
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- ownership — _bmad-output/initiative-agents/spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md, Active delivery disposition CAP-6 and Constraints
- daily scope — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day.md, Verification
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-replay-of-a-denial-id-stored-under-another-key.md, Requirements and Verification
- command controls — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md, Verification and Debug/source commands
- build — CONTRIBUTING.md, Build and test

## Notes

- Medium risk because an incorrect recovery decision could acknowledge missing audit evidence or record one denial twice.
