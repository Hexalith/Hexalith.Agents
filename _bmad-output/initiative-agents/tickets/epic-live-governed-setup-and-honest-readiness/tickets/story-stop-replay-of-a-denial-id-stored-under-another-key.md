---
id: 22
type: story
title: "Stop replay of a denial ID stored under another key"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay-plan.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: [21]
refined: true
hitl: false
risk: medium
---

# Stop replay of a denial ID stored under another key

## Description

A restored daily log can contain a denial under the wrong key. The Agents Runtime Maintainer needs replay to stop before it adds a second record for that denial.

## Requirements

These rules cover a `SecurityEventRecorded` event after an exact key lookup misses. After scope and payload validation, compare the incoming `SecurityObservationId` with the IDs inside stored observations using ordinal equality. A match under another key is a misplaced ID.

- **R8 — Scope.** IF daily scope is invalid, THEN the fold shall report the existing daily scope error before checking for a misplaced ID.
- **R10 — Payload.** IF an in-scope payload is invalid, THEN the fold shall report the existing payload error before checking for a misplaced ID.
- **R10 — Ambiguity.** IF a valid in-scope observation has a misplaced ID, THEN the fold shall stop replay before insertion, even for identical facts.
- **R8 — Disclosure.** WHEN a misplaced ID stops replay, the fold shall throw `InvalidOperationException` with one distinct, fixed, content-free message.
- **R13 — History.** WHEN replay stops, the fold shall preserve the index and every original observation unchanged.
- **R13 — New ID.** WHEN no stored ID matches a valid in-scope observation after a lookup miss, the fold shall store that original once.

## Invariants & Boundaries

- C1 — tenant scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence only.
- Keep [Story 5.21’s precedence](story-reject-malformed-denial-payloads-during-replay.md#requirements) through payload validation, including missing observations and IDs before lookup. A direct key hit still resolves equality or conflict first.
- Only a matching embedded ID changes the outcome. Leave unrelated key and non-scope fact defects to command validation. Never repair, normalize, skip, rekey or synthesize evidence.
- Keep command decisions, rejection replay, schemas, routing, spool and host unchanged. All [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md) remain. No Live, Full, Phase 0 or owner qualification.

## Verification

Seed a snapshot directly with one valid original and a second valid observation B filed under a different key K. Keep tenant and day equal except for the scope checks. Round-trip snapshots and events through JSON. Use a fresh state for each replay. For every stop compare serialized state, count, index identity and every entry reference. Never resume failed replay.

| Case | Input | Expected result |
| --- | --- | --- |
| R8, R10, R13 · Misplaced ID | K is an unused valid ID or differs from B’s ID only by case. Replay B unchanged or with another valid reason. | All four stop with exactly the same `InvalidOperationException` message, distinct from existing errors and free of snapshot and event values. No second copy. |
| R10, R13 · Whole index | Put B first, last or between unrelated valid records. Exercise bare and prefixed IDs and reserved `system` scope. | Same stop in every position and scope. |
| R8, R10 · Precedence | For B’s ID change only tenant, only UTC day with matching timestamp, or only reason to `unknown`. | Existing daily scope error for either scope change. Existing payload error for the reason. |
| R13 · Key hit | Include a correctly keyed B alongside the misplaced B. Replay the correctly keyed observation unchanged or with changed facts. | Duplicate retains the original instance. Changed facts raise the existing history conflict. Neither changes history. |
| R13 · Distinct ID | Replay a valid third ID absent from the keys and values. Include the other bare or prefixed form of B’s digest. | Store the incoming instance once under its exact ID. Preserve both prior entries, including K. |
| R13 · Ordinal comparison | Under an unrelated K, seed B with an uppercase hex ID. Replay the valid lowercase form absent from the keys. | Append the lowercase ID once. Keep the uppercase value and all prior references unchanged. A command still rejects the malformed snapshot. |
| R10, R13 · Commands | Independently retry the intact original on the misindexed snapshot and on a valid control. | Only `InvalidObservation` on corrupt history. Rejection replay preserves it. Valid history yields a no-op with zero events. |

Verify: Use [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Story 5.13’s Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts beneath `$TMPDIR`.

1. Run `SecurityEventLogTests` on unchanged production code with the added cases. Show two values carrying B’s ID. Only misplaced-ID stop cases may fail.
2. Repeat the identical cases after the fix, then run all `Hexalith.Agents.Tests`. Require nonempty passing XML reports with zero skips, unrun cases or runner errors.
3. Save commands, revision, hashes, preparation receipts, logs, exit codes and XML under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-22-misplaced-denial-id` in fresh directories.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13, Constraints and December 20 decisions
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay.md, Requirements and Verification
- controls — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay-plan.md, Code Review
- command behavior and build — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md, Verification and Debug/source commands
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Medium risk because recovery can duplicate a denial with conflicting facts. The misindexed snapshot already prevents command acknowledgement.
