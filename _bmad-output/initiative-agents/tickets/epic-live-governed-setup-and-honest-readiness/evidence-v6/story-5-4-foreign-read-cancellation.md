---
title: '5.4 Local read cancellation classification'
status: built
review: quick
review_source: pinned
lenses_ran: [quick]
baseline_revision: '76ca42f68b4f24d816f749972ade2b5455919c9f'
risk: medium
route: full
context:
  - AGENTS.md
  - _bmad-output/initiative-agents/deferred-work.md
  - _bmad-output/initiative-agents/external-dependency-register.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

# Story 5.4 local read cancellation

<frozen-after-approval>

Implement only the approved foreign cancellation slice in the deferred ledger. When a named dependency read throws an `OperationCanceledException` and the request token is not cancelled, use the existing typed, content-safe failed-read path. When the request token is cancelled, propagate cancellation, including when another fault arrives after cancellation. Check retained authority before mapping the failure. No successful, missing, pending-as-success, or protected response may be derived from the failed dependency read. An authorized setup may still return verified setup with per-source basis Unavailable, as for other resolver faults.

| Boundary | Foreign cancellation | With retained authority expired |
| --- | --- | --- |
| Current Human/Tenants lookup | No roles granted; tenant evidence unavailable | Previously accepted Human evidence no longer authorizes the tenant role read |
| Approver read or confirmation, Parties identity read | Existing typed unavailable evidence | Existing invalid-evidence result; no accepted candidate or Party |
| Query authority acquisition | NotAuthorized, no subsequent protected reads | NotAuthorized |
| Setup/catalog/audit protected read | Unavailable without payload data | NotAuthorized without payload data |
| Setup approver enrichment | Per-source basis Unavailable | Setup caller returns NotAuthorized if its retained authority expired |
| Catalog stream head | Not current; never missing-stream truth | Raise the existing authority-expired signal for the caller to deny |

Keep the parent Story 5.4 and its full plan `in-progress`. Do not execute Live/Full verifiers, owner commands, or unavailable external seams. Use only in-process fakes for missing dependencies and local source verification. Do not edit the dependency register, sibling source, CI/CD files, or unrelated deferred entries.

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents.Server/Ports/{ProjectedTenantAccessReader,HttpAgentAdministrationContextProvider,ProjectedApproverPolicyResolver,PartiesAgentPartyDirectory,ProjectedProviderCatalogReader}.cs` own authorization evidence, typed port failures, and explicit local availability gates. Do not loosen a gate or change the Parties invalid-evidence contract. In the tenant reader, keep the already-verified actor interval available to classify a failed tenant-role read. In the approver resolver, preserve the observed-clock recheck after a failed source read and the existing all-unavailable confirmation fallback.
- `src/Hexalith.Agents.Server/Projections/ProviderCatalogReadFreshness.cs` distinguishes a verified missing stream from all other failed head reads, and already rechecks retained authority for other faults. Preserve the explicit authority-expired exception. Catalog queries and the reader should recognize the same authority-expired signal. Caller cancellation still takes precedence.
- `src/Hexalith.Agents.Server/Application/Queries/{AgentSetupQueryHandlerBase,ProviderCatalogQueryHandlerBase,AgentInteractionAuditQueryHandlerBase}.cs` distinguish authority acquisition from later evidence reads. Preserve query-origin and scope checks, and use existing typed failures. In catalog queries, keep ordinary head mismatch/pending behavior, but do not confuse foreign cancellation with a successful pending list. `src/Hexalith.Agents.Server/Application/Agents/AgentSetupBasisEnricher.cs` uses its existing per-source failure basis, while its callers already recheck authority after the await. Other operation or write catches are not part of this slice.
- `test/Hexalith.Agents.Server.Tests/SetupReadCancellationAdmissionTests.cs`: update the two named foreign-OCE tests to verify denial/unavailability and no downstream calls. Extend existing local evidence, catalog, and audit suites with coverage of the affected classes, expiration during fault, and an actual caller-cancellation control. Reuse `Story54TimeProvider` rather than sleeping. Parties coverage must run in source mode with a substitute identity client.

## Tasks & Acceptance

- [x] Update the named production boundaries with the policy above, preserving normal scope, cancellation and pending semantics.
- [x] Verify the two changed setup assertions and add local cases for actor/tenant authority, approver, Parties, setup enrichment, catalog projection/head, and audit, including expiry precedence and no disclosure or later protected lookups.
- [x] Record local evidence and close only the scoped ledger item after verification. Do not advance the parent story status.

## Verification

Use the Debug/source preparation and `source_dotnet` wrapper from CONTRIBUTING inside `run-with-temp`. Build the Server test project and run it independently with Microsoft.Testing.Platform, or invoke the built assembly with `-class` for focused suites. Keep compile/test logs outside the disposable directory. No Live/Full or owner-command execution.

The final Debug/source build had zero warnings and errors. The affected suites passed 604/604 and the full Server assembly passed 3,220/3,220 with zero skips. See the [verification evidence](story-5-4-foreign-read-cancellation-evidence.md).

## Review Triage Log

| Quick finding | Verdict | Evidence and route |
| --- | --- | --- |
| A gateway-wrapped transport cancellation can still produce pending success. | Medium, patched | The pinned EventStore client puts a non-caller `TaskCanceledException` in a 503 with `Reason = "gateway-timeout"`. Routed the exact wrapped case through the existing safe cancellation signal with expiry precedence, and verified current, expired, and non-matching wrapper behavior. |
