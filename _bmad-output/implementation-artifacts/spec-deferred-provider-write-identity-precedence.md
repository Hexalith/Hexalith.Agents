---
title: 'Validate provider write identities before catalog prerequisites'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Platform catalog writes can report unavailable status capability or migration-only fields even though the caller supplied a malformed correlation ID or idempotency key.

**Approach:** Keep Platform operator authorization first, then validate any supplied write identities before the migration-only check or the exact system catalog status capability check. Preserve existing behavior for omitted IDs, rejected callers, and writes that pass validation.

</frozen-after-approval>

## Implementation Notes

- `EventStoreProviderCatalogOperations.CreateEntryAsync` and the shared `WriteAsync` use the established supplied identity validator before their respective preconditions. Generated identities remain validated at dispatch preparation, and the platform status-scope requirement is unchanged.
- `EventStoreProviderCatalogOperationsTests` exercises both sorts of malformed identity, unauthorized writes, the two distinct migration-only inputs, and omitted and canonical identities. Failure paths assert that they do not submit a command, and invalid or unauthorized inputs do not inspect the status reader.
- A capable status reader lets each independently omitted identity be generated while retaining the other supplied ID. HTTP coverage confirms malformed identities get 400 before an unsupported status probe, and a canonical control gets 503 after the exact scope probe.

## Review Triage Log

- Low, retain the two inexpensive validation calls on eligible create writes. The public create guard requires validation before migration checks, while the shared write guard serves the other commands. Avoid changing authorization sequencing to save a second parse.
- Medium, add independent omission controls. They assert the dispatched identities and exactly one corresponding identity factory call.
- Medium, exercise the HTTP route with malformed and canonical IDs against an unsupported reader. The former does not probe capability, and the latter probes only the reserved catalog scope.
- Low, add no-generation assertions to the malformed, migration-blocked, and unsupported-scope cases.
- Scope control, close only the identity-validation-precedence entry. The catalog correlation-echo follow-up remains independent.

## Verification

- Release build of `Hexalith.Agents.Server.Tests.csproj` passed with zero warnings and errors.
- The full `EventStoreProviderCatalogOperationsTests` class passed 232 cases, and the focused HTTP precedence test passed its malformed correlation, malformed idempotency, and canonical controls. Neither run skipped any cases.
- The exact commit message passed the released Hexalith.Builds commit policy.
