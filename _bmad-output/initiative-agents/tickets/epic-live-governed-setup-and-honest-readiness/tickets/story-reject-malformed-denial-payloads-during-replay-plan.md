---
title: Reject malformed denial payloads during replay
type: bugfix
ticket: 21
created: '2026-12-20'
status: done
baseline_revision: '4bb20427dd3fc10f2c6fdd5c32681684ef8f041f'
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
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day-plan.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-facts.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

An unknown denial reason can enter a daily log during recovery and invalidate a legitimate retry. Stop malformed first records and same-day appends before they change the log.

## Boundaries & Constraints

**Always:** Preserve C1 tenant and UTC day isolation, C3 dependency gates, C4 immutable audit evidence and C5 local evidence only. Keep the private fold pure and retain all [qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md).

**Never:** Change command behavior, rejection replay, routing or schemas. No repair, normalization, skipping, synthetic rejection, key lookup, HMAC recomputation, stream authentication, spool or host changes. No Live, Full, Phase 0 or owner qualification.

## I/O & Edge-Case Matrix

| ID | Input | Required result |
|---|---|---|
| R10, C3 | Null event or null index with missing payload | Preserve ArgumentNullException or the unavailable-index error respectively |
| R10, R13 | Known ID, including a stored unknown reason | Equal facts retain the original, including equal instants with different offsets. Changed facts raise the history conflict |
| R8, C1 | Unseen ID with foreign tenant or day and unknown reason | Existing daily scope error wins |
| R13, C4 | New state, omitted or empty index, then later same-day append for tenant-a or system | Keep bare and prefixed forms of the same digest separately. Accept all six command reasons, mixed-case HMAC and nonblank versions unchanged |
| R13, C5 | Valid restored commands | Append records once. Changed valid reason yields only ObservationConflict. Rejection replay preserves state |
| R13, C4 | Directly seeded unknown reason alongside a valid original | Valid same-scope third record appends once. Retrying the original yields only InvalidObservation. Replaying rejection preserves history |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — guard Apply before lookup and insertion.
- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs` — reuse IsObservationId and HasValidFacts.
- `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — reuse Restore, RestoreCorrupt, WithMalformedFact and AssertRejectionPreservesState. AssertReplayFailure must tolerate missing data.

## Tasks & Acceptance

- [x] `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — replace RecordedReplayPreservesUnknownReason with separate incoming and seeded controls. Cover the [story matrix](story-reject-malformed-denial-payloads-during-replay.md#verification) using JSON snapshots and events, including true omissions. Isolate each defect on empty and valid populated logs. Capture baseline failures.
- [x] `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs` and `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — share the existing predicates internally and guard replay in the specified order. Verify both suites.

**Acceptance criteria**

- R10 — IF the observation or ID is missing or null, replay shall stop before lookup.
- R10 — IF an unseen in-scope ID lacks exactly 64 lowercase ASCII hex digits after at most one optional `security-observation-` prefix, replay shall stop before insertion.
- R10 — IF its reason differs from all six exact command reasons, replay shall stop before insertion.
- R10 — IF its HMAC is missing or fails the 64 ASCII hex digit rule in either case, replay shall stop before insertion.
- R10 — IF its key version is missing, null or blank, replay shall stop before insertion.
- R8 — WHEN payload validation stops replay, it shall throw exactly InvalidOperationException with the fixed message `Security observation payload is invalid.`
- R13 — WHEN replay stops, serialized state, count, index identity and every entry reference shall remain unchanged.
- R13 — WHEN a valid unseen observation establishes or matches scope, replay shall store the original once under its exact ID.
- R13 — WHEN independently retried against preserved valid history, the original command shall return a no-op with zero events.

## Implementation Notes

The 13 direct submodule checkouts moved during planning. Preserve them and use local disposable copies at the parent pins under $TMPDIR for verification. No remote Git operations or commits. Follow AGENTS.md and references/Hexalith.AI.Tools/hexalith-llm-instructions.md, including the local Aspire startup check in CONTRIBUTING.md before editing code.

Replay now checks for an observation and ID before lookup. For unseen IDs it checks daily scope before calling the aggregate’s existing format predicates. Commands and known-ID comparisons are unchanged.

A separate workspace sync committed the approved plan and advanced dependency pins during the build. Both Debug/source comparisons used parent `de4f778bc407a60713e77c47c014d52b6f234138` in disposable checkouts. Both used the recorded Platform revision `7205c58`. The separate local checkout at `080c1ec` was outside verification. Baseline production hashes match the planning revision. The isolated local AppHost started with the documented Dapr override and stopped after inspection. Preparation advised that the local Platform release tag was missing.

Evidence directories `run.KMSmuJpf` and `audit.JtgPRviM` under the verification root each show 64 malformed insertions and eight missing-data exceptions on baseline. All 32 invalid appends that entered the log caused InvalidObservation on retry. Both fixed runs passed 356 focused and 1,604 Domain cases with zero skips, unrun cases or runner errors. All six matrix rows were exercised.

## Plan Change Log

## Review Triage Log

Quick review found no issues against R8, R10, R13, C1, C3, C4 and C5. Counts were zero high, medium, low, false and maybe-false. No patches or deferrals.

## Design Notes

Resolve known IDs, then scope, then payload. Leave stored keys and non-scope facts to commands. Never resume failed replay.

## Verification

Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate red and green `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`.

1. Run the documented SecurityEventLogTests command before production edits. Only stop cases may fail. Distinguish missing-data exceptions from insertions and show the unknown reason causes InvalidObservation on retry.
2. Repeat identical cases after the fix, then run the linked `source_dotnet test --project` command for all Hexalith.Agents.Tests.
3. Require nonempty passing reports with zero skips, unrun cases or runner errors. Save revision, hashes, commands, preparation receipts, logs, exit codes and XML in fresh directories under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-21-denial-replay-payloads`.

## Code Review

### 2026-12-20

**Code review complete.** 0 decision-needed, 6 patch, 0 defer, 1 rejected.

**Medium**

- [x] [Review][Patch] Check duplicate and conflicting replay for a stored malformed ID [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:297]
- [x] [Review][Patch] Check daily scope before rejecting a malformed unseen ID [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:290]
- [x] [Review][Patch] Keep unrelated stored key mismatches under command validation [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:355]
- [x] [Review][Patch] Verify preservation and retries for multiple prior entries [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:246]
- [x] [Review][Patch] Reject an interior nonhex digit in bare and prefixed IDs [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:229]

**Low**

- [x] [Review][Patch] Identify the Platform revision used for verification [_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-denial-payloads-during-replay-plan.md:82]

**Local verification.** The thorough review covered history and scope precedence, snapshot integrity, and ID format. The edge-case reviewer returned an empty list. No production change was needed. With ten added cases, `review.CVMYatA9` compared the `4bb2042` fold with `dccf412` using identical reviewed tests and the latter’s recorded pins. Only the 77 expected stop cases failed on baseline. There were 69 insertions and eight missing-data errors. All 34 malformed single-original appends that entered the log invalidated the retry. Both Debug/source builds were warning-free. All 366 focused and 1,614 Domain tests passed on the fix, including all previous cases, with zero skips, unrun cases or runner errors. This verifies the private fold only.

**Rejected**

- False — The separate dependency sync belongs to the baseline comparison. It did not change the replay contract.
