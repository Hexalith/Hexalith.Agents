---
id: 15
type: story
title: Stop denial replay on an explicitly null index
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/deferred-work.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: [13]
refined: true
hitl: false
risk: medium
---

# Stop denial replay on an explicitly null index

## Description

A recorded denial can arrive during recovery before the next command reaches the Story 5.13 guard. The Agents Runtime Maintainer will make the private daily log stop deterministically when the snapshot explicitly sets `Observations` to null.

## Requirements

- **R10 — Stop recovery.** IF a valid `SecurityEventRecorded` follows an explicitly null index, THEN the fold shall throw `InvalidOperationException` before applying the event.
- **R8 — Protect denial details.** WHEN replay fails on a null index, the fold shall report a fixed, content-free message distinct from the contradictory-history diagnostic.
- **R13 — Preserve evidence.** WHEN replay fails on a null index, the fold shall preserve the serialized state.
- **R10 — Preserve command refusal.** IF a valid command reaches an explicitly null index, THEN the fold shall reject it as `InvalidObservation`.
- **R13 — Preserve rejection replay.** WHEN replaying `SecurityEventRejected`, the fold shall preserve the serialized state.
- **R13 — Record once.** WHEN replaying a new observation into a valid same-scope index, the fold shall add one entry under its exact ID.
- **R13 — Preserve duplicates.** WHEN replaying an identical recorded observation, the fold shall preserve the original entry.
- **R13 — Reject contradictory history.** IF a recorded ID repeats with changed facts, THEN the fold shall throw `InvalidOperationException` before replacing the original.

## Invariants & Boundaries

- C1 — tenant scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence limits.
- Keep the AD-30 daily `SecurityEventLog(RoutingTenantId, UtcDay)` pure and content-free. Preserve routing, snapshots, event schemas and command semantics.
- Never initialize a null index, skip an accepted event, synthesize a rejection during recorded-event replay or treat failed recovery as acknowledgement. No snapshot repair or migration.
- Local Domain evidence only. The [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) remain in force. No Live execution or dependency reclassification.

## Verification

| Restored JSON and input | Expected outcome |
| --- | --- |
| `{"Observations":null}` then a valid `SecurityEventRecorded`, directly before any command | Exact `InvalidOperationException` instead of `NullReferenceException`. Index remains null. Compare serialized state before and after. Repeat with distinct tenant, day and observation values and check for identical messages without snapshot or event values. Compare with the conflicting-history control below and require distinct messages. |
| Same snapshot then `SecurityEventRejected`, followed by the recorded event | Rejection leaves the state unchanged. Recorded replay still stops as above. |
| Same snapshot then a valid new command or retry | `InvalidObservation`, zero recorded events and identical serialized state after handling and rejection replay. |
| Omitted index (`{}`) or empty index (`{"Observations":{}}`) then one valid recorded event | One original under its own ID. Both initial states retain empty-index behavior. |
| Valid same-tenant/day snapshot containing prior entries, then a distinct recorded ID | Exactly one addition. All original entries remain intact. |
| Valid snapshot then identical recorded event or same ID with changed facts | Exact duplicate leaves one original. Changed facts raise the existing history conflict exception. Serialized state remains unchanged in both cases. |
| Valid recovered index then exact or changed-facts command retry | Exact retry is a no-op. Changed facts return `ObservationConflict`. Neither replaces the original. |

### Debug/source verification

Use [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and the [Story 5.13 commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) with evidence root `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-15-null-index-replay`. Run each phase in its own `run-with-temp bash` session with pinned source preparation, fresh artifacts under `$TMPDIR` and a unique durable evidence directory.

1. On the baseline with regression tests, verify that focused `SecurityEventLogTests` fail on the null dereference during recorded-event replay.
2. On the fix, require the focused class and full `Hexalith.Agents.Tests` project to pass with zero skips. Inspect the xUnit reports for the cases above.
3. Retain the commands, revision, source hashes, preparation receipt, build and test logs and XML per run. Missing reports mean incomplete verification.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13 and Constraints
- finding — _bmad-output/initiative-agents/deferred-work.md, Story 5.13 code review dated 2026-12-18
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md, Requirements and Debug/source commands
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Risk is medium because silently rebuilding the index could hide earlier denials or permit duplicate recording.
- Decision: 2026-12-18 — Approved the local replay requirements and verification for a separate build. A null index stops recorded-event replay with a content-free `InvalidOperationException` and leaves the snapshot unchanged.
