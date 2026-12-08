---
id: 12
type: story
title: Keep Recovered Denial Records In Their Original Tenant And Day
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-prove-trusted-principal-tenant-party-and-approver-readiness-plan.md
  - CONTRIBUTING.md
after: []
refined: true
hitl: false
risk: medium
---

# Keep Recovered Denial Records In Their Original Tenant And Day

## Description

The local daily security log refuses restored records from another tenant or day without acknowledging a new denial record. Valid same-partition recording and exact retry retain their existing behavior.

## Requirements

- **R8 — Refuse foreign state.** IF restored observations include a foreign tenant or day, THEN the fold shall reject the recording as `InvalidObservation`.
- **R10 — Preserve rejected state.** WHEN the fold rejects the restored scope, the fold shall preserve the original state after replaying the rejection.
- **R10 — No successful event on refusal.** WHILE restored scope is rejected, the fold shall emit no `SecurityEventRecorded` event.
- **R13 — Record only once.** WHEN a new valid observation targets matching state, the fold shall emit one `SecurityEventRecorded` event.
- **R13 — Recover exact retry.** WHEN the original observation is retried against matching restored state, the fold shall return a no-op.
- **R13 — Preserve conflict.** IF a retry changes facts for a recorded observation ID, THEN the fold shall reject it as `ObservationConflict`.

## Invariants & Boundaries

- AD-30 private exact-target `SecurityEventLog(RoutingTenantId, UtcDay)` contract and content-free fields only. No event or snapshot schema, routing, public operation, or host wiring changes.
- Agents Runtime Maintainer owns this local slice. Amelia is the proposed builder. Platform retains ownership of the installed spool, restricted worker and credentials, replica failure model, and backup/restore evidence.
- No Live, Full, Phase 0 or owner qualification command. No change to original 5.4 Live acceptance, the 5.5 or 6.1 holds, dependency availability, or RQ-1.

## Verification

| Input after JSON round trip | Expected result |
| --- | --- |
| Foreign tenant, wrong day, or mixed scope and a new observation ID | `InvalidObservation`, zero `SecurityEventRecorded` events, unchanged serialized folded state after replaying the rejection |
| Mixed scope and a retry of the unchanged, correctly scoped original | `InvalidObservation` rather than a no-op acknowledgement, zero `SecurityEventRecorded` events, unchanged folded state |
| Matching scope and a new valid ID | One accepted event and one new observation |
| Matching scope and the original ID | Exact original is a no-op. Changed facts conflict without replacing it. |

Capture red and green xUnit XML for `Hexalith.Agents.Tests.SecurityEventLogTests`, then run the full `Hexalith.Agents.Tests` project individually in Debug/source mode with no skips. Use `run-with-temp` and the documented `source_dotnet` preparation. Retain the source revision, build-preparation receipt, commands, build logs, `red.xml`, `green.xml`, and `domain.xml` outside `TMPDIR` under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-12-security-event-log-scope/`. Report local fold evidence only.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13
- decision — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- local baseline evidence — _bmad-output/implementation-artifacts/tests/story-5-4-build-resume-2026-11-15/verification.json, `disposableNet11Diagnostic.focusedTests`

## Notes

- Decision: 2026-12-08 — Approved as a separate local story. No build is started and no original Live acceptance is satisfied by this ticket.
- Risk is medium because accepting mismatched recovered state would invalidate exact tenant/day audit isolation.
