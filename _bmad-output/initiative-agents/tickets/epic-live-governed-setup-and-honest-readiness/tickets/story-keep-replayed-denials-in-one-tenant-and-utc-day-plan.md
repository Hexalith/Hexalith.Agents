---
title: Keep replayed denials in one tenant and UTC day
type: bugfix
ticket: 20
created: '2026-12-20'
status: built
baseline_revision: '239357e3b76b317c5e98ad675e37652cbec192a8'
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
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-denial-replay-on-an-explicitly-null-index.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-facts.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

A foreign denial can enter a daily log during recovery and invalidate every original retry. Check daily scope before inserting an unseen ID so that the original remains available after a lost acknowledgement.

## Boundaries & Constraints

**Always:** C1 ordinal tenant isolation, C3 existing availability gates, C4 immutable audit evidence, C5 local evidence only. Preserve all [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md).

**Never:** Change command validation, existing-ID equality, rejection handling, schemas or routing. Avoid payload validation beyond scope, normalization, repair, skipping events, synthetic rejections, stream authentication, spool and host work. No Live, Full, Phase 0 or owner qualification.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected behavior | Failure |
|---|---|---|---|---|
| R8, C1 | Tenant | Any different tenant, including case | Stop before insertion | Scope error |
| R8, C1 | Day | Different UTC day, alone or with another tenant | Stop before insertion | Scope error |
| R10, C3 | Uncertain scope | Blank tenant, absent or noncanonical day, default or nonzero-offset time, date mismatch or null stored record | Stop on any such entry in either order, including invalid first events | Scope error |
| R13, C4 | Valid daily history | New state, omitted or empty index, then later same-day record for tenant-a or system | Keep both originals by exact ID and retain first instance on duplicate | None |
| R10, R13 | Precedence | Null argument, null index or changed tenant, day or reason for known ID | Preserve state | ArgumentNullException or existing unavailable-index or conflict diagnostics |
| R13, C5 | Restored commands | Same-scope append, exact retry, changed reason, mixed log | One recording, empty no-op, ObservationConflict or InvalidObservation respectively | Rejection replay preserves JSON |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — `Apply(SecurityEventRecorded)` tried insertion before checking history.
- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs` — retain Handle as the independent retry check.
- `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — reuse Restore for valid histories, ValidObservationFor and WithMalformedFact for timestamp controls.

## Tasks & Acceptance

- [x] `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — seed corrupt command fixtures directly before JSON restoration, retain assertions and cover the [approved matrix](story-keep-replayed-denials-in-one-tenant-and-utc-day.md#verification) with JSON snapshots and events. Capture the baseline before production edits.
- [x] `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — check new scope against all stored observations before adding. Verify focused cases and the Domain project.

**Acceptance criteria**

- R10 — WHEN scope stops replay, the fold shall throw exactly InvalidOperationException with one fixed content-free message distinct from both previous errors.
- R13 — WHEN replay stops, the fold shall preserve state JSON, index identity and every original entry reference.
- R13 — WHEN the original command retries independently against the preserved valid state, it shall return a no-op with zero events.

## Implementation Notes

The starting revision and hashes of unrelated edits are in `run.GI4fzcp5` under the evidence root below. Preserve these edits. Use separate red and green directories within this run. Follow the repository instructions in AGENTS.md and references/Hexalith.AI.Tools/hexalith-llm-instructions.md.

The unchanged fold inserted unseen IDs in all 54 stop cases. The four foreign-scope retries returned InvalidObservation. The remaining 217 cases passed. The new guard leaves duplicate and conflict handling ahead of a linear scan for each unseen ID. No command code changed.

In `run.GI4fzcp5`, both Debug/source builds passed with zero warnings or errors. The same 271 focused cases and all 1,519 Domain tests passed after the fix, with zero skipped, unrun or runner errors. Both preparation receipts reported the missing local Platform release tag as an advisory. All six unrelated files retained their original hashes.

## Plan Change Log

## Review Triage Log

Quick review found no issues against R8, R10, R13, C1, C3, C4 and C5. Counts were zero high, medium, low, false and maybe-false. No patches or deferrals.

## Design Notes

Resolve existing IDs before checking scope. Format the incoming zero-offset date once using invariant yyyy-MM-dd. Require ordinal labels and the same full UTC date for every stored value. Keep the broader command checks separate.

## Verification

Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts.

1. Run `source_dotnet "$test_dll" -class Hexalith.Agents.Tests.SecurityEventLogTests -result-xml "$evidence/$phase.xml"` before and after the fix. Only stop cases may fail on baseline. Verify insertion and InvalidObservation on the four boundary retries.
2. Run `source_dotnet test --project "$project" -c Debug --artifacts-path "$artifacts" --no-build --fail-skips on --report-xunit-xml --report-xunit-xml-filename domain.xml --results-directory "$evidence"` after focused success.
3. Require matching focused cases and nonempty passing reports with no skips, runner errors or unrun cases. Save commands, revision, hashes, receipts, logs, exit codes and XML under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-20-denial-replay-scope`.
