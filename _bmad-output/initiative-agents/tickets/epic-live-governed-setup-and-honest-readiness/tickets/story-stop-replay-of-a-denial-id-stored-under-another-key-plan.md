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

The original 424-case run used `run.L8G1dOeB/verify.sh`. To reproduce the 429-case review, set `run` to `review.fbKicoFc/patched` under the evidence root above, using an absolute path. Its `verify.sh` reads the test file from the invoking checkout for both phases and the fold from that checkout for green. Use a disposable checkout with the recorded direct dependencies and the following inputs.

| Phase | Revision | Patch relative to `$run` | Expected focused result |
|---|---|---|---|
| Red | `b34286d` | `red.PGX1uh9i/red.patch` | 379 passed, 50 misplaced-ID failures |
| Green | `7dc31ce` | `green.gf9eDEmz/green.patch` | 429 passed |

Apply each patch to its own clean revision with `git apply`. From the corresponding module root run `run-with-temp bash "$run/verify.sh" red` or `run-with-temp bash "$run/verify.sh" green`. Compare the source hashes with the archived phase and inspect the fresh XML reports. Green also runs the Domain suite.

## Code Review

### 2026-12-20

**Code review complete.** 0 decision-needed, 5 patch, 0 defer, 3 rejected.

**Medium**

- [x] [Review][Patch] Give the exact and misplaced copies different reasons to prove which record decides a retry or conflict [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:439]
- [x] [Review][Patch] Verify a matching misplaced ID stops replay even when the stored reason is unknown [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:372]
- [x] [Review][Patch] Verify a null stored ID permits an unrelated valid append and still invalidates command retry [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:474]
- [x] [Review][Patch] Verify two misplaced copies produce the same fixed error and both remain intact [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:382]

**Low**

- [x] [Review][Patch] Qualify the misplaced-ID exception documentation with the exact-key lookup miss [src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs:15]

**Acceptance.** The thorough review of `7dc31ce` against `b34286d` found all six criteria satisfied. Exact hits resolve first. On a miss, scope and payload errors retain precedence. An ordinal match stops insertion with the specified content-free exception and preserves serialized state, count, index identity and every original reference. A distinct ID stores the incoming instance once. The edge-case reviewer returned an empty list.

**Local verification.** In `review.fbKicoFc`, the same 424 cases ran with all 13 dependencies at the recorded revisions. On the baseline, 376 passed and only the 48 misplaced-ID cases failed, each with two matching values instead of one. On the reviewed commit all 424 focused and 1,672 Domain cases passed. Both builds had zero warnings or errors. No cases were skipped or left unrun and no runner errors occurred. The Platform tag advisory HXW011 remained. This verifies local replay only. All withdrawal, Live, Full, Phase 0 and owner qualification holds remain in force.

**Patch verification.** The five approved patches changed tests and the exception comment only. In `review.fbKicoFc/patched`, the expanded suite retained all original cases and added five. Only the 50 misplaced-ID stops failed on the baseline. The unknown stored reason allowed a second copy, and two misplaced copies became three. With the reviewed fold, all 429 focused and 1,677 Domain cases passed with zero skips, unrun cases or runner errors. Both Debug/source builds were warning-free. The audit matched source hashes, dependency pins and focused cases across both runs.

**Rejected**

- Low — Extending reference checks to every unchanged command and rejection step would complicate the shared helper. Recorded replay stops already check every reference, and rejection replay checks serialized state.
- False — The uppercase case checks rejection after a successful append that preserves the malformed entry. Independent retries use fresh corrupt and valid snapshots. No failed replay resumes.
- False — The story requires external evidence. Both original comparisons and the fresh run matched the expected source hashes, pins, preparation receipts, exit codes and XML results.

### 2026-12-24

**Code review complete.** 0 decision-needed, 5 patch, 0 defer, 5 rejected.

**Medium**

- [x] [Review][Patch] Test retries and conflicts when the exact entry precedes a misplaced copy with a different reason [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:458]
- [x] [Review][Patch] Verify replay finds a misplaced match after an unrelated null stored ID [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:394]
- [x] [Review][Patch] Verify a distinct ID appends when only an unrelated key matches it case-insensitively [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:486]
- [x] [Review][Patch] Verify a malformed incoming ID reports the payload error when that same ID is misplaced [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:440]

**Low**

- [x] [Review][Patch] Identify the script and patch inputs for reproducing the expanded 429-case review [_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-replay-of-a-denial-id-stored-under-another-key-plan.md:107]

**Acceptance.** The current fold meets all six criteria. The edge-case reviewer returned an empty list. The saved source hashes match the working fold, aggregate and tests. The baseline XML shows 50 misplaced-ID failures, and the same 429 cases passed on the fix and in the 1,677-case Domain report.

**Local verification.** The fresh Debug/source run in `review.MtW2B8et/green.0vfEYEQB` used the working fold and tests with all 13 dependency revisions recorded by `41fa98d`, including Platform `080c1ec` and Builds `v6.23.0`. Preparation reported advisory HXW011. The build had zero warnings or errors. All 429 focused and 1,677 Domain cases passed with zero skips, unrun cases or runner errors.

**Patch verification.** The four coverage changes retained all 429 focused cases and added five. Both runs used the 13 pins from `41fa98d`. With the `b34286d` fold, 383 passed and only the 51 expected misplaced-ID cases failed. A null ID before the matching record still allowed a second copy on the baseline. The current fold passed all 434 focused and 1,682 Domain cases. Both Debug builds had zero warnings or errors. The XML audit confirmed matching focused cases with no skips, unrun cases or runner errors.

To reproduce this comparison, use `review.MtW2B8et/patched.n0ROz4AX` as `$run` under the evidence root. Apply `green.MmWS7E8n/green.patch` to a clean disposable checkout of `41fa98d` with its direct dependencies. Run both commands above from that checkout. This script substitutes the baseline fold for red and checks the full production source against `b34286d`. The resulting red input is archived in `red.cAqLdJSY/red.patch`.

**Host check.** The separate Platform AppHost restore stopped at NU1903 for YamlDotNet 18.1.1 in `local.MjCRuasI/start.log`. No running resources were inspected. The results cover local replay only.

**Rejected**

- False — Hexalith.CiCd delivered the workflow and configuration changes separately in `3fb4cd9`.
- False — The Platform revision changed separately in `41fa98d`. The story commit and working edits leave the gitlink alone.
- Low — The extra scan follows the required validation order. A representative daily volume benchmark would expand this local review without a demonstrated recovery problem.
- False — Host recovery is outside the local fold contract. All qualification holds remain in force.
- False — The prior evidence explicitly identifies Platform `7205c58` and makes no claim about the later dependency revisions.
