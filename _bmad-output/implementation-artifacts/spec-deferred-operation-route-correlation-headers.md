---
title: 'Forward correlation headers on the remaining Agents operation routes'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Both public HTTP route families discard the caller's correlation ID on the remaining administration, interaction, proposal, status, audit, and migration paths.

**Approach:** Bind and forward the optional raw correlation consistently with existing operations. Keep out-of-scope writes unavailable, leave idempotency unchanged, and authorize migration before validating a supplied correlation. Use an accepted migration correlation only as a trace ID for its existing commands.

</frozen-after-approval>

## Implementation Notes

- `AgentsOperationEndpoints` uses the same optional header metadata and correlation-only options for all 35 remaining client routes. Absent correlation leaves the options absent. The existing raw-header boundary preserves explicit blanks and delimiters between duplicate values. These routes use the header for correlation only and do not adopt an idempotency header. The upstream dependency gate and the existing results of unavailable clients are unchanged.
- Migration keeps its public method and result shape. The internal HTTP entry point validates nonempty canonical ULIDs after platform-operator authorization and before reads or dispatch. All migration command branches use a supplied trace without reusing it for message IDs. Omitting the trace preserves independent generation.
- HTTP coverage verifies every mapped handler's optional correlation metadata, exact raw forwarding across the remaining client groups, canonical-only echo/no effects on all seven deferred administration writes, and both route families' migration outcomes with persisted targets.
- The Release Server test project built with 0 warnings and 0 errors. All 211 focused endpoint and migration tests passed with no failures or skips.

## Review Triage Log

- Patched verification to separate the idempotency key from both request traces, cover two successive migration requests including a multi-tenant inventory, and assert raw forwarding on a representative proposal mutation.
- Rejected as outside this binding change: changing the upstream dependency-gated response, adding result behavior to unavailable clients, or consolidating all canonical ULID validators. Their existing contracts remain intact.
