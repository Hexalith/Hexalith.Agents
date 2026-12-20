---
id: 20
type: story
title: "Keep replayed denials in one tenant and UTC day"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-denial-replay-on-an-explicitly-null-index.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-facts.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: [15, 16]
refined: true
hitl: false
risk: medium
---

# Keep replayed denials in one tenant and UTC day

## Description

The Agents Runtime Maintainer needs recovery to stop before a new denial mixes two daily security logs. This keeps the original observation available for an exact retry after a lost acknowledgement.

## Requirements

These rules cover a `SecurityEventRecorded` observation with a previously unseen ID. Scope is the ordinal pair (`RoutingTenantId`, `UtcDay`). A usable scope requires a nonblank tenant and the exact invariant `yyyy-MM-dd` date of a nondefault, zero-offset `ObservedAt`. A null stored entry has no usable scope.

- **R8 — Tenant.** IF any stored tenant differs from the incoming tenant, THEN the fold shall throw `InvalidOperationException` before insertion.
- **R8 — Day.** IF any stored day differs from the incoming day, THEN the fold shall throw `InvalidOperationException` before insertion.
- **R10 — Uncertain scope.** IF the incoming observation or any stored entry lacks usable scope, THEN the fold shall throw `InvalidOperationException` before insertion.
- **R10 — Safe failure.** WHEN scope stops replay, the fold shall report one fixed content-free message distinct from the null-index and history-conflict messages.
- **R13 — Preserve history.** WHEN scope stops replay, the fold shall preserve the original index and all its entries unchanged.
- **R13 — Record once.** WHEN a valid observation establishes or matches the entire daily scope, the fold shall add it once under its exact ID.
- **R13 — Recover acknowledgement.** WHEN the original command retries against the preserved valid log, the aggregate shall return a no-op with zero events.

## Invariants & Boundaries

- C1 — tenant scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence only.
- Keep Story 5.15’s null-index and existing-ID behavior. Preserve Story 5.16’s command checks and rejection replay. No skipping events, synthesizing rejections, repairing snapshots or normalizing values.
- Replay has no command envelope. Check internal consistency only. Leave stream authentication, routing, schemas, general payload validation, same-ID timestamp comparison, spool and host work outside this story.
- Keep all [withdrawal and qualification holds](../../../advanced-custody-withdrawal-2026-12-08.md). No Live, Full, Phase 0 or owner qualification runs.

## Verification

Round-trip snapshots and events through JSON. Where the table says **Stop**, require exactly `InvalidOperationException` with the same fixed message across inputs and no event or snapshot values. Compare serialized state, index reference and every original entry reference before and after. Never continue a failed replay. Exercise subsequent commands independently against the preserved state.

| Case | Input | Expected result |
| --- | --- | --- |
| R8, R13 · Partition boundary | Start with `tenant-a` on 2026-10-14. Use a distinct ID for `tenant-b`, `Tenant-a`, the next day with matching timestamp, or both tenant and day changes. Prove each command succeeds alone on its own route. | **Stop** in each case. The original command still returns no-op with zero events. |
| R8, R10 · Entire index | Seed a matching entry alongside a foreign tenant or day, in both orders. Replay a third ID matching only one entry. | **Stop** regardless of order. An original command still returns only `InvalidObservation` on this corrupt snapshot. |
| R10 · Missing or inconsistent scope | Vary incoming and stored observations separately. Use null, empty or whitespace tenant, missing or noncanonical day, default or non-UTC time, and date mismatch. Include a null stored value. | **Stop** even when both labels agree. Exercise invalid incoming scope on empty state too. |
| R13 · Valid history | New state, `{}` or `{"Observations":{}}`. Replay one valid event, then a different ID later that UTC day. Repeat for reserved `system`. | Exactly two unchanged originals. An independent duplicate preserves the first reference and state JSON. |
| R10, R13 · Precedence | Null event argument, explicitly null index, or existing ID with changed tenant, day or reason. | Respectively `ArgumentNullException`, or `InvalidOperationException` with `Security observation index is unavailable.` or `Security observation history conflicts with its original.` No mutation. |
| R13 · Commands | Valid restored log, then same-scope append, exact retry or changed-reason retry. Replay rejections on valid and corrupt logs. | One recorded event, no-op or only `ObservationConflict`, respectively. Rejections preserve state JSON. |

Isolate default time with day `0001-01-01` and a valid counterpart one hour later. Test an offset-only change at the same instant without crossing midnight.

Seed deliberately corrupt command-test snapshots directly before the JSON round trip, including the null-entry and mixed-order cases. Keep their assertions intact and use real recorded-event replay for valid histories.

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and [Story 5.13’s Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) using a fresh evidence root under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-20-denial-replay-scope`. Use separate `run-with-temp bash` sessions and fresh artifacts under `$TMPDIR`.

1. Run `Hexalith.Agents.Tests.SecurityEventLogTests` on unchanged production code with the new cases. Show that only the cases marked **Stop** fail because replay inserts the new ID. Confirm the original retry becomes `InvalidObservation` after mixing scopes.
2. Repeat the identical focused cases after the fix, then run the full `Hexalith.Agents.Tests` project. Require nonempty passing xUnit reports with zero skips, runner errors or unrun cases.
3. Retain revision, source hashes, commands, preparation receipts, logs, exit codes and XML outside the disposable workspaces.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, R8, R10, R13 and Constraints
- replay — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-denial-replay-on-an-explicitly-null-index.md, Verification
- recovered facts — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-facts.md, Requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Decision: 2026-12-20 — Product approved the local requirements, medium risk and verification for a separate build.
- Medium risk because one foreign event can invalidate retries for every original in the daily log.
- Baseline `d843914` — `SecurityEventLogState.Apply(SecurityEventRecorded)` tries to insert an unseen ID after checking only the index for null. A disposable Debug/source probe reproduced all four boundary cases above. `SecurityEventLogAggregate.Handle` refused the original retry each time. Same-scope append and duplicate controls preserved the retry.
