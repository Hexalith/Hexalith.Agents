---
title: '5.4 Tenant Provider Enablement Projection Fold Scope'
type: bugfix
ticket: ''
created: '2026-12-06'
status: built
baseline_revision: 'ea338b3bb0e89f1a4909e887b20a81443a4b3ca8'
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The incremental tenant provider fold trusts a stored projection retrieved under the requested key even if its embedded tenant differs. A first rejection event also leaves a valid empty seed without a tenant, making that checkpoint unreadable.

**Approach:** Reject an invalid current projection before folding. Bind a valid empty seed to the requested tenant so a rejection-only checkpoint persists with no revision change, entry, or successful command confirmation. This is only the deferred `TryFold` fix. Story 5.4 stays in progress, and Live and Full qualification are out of scope.

</frozen-after-approval>

## Implementation Notes

Oneshot for a localized guard and initialization in `TenantProviderEnablementProjectionHandler.TryFold`, using the existing `IsScopedTo` predicate and focused persisted-state tests in `TenantProviderCatalogIntegrationTests`. The tenant isolation impact gives this slice medium risk.

Validate the persisted seed before checking its checkpoint or applying events. Initialize the fold's tenant from the request only after the seed passes scope validation. A rejection remains a domain no-op and advances only projection bookkeeping.

The original handler failed all three new Debug/source cases. It acknowledged a foreign checkpoint as already completed, wrote when a new event followed a foreign checkpoint, and left the tenant blank after the first rejection on an empty seed.

After the fix, the Debug/source Server build completed with zero warnings and errors. The four targeted Server suites passed 121 tests with zero failures and skips.

## Plan Change Log

## Review Triage Log

- Quick review found no in-scope patch. The payload-tenant observation requires an inconsistent stored event: the aggregate emits the rejection tenant from its command envelope and EventStore dispatches from the addressed stream. The rejection contributes no payload fields or successful command identity to the projection. Validation of corrupted event payloads is outside this stored-projection fix.
- JSON `null` with an ETag is distinguishable at the store boundary, but is not a projection containing foreign state. Both canonical write paths supply a non-null model, and null-as-absent behavior is unchanged by this patch. Malformed storage recovery is outside this slice.

## Verification

- Use the `CONTRIBUTING.md` source setup under `run-with-temp`, then build `test/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj` in Debug with `source_dotnet build` and a fresh artifacts path.
- Invoke the built Server test assembly with `source_dotnet` and xUnit `-class` selectors for `TenantProviderCatalogIntegrationTests`, `ProviderCatalogCoordinationIntegrationTests`, `ProviderCatalogReadProvenanceTests`, and `ProjectedProviderCatalogReaderTests`. Verify the new cases fail against the original handler and pass after the fix.
- Run `git diff --check`. Do not run any Live or Full qualification command.
