---
title: Stop replay of a denial ID stored under another key
type: bugfix
ticket: 22
created: '2026-12-20'
status: built
baseline_revision: 'b34286d5e78efc7b82c62eb9a8d0865055c66699'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay-plan.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

A restored daily log may hold a denial under the wrong key. Stop replay before a lookup miss can insert a second record for that ID, even when both observations agree.

## Boundaries & Constraints

**Always** preserve C1 tenant and UTC day isolation, C3 dependency gates, C4 immutable audit history and C5 local evidence only. Keep [Story 5.21’s validation order](story-reject-malformed-denial-payloads-during-replay.md#requirements) and [all qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md).

**Never** repair, normalize, rekey, skip or synthesize evidence. Leave unrelated key and non-scope fact defects to commands. Keep commands, rejection replay, schemas, routing, spool and host unchanged. No Live, Full, Phase 0 or owner qualification.

## I/O & Edge-Case Matrix

| ID | Input | Expected behavior |
|---|---|---|
| R8, R10, C1 | Missing event, unavailable index, missing observation or ID | Existing errors in that order before lookup |
| R13, C4 | Correct key alongside misplaced copy | Equal facts retain the original instance. Changed facts raise the history conflict |
| R8, R10 | Misplaced ID with changed tenant, changed day and matching timestamp, or unknown reason | Scope error for tenant or day. Payload error for reason |
| R10, R13 | Unused or case-only key × equal or changed valid reason | Same stop for all four. Cover first, middle and last positions, both ID forms and system scope |
| R13, C4 | Third ID including alternate prefix form or lowercase counterpart of uppercase stored ID | Append once under the exact ID. Keep every prior entry |
| R10, R13, C3, C5 | Retry intact original independently | Corrupt snapshot yields only InvalidObservation. Rejection replay preserves it. Valid control is a zero-event no-op |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — Apply(SecurityEventRecorded) already resolves key hits and checks daily scope and payload before Add.
- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs` — Handle already validates restored keys and facts. Leave unchanged.
- `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — reuse Original, MatchingObservation, RoundTrip, AssertReplayPreservesState and AssertRejectionPreservesState.

## Tasks & Acceptance

- [x] `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — exercise the [story matrix](story-stop-replay-of-a-denial-id-stored-under-another-key.md#verification) with directly seeded, JSON-restored snapshots and events. Use fresh state for each replay. Capture baseline failures with embedded ID counts.
- [x] `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — check stored IDs after payload validation and before insertion. Document the exception and verify focused and full Domain tests.

**Acceptance criteria**

- R8 — IF daily scope is invalid on a miss, the existing daily scope error shall take precedence.
- R10 — IF the incoming in-scope payload is invalid, the existing payload error shall take precedence.
- R10 — IF a valid miss matches any embedded ID ordinally, replay shall stop before insertion.
- R8 — WHEN this guard stops replay, it shall throw exactly InvalidOperationException with the fixed content-free message `Security observation ID is stored under another key.`
- R13 — WHEN replay stops, serialized state, count, index identity and every original reference shall remain unchanged.
- R13 — WHEN no stored ID matches a valid miss, replay shall store the incoming instance once.

## Implementation Notes

The user approved preserving the separate Platform checkout. The isolated local Aspire startup, resource inspection and shutdown completed before code changes. Use the saved verification commands below to make disposable local copies at the recorded revisions. Leave the working submodules intact. No commits or remote operations.

The daily fold now compares stored IDs ordinally after payload validation on a miss. It keeps command validation and direct key resolution unchanged. All six matrix rows ran in the focused and Domain suites.

Both comparisons in `run.L8G1dOeB` used the same tests and recorded dependencies. Platform was pinned at `7205c58d5fd454c430ef9329f18631a6022f9bd4`. Preparation succeeded with advisory HXW011 about its missing local release tag. The separate checkout at `080c1ec7eff8d4e6e6add51ac53ea701cfcf9eda` stayed untouched.

| Debug/source evidence | Focused | Domain |
|---|---|---|
| `red.q4CxOdd6`, `red.QjdWbEqY` | 376 passed, only the 48 misplaced-ID cases failed. Each found two matching values instead of one | Baseline focused only |
| `green.bA63UA8w`, `green.EF5GQdQh` | 424 passed | 1,672 passed |

Builds had zero warnings or errors. Reports had zero skips, unrun cases or runner errors. The independent audit matched source hashes and all focused case names across the comparison. This verifies local replay only.

The implementation handoff used no commits or remote Git operations. The final workflow step records only this plan, the fold and its tests in a local commit after review. To reproduce the saved commands, start at the baseline revision above and apply the matching phase patch from the evidence directory.

## Plan Change Log

## Review Triage Log

Quick review returned no findings. High, medium, low, false and maybe-false counts were all zero. No patches or deferrals.

## Design Notes

Keep the ordinal comparison separate from the existing scope scan so even a later scope defect takes precedence. Share preservation assertions across cases. Never resume failed replay.

## Verification

Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate `run-with-temp bash` sessions with clean copies at parent pins and fresh artifacts under `$TMPDIR`.

1. Run SecurityEventLogTests on unchanged production code. Only misplaced-ID stops may fail, showing two values with the same ID.
2. Repeat identical cases after the fix, then run `source_dotnet test --project test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj` with the linked Debug flags. Require nonempty passing XML with zero skips, unrun cases or runner errors.
3. Save commands, revision, hashes, preparation receipts, logs, exit codes and XML in fresh directories under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-22-misplaced-denial-id`.

The local run directory `run.L8G1dOeB` under that evidence root contains the prepared command script. From the module root run `run-with-temp bash "$run/verify.sh" red` after adding tests and before the production edit, then `run-with-temp bash "$run/verify.sh" green` after the fix, with `run` set to that directory. Inspect the XML and logs in the two fresh directories printed by the script.
