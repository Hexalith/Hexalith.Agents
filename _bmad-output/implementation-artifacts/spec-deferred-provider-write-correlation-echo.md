---
title: 'Align provider catalog write correlation echoing'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Some provider-catalog write denials discard a valid caller-supplied correlation ID. Invalid caller-supplied idempotency keys must not cause a replacement correlation ID to be generated or returned.

**Approach:** Use the same canonical-only correlation echo on pre-dispatch authorization denials. Validate supplied write identities before generating missing ones, without changing authorization precedence or the canonical identities of dispatched attempts and their receipts.

</frozen-after-approval>

## Implementation Notes

- `EventStoreProviderCatalogOperations` uses one canonical-only denial path for platform and tenant pre-dispatch authorization. Tenant enablement also preserves the supplied correlation on explicit authority expiry or a mapped authorization error from a prerequisite read. Tenant data-handling decisions preserve it when the preflight read denies authority.
- The tenant dispatch path checks supplied identities before minting missing ones, matching the platform path. Generated identity checks and command receipt identity are unchanged.
- The direct provider write tests cover canonical, malformed and omitted correlation on denial, and invalid keys with and without a canonical correlation, asserting no identity generation, capability probe, read or dispatch. The authority lifetime tests cover denials following a prerequisite read and faults that coincide with authority loss.
- Local expiry during admission and explicit no-dispatch denials echo only caller-supplied canonical correlation, even when allocation already occurred. A gateway rejection after submission was attempted still uses the issued correlation.
- Legacy and versioned HTTP tests require null correlation on rejected blank or duplicate identity headers when no canonical correlation was supplied. Both authorization and validation failures echo a supplied canonical correlation when only the idempotency key is invalid.

- The Release Server test project built with 0 warnings and 0 errors. Focused xUnit verification passed all 301 provider operation cases, 167 authority lifetime cases, and 7 HTTP cases with no failures or skips.

## Review Triage Log

- Medium, patched. Authority loss between identity allocation and submission previously returned a generated correlation on local denials. Tests distinguish this from a gateway rejection of an attempted submission.
- Medium, patched. HTTP invalid-key tests allowed a generated ULID in prohibited cases. The controls now require the exact expected caller correlation or null.
- False for this scope. An unverifiable freshness stream head is intentionally unavailable, not a local authorization refusal. Freshness classification is unchanged.
