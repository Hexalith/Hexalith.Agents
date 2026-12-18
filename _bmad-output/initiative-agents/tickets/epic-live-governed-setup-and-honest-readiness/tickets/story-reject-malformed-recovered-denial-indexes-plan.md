---
title: Reject malformed recovered denial indexes
type: bugfix
ticket: 13
created: '2026-12-17'
status: built
baseline_revision: '12bb978af67e799b5f593bac48b9a3db4885560c'
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-recovered-denial-records-in-their-original-tenant-and-day.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13

The private daily security log can append or acknowledge a retry against malformed recovered state because its scope scan examines values without checking index membership. An explicitly null index can also throw during handling.

Validate the entire recovered index before deciding whether to append, acknowledge an exact retry, or reject changed facts. A null index, an invalid embedded observation ID, or a key that differs ordinally from its embedded ID yields the existing `InvalidObservation` rejection. Handling and rejection replay preserve the serialized state and emit zero `SecurityEventRecorded` events. Existing tenant/day and null-entry checks still apply.

In the absence of prior state or with a valid same-scope index, a fresh observation emits one `SecurityEventRecorded` that replays under its own ID. An exact retry is a no-op. Changed facts for a recorded ID yield `ObservationConflict` and preserve the original.

AD-30's private fold, content-free fields, snapshot and event schemas, and routing define the local acceptance boundary. Story 5.4 Live qualification stays blocked and undated. The holds on 5.5 and 6.1 and the dependency availability and RQ-1 gates stay in force.

</frozen-after-approval>

## Implementation Notes

The change fits in the existing recovered-state check in `SecurityEventLogAggregate.Handle` and the focused Domain test class. The tests use JSON-restored dictionaries for each malformed case and reuse the existing rejection and multi-entry controls.

The Debug/source baseline built with zero warnings and errors. The focused run reported 10 expected failures and 27 passes with zero skips. Null indexes threw, the swapped-key retry returned `ObservationConflict`, and the other malformed cases bypassed rejection. The captured production hashes match the baseline revision.

The guard validates every recovered key and embedded ID before lookup, alongside the existing tenant/day and null-entry checks. The Debug/source rebuild reported zero warnings and errors. The focused class passed all 37 tests and the full Domain project passed all 1,128 tests, both with zero skips.

## Plan Change Log

## Review Triage Log

Quick review found one medium issue. The full-index scan called the ID validator for each entry, and the validator copied the digest part of each prefixed ID. The Platform recorder uses that prefix. The patch checks the digest with a span and keeps the existing lowercase ASCII hex and exact length rules.

The follow-up review found no remaining issues. The retained green build and both green test reports were regenerated with the span change.

## Verification

- Add the focused regressions first. Use the approved [ticket commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) with pinned source preparation in separate `run-with-temp bash` sessions for red and green. Inspect red XML for null-index, wrong valid ID, swapped keys, case-only mismatch, and malformed embedded ID failures on both a new observation and a retry.
- Apply the fold fix after confirming red. Require a passing focused class and a passing full Domain project with zero skips. Inspect state after handling and rejection replay, and verify first append, recovered multi-entry append, exact retry, and changed-facts conflict.
- Retain commands, canonical revision, source hashes, preparation receipts, logs, and xUnit reports in `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-13-recovered-denial-indexes/`.

## Code Review

### 2026-12-18

**Code review complete.** 0 decision-needed, 3 patch, 1 defer, 2 rejected.

Reviewed the six files from `12bb978` through `0957275`. The retained source hashes match the baseline and reviewed changes. The xUnit reports show ten expected baseline failures, then 37 focused and 1,128 Domain passes with zero skips.

- [x] [Review][Patch] Test new commands and exact retries with a matching key and full-length prefixed digest ending in a non-hex character [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:149]
- [x] [Review][Patch] Check that an unrelated malformed entry makes a changed-facts retry return `InvalidObservation` before `ObservationConflict` [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:162]
- [x] [Review][Patch] Store each verification run separately so interrupted reruns cannot pair new source hashes with old passing XML [_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md:56]
- [x] [Review][Defer] Replay of recorded events over an explicitly null snapshot index [src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs:15] — deferred: the existing replay path dereferences the index before command handling. Recovery of accepted history falls outside this story's command and rejection replay checks.

After the patches, the Debug/source build on `5dc1988` with the working tree changes passed with zero warnings and errors. All 40 focused and 1,158 Domain tests passed with zero skips. Two consecutive verification setups produced distinct directories, and the second contained no reports from the first. The retained review run is `green.DmtkTBMr` under the evidence directory above.

#### Rejected

- **False** — An omitted index initializes as an empty dictionary. The story permits empty state and no evidence showed a snapshot writer omitting existing records.
- **Low** — Retrying a displaced record by its true ID would add fixture branching for the same lookup miss already exercised by a fresh ID.
