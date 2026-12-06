# Story 5.4 local read cancellation evidence

Verified on 2026-12-06 against baseline `76ca42f68b4f24d816f749972ade2b5455919c9f` plus the [approved local slice](story-5-4-foreign-read-cancellation.md).

The named authority and protected reads now use their typed no-data fallback for cancellation unrelated to the request. Request cancellation still propagates, including when a different fault arrives after cancellation. Expired retained authority denies before any protected response or later lookup. Catalog head cancellation is neither verified absence nor ordinary projection lag. An authorized setup keeps its verified data when approver enrichment fails and marks the affected basis unavailable.

The Server test project built in Debug/source mode without warnings or errors using Builds Module CLI 6.15.3 and the documented `source_dotnet` wrapper inside `run-with-temp`. After the review patch, the full Server assembly passed **3,220 of 3,220** cases. The six touched suites passed **604 of 604**, including 81 source-mode Parties cases. No tests were skipped or not run. The new Parties cases substitute the identity client. The regression matrix covers safe typed results, expiry precedence, actual request cancellation, and no disclosure or later protected lookups.

The review follow-up routes the gateway's exact 503 `Reason = "gateway-timeout"` wrapper with an inner cancellation through the same safe head failure. The rebuilt `ProviderCatalogAuthorityLifetimeTests` passed **187 of 187** cases, including wrapped cancellation under current and expired authority and a separate `ReasonCode` control that preserves ordinary pending semantics.

No Live/Full verifier, owner command, or unavailable external seam was executed. This evidence does not change dependency availability or the parent Story 5.4 or full plan status.
