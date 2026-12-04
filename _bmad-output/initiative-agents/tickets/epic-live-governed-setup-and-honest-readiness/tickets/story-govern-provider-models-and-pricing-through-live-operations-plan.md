---
title: '5.3 Migrate Provider Governance to Platform Catalog and Tenant Enablement'
type: "feature"
created: '2026-09-23'
status: "done"
route: 'dispatch'
review_loop_iteration: 5
baseline_commit: '1d69f3f349b76716fca20ef126ae35ed4a6c4d40'
context:
  - '_bmad-output/initiative-agents/archive-v6/epic-5-context.md'
  - '_bmad-output/initiative-agents/archive-v6/epics.md'
  - 'references/Hexalith.AI.Tools/hexalith-state-instructions.md'
  - 'references/Hexalith.AI.Tools/hexalith-ux-instructions.md'
ticket: 3
baseline_revision: "1d69f3f349b76716fca20ef126ae35ed4a6c4d40"
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The shipped tenant-scoped catalog violates AD-2 and leaves `NC-5.3-PLATFORM-CATALOG-SCOPE` open. Tenant enablement and data-handling decisions are absent.

**Approach:** Migrate to one reserved-`system` ProviderCatalog stream per provider/model and tenant-scoped TenantProviderEnablement. Publish joined reads and versioned decisions through EventStore, API/client, and UI.

## Boundaries & Constraints

**Always:** Persist pure aggregate decisions through EventStore; freeze legacy writes without rewriting history. Platform Operators alone mutate catalog/enablement; tenant administrators make lock-bearing decisions on their own current terms. Check revisions, positive limits, explicit nonnegative prices, ISO currency, and non-reusable capability/pricing/data-handling versions. DataHandlingVersion changes only with retention, training use, processing regions, or retained terms reference; pricing version only with price/currency. Missing terms, zero price, missing acceptance, stale or unknown evidence block. Trusted server time starts one exclusive 30-day grace at the first unaccepted cumulatively tightening version; tightening means non-lengthening retention, movement toward opt-out, narrowed regions, and unchanged terms reference. Decline, loosening, incomparable terms, or expiry block. Authorize before disclosure; tenant reads show only enabled entries, without secret reference/configured state; platform reads may show these safe fields. Keep submitted/pending/confirmed truth and English/French parity.

**Never:** Do not choose among divergent legacy entries, delete history, infer callability, expose secrets, invoke a Provider, add its SDK adapter, or claim launch readiness. Story 5.4 owns signed-envelope ingress; 5.5–5.7 own readiness, host, and activation.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Migration | Legacy tenant entries | Deterministic `MigratedFrom` targets; repeat no-op; legacy frozen | Divergent same-key metadata conflicts |
| Governance | Platform mutation or tenant enablement | Expected-revision events/projections; terms required to enable | Wrong principal, stale or invalid input rejects |
| Terms | Named version, justification | Durable accept/decline, actor/role, exact confirmation, current/in-force versions | Superseded, blank, divergent duplicate, cross-tenant rejects |
| Tightening | Successive versions | Cumulative comparison; one exclusive deadline | Decline, loosening, missing diff, expiry blocks |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs` — reuse pure validation; replace tenant-wide state with `system` entry ownership.
- `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogAdministrationOrchestrator.cs` — replace tenant target/`IsProviderAdmin` with Platform scope and entry ID; reuse dispatcher.
- `src/Hexalith.Agents.Server/Projections/ProviderCatalogReadModelAddresses.cs`, `src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs`, `src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs` — replace tenant catalog slots with authorized platform/tenant join.
- `src/Hexalith.Agents.Server/Application/Agents/ProviderSelectionVerdict.cs`, `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor`, and `TenantProviderCatalog.razor` — honor tenant terms eligibility and confirm the exact submitted command, including no-op and rejection outcomes.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderDataHandlingRecord.cs`, `TenantProviderCatalogEntryView.cs`, and `Commands/CreateProviderModelEntry.cs` — add terms, tenant-safe view, versions, revisions, provenance, and rejections.
- [x] `src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs` and `src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementAggregate.cs` — implement platform entry and tenant enablement/decision folds, validation, replay, and nonextending grace.
- [x] `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs` and `ProviderCatalogAdministrationOrchestrator.cs` — migrate deterministic targets, freeze legacy writes, enforce authority before dispatch.
- [x] `src/Hexalith.Agents.Server/Projections/TenantProviderEnablementProjectionHandler.cs`, `src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs`, and `src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs` — persist/join read models; hide absent and nonenabled entries alike.
- [x] `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs`, `src/Hexalith.Agents.Client/IProviderCatalogOperations.cs`, `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor`, and `src/Hexalith.Agents.UI/Resources/AgentsResources.fr.resx` — expose scoped writes/reads, acceptance, grace, and truth stages with English/French resources.
- [x] `test/Hexalith.Agents.Tests/ProviderCatalogAggregateTests.cs`, `test/Hexalith.Agents.Server.Tests/ProviderCatalogEventStoreIntegrationTests.cs`, `test/Hexalith.Agents.UI.Tests/ProviderCatalogUiTests.cs`, and `eng/verify-story-5.3.ps1` — prove migration/replay, persisted end state, isolation, grace, UI, and secret sweep; close `NC-5.3-PLATFORM-CATALOG-SCOPE` in `_bmad-output/initiative-agents/external-dependency-register.md` only after evidence is accepted.
- [x] `src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs`, `src/Hexalith.Agents.Server/Application/Agents/ProviderSelectionVerdict.cs`, and `src/Hexalith.Agents.Server/Projections/TenantProviderCatalogViewFactory.cs` — fail selection/activation closed when tenant terms are unaccepted or expired or the authoritative platform stream is ahead of its projection; preserve pending truth for an absent projection. Add live-reader and interaction/activation tests in `test/Hexalith.Agents.Server.Tests`.
- [x] `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs`, `src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionFold.cs`, `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor`, and `TenantProviderCatalog.razor` — correlate platform and tenant writes to their exact EventStore command outcomes; show a terminal safe rejection, confirm the submitted message only, and confirm an authoritative no-op without waiting for a new event. Cover concurrent writers, no-op retries, and rejection in server and UI tests.
- [x] `src/Hexalith.Agents.UI/Components/Pages/TenantProviderCatalog.razor`, `ProviderCatalog.razor`, and `src/Hexalith.Agents.UI/Resources/AgentsResources*.resx` — render the effective time and any tightening declaration with its field-level diff for tenant review, use a localized boolean control for training use, and clear prior decision truth on selecting another entry. Cover English/French rendering and the Fluent switch accessible role/change behavior in UI tests; native browser key handling awaits the platform host.
- [x] `src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionHandler.cs` and `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs` — allow already-committed legacy deliveries to finish projecting and refuse migration while any inventoried legacy stream is behind its authoritative checkpoint. Test a delayed legacy delivery before migration and an exact repeat after catch-up.
- [x] `src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs` — compare the tenant enablement stream head as well as the platform entry stream head before returning a selectable entry. A committed tenant disable or decline awaiting projection must block selection and activation; test both races.
- [x] `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs` and `src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionHandler.cs` — reject an existing enabled platform target when all inventoried legacy sources for that key are disabled; preserve the prior disabled-target to enabled-source upgrade for a later tenant. Use the legacy tenant stream checkpoint when an older read model has no per-stream checkpoint. Test both status directions and delivery at sequence two after a pre-upgrade projection.
- [x] `src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs`, `src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionFold.cs`, `ProviderCatalogViewFactory.cs`, and `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor` — require expected capability version on public platform updates, reject corrupt projection payloads without acknowledging them, and keep a missing platform projection pending in both its read result and operator UI state. Test stale/no-version update, corrupt delivery, and missing model truth/state.
- [x] `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs` — distinguish an unavailable platform read from a provider/model that is genuinely absent before tenant enablement, with focused tests.
- [x] `src/Hexalith.Agents.UI/Components/Pages/TenantProviderCatalog.razor` and `ProviderCatalog.razor` — preserve per-entry pending locks for DataHandlingAcceptance and ProviderCatalogMutation after polling times out until each exact command has terminal truth, while unrelated entries remain usable; expose editable text-generation and safe capability flags; let an operator explicitly clear a configuration reference without rendering its stored value. Test pending resubmission for both families, capability edits, and clearing.
- [x] `references/Hexalith.EventStore/tests/Hexalith.EventStore.Server.Tests/Commands/CommandStatusControllerTests.cs`, `references/Hexalith.EventStore/tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs`, `eng/verify-story-5.3.ps1`, and `test/Hexalith.Agents.UI.Tests/ProviderCatalogGovernanceUiTests.cs` — assert the status API returns and the gateway reads the owning tenant, include both focused status tests in the story gate, and assert both exact formatted tenant-review times in English and French.
- [x] `src/Hexalith.Agents.Server/Projections/TenantProviderCatalogViewFactory.cs` and `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs` — preserve pending detail truth when a projection is absent and compare tenant and known platform stream heads before public tenant list/detail calls claim `Current` or `ProjectionConfirmed`; if completeness cannot be proven, return pending truth. Test absent projection and delayed terms/disable projections through the public query path.
- [x] `src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs` and `src/Hexalith.Agents.UI/Components/Pages/TenantProviderCatalog.razor` — reevaluate the exclusive grace deadline after awaited stream reads before returning a selection result, and refresh a tenant page when its displayed grace deadline arrives. Test the in-flight deadline crossing and an open page crossing the deadline.
- [x] `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor` — permit disabling tenant enablement without platform terms, and retain exact pending outcome evidence for a tenant/model enablement write after polling times out. Test disable-without-terms and prevent same-target resubmission while unrelated targets remain usable.
- [x] `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs` — compare existing platform and tenant target projections to their authoritative stream heads before preflight/repeat results; correlate dispatched migration commands to their exact terminal status so a rejection is not reported as pending or confirmed by another command. Test stale-target no-op/conflict and rejected dispatch.
- [x] `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs` and `references/Hexalith.EventStore/tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs` — report a missing command status as unverifiable unless submission evidence exists, and assert a completed zero-event HTTP status deserializes `EventCount = 0` for no-op confirmation.
- [x] `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs` and `src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs` — apply authoritative platform and tenant stream-head checks to every operator list/detail, operator enablement inspection, and tenant EventStore `/query` result before labeling it current or confirmed; keep absent or unverifiable data pending. Test both read surfaces with delayed platform and tenant projection deliveries.
- [x] `src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs` — when an operator enables a tenant immediately after a platform create, distinguish a committed platform stream with lagging projection from an absent entry, returning unavailable/pending rather than `NotFound`. Test that race.
- [x] `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor`, `TenantProviderCatalog.razor`, and a session-scoped pending-command store — retain per-resource pending command identities and locks across component navigation and browser refresh for `ProviderCatalogMutation` and `DataHandlingAcceptance`; restore exact pending truth, and release only after the same command's terminal result. Test navigation and the persisted store boundary without exposing secret data.
- [x] `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs` — before reporting `ProjectionConfirmed`, recheck all migrated platform and tenant targets against their authoritative stream heads and expected metadata/status so a concurrent mutation earlier in a multi-entry run is detected. Test a mutation after an earlier target is confirmed but before the final result.
- [x] `src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs` and `references/Hexalith.EventStore/tests/Hexalith.EventStore.Server.Tests/Actors/CoordinatedCommandActorTests.cs` — reject undefined `SafeCapabilityFlags` bits on create/update and test a fenced stale-source command after target reconciliation misses, proving it cannot mutate tenant state. Include the focused EventStore case in the story gate.
- [x] `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs` — retain initial legacy source and confirmed target checkpoints, recheck source stream heads and target checkpoints at the end, and refuse confirmation after an intervening source event or a target disable/re-enable even when final metadata/status matches. Test both multi-entry races without losing prior no-op and conflict behavior.
- [x] `src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs` and tenant query handlers — evaluate grace eligibility after authoritative stream reads, using an injectable clock; a deadline crossed during a delayed query must not return selectable Grace truth.
- [x] `src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs` — when a tenant-enabled key has no platform projection, check its named authoritative platform stream and return unavailable/pending rather than absence if committed; preserve hidden/absent indistinguishability before any platform-specific read. Test delayed create, hidden, and absent keys.
- [x] `src/Hexalith.Agents.Contracts/ProviderCatalog/Commands/EnableProviderModelEntry.cs`, `DisableProviderModelEntry.cs`, and `src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs` — require a caller-observed lifecycle revision or stream sequence on enable/disable, reject stale intent, and carry the value through API/client/UI and migration. Test two operators with stale intent while retaining exact retry behavior.
- [x] `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor` — key tenant enablement pending state by tenant and provider/model so tenant A cannot block tenant B, and offer a disabled create option that can stage an entry before terms are complete. Test both UI cases.
- [x] `test/Hexalith.Agents.Server.Tests/ProviderCatalogCoordinationIntegrationTests.cs` and `test/Hexalith.Agents.Server.Tests/TenantProviderCatalogIntegrationTests.cs` — prove a fenced provider command reaches the real source-terms coordinator and a skipped tenant event leaves its persisted checkpoint unchanged and tenant reads pending; include both in the story gate.

**Acceptance Criteria:**
- Given a Platform Operator, when a valid catalog command commits, then only the `system` entry changes and replay preserves terms, pricing, versions, and enablement.
- Given a Platform Operator, when tenant enablement changes, then only that tenant's EventStore state changes; incomplete terms and tenant-admin mutation reject.
- Given legacy entries, when migration repeats, then targets match, the repeat is a no-op, and divergent entries conflict without rewriting history.
- Given an authorized tenant reader, when projections join, then only enabled entries appear, hidden keys resemble absent keys, and no configuration state leaks.
- Given current terms, when a tenant administrator accepts or declines, then durable evidence records exact rendered fields/justification; stale or cross-tenant decisions preserve state.
- Given successive terms, when eligibility is evaluated at the deadline, then only declared cumulative tightening grants nonextending grace until that instant.
- Given unaccepted or expired tenant terms or a platform projection behind the committed stream, when selection or activation reads the catalog, then the verdict blocks and no `Valid` selection is recorded.
- Given a no-op, rejected, or concurrently superseded governance command, when its caller checks write truth, then only that command's authoritative result determines confirmation and another writer's projection cannot confirm it.
- Given an accepted legacy event awaiting projection, when migration begins, then it waits or returns pending without copying a stale legacy entry; after the delivery it migrates once and repeats as a no-op.
- Given a committed tenant disable or decline awaiting projection, when selection or activation reads the joined catalog, then it blocks until the tenant projection catches up.
- Given a pre-upgrade legacy projection or an existing platform target with mismatched enablement, when migration resumes, then sequence-two legacy delivery can catch up, an enabled target with disabled sources conflicts before dispatch, and a disabled target can upgrade for a later enabled source.
- Given a pending tenant decision whose poll times out, when the administrator tries to submit another decision for that entry, then the prior command remains locked until exact terminal truth is obtained.
- Given a pending platform catalog mutation whose poll times out, when the operator tries another mutation for the same provider/model, then the prior command remains locked while unrelated entries stay usable.
- Given a Platform Operator editing a model, when text generation, safe capability flags, or the configuration reference need changing, then the UI submits those explicit choices without disclosing a stored configuration reference.
- Given a public tenant catalog read while a platform or tenant stream is ahead of its projection, when truth is presented, then it remains pending and does not assert current terms or absence.
- Given an exclusive grace deadline crossed during selection or while the terms page is open, when eligibility is used or shown, then the post-deadline verdict is blocked and the page refreshes its status.
- Given a migration repeat against a stale target projection or a dispatched command with a terminal rejection, when migration reports its result, then it does not claim a no-op or confirmation from that stale or unrelated projection.
- Given an operator or EventStore query read while a committed catalog, tenant enablement, or terms change awaits projection, when the result is shown, then it remains pending rather than claiming current truth.
- Given a pending catalog mutation or terms decision, when the user navigates away and returns or refreshes the browser session, then the same resource remains locked under its retained message ID until exact terminal truth is checked.
- Given a concurrent target mutation during multi-entry migration, when its final result is formed, then every target is revalidated before confirmation.
- Given an admitted legacy event or a target disable/re-enable during migration, when final confirmation is formed, then changed source or target checkpoints prevent a false confirmation even if final metadata/status looks equal.
- Given a tenant query whose stream-head check crosses an exclusive grace deadline, when its result is serialized, then eligibility reflects the later instant and cannot be selectable under expired grace.
- Given an enabled tenant key whose platform create has committed but is unprojected, when selection reads it, then it remains unavailable rather than absent; a hidden tenant key still resembles an absent key.
- Given stale operator lifecycle intent, when a later enable or disable command executes, then it rejects against the observed revision; exact retries retain their prior outcome.
- Given pending enablement for tenant A and the same model in tenant B, when the operator edits tenant B, then only tenant A stays locked; a disabled model can be created through the operator UI without completed terms.

### Review Findings

Code review 2026-09-24, chunk (a): contracts and domain aggregates (`src/Hexalith.Agents.Contracts`, `src/Hexalith.Agents`), diff `1d69f3f..bd181c0`. Chunks (b) server/EventStore coordinator, (c) UI/client, and (d) tests/verifier remain to be reviewed.

- [x] [Review][Patch] Block selection when either unit price is zero [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:712] — Decision 2026-09-24: keep storing explicit nonnegative prices, but `HasValidPricing` (and the mirrored server `ProviderSelectionVerdict`) must fail with `Unpriced` when the input or output unit price is 0, so zero-priced entries are never selectable and cost accounting never reads 0.
- [x] [Review][Patch] Latest terms decision wins; decline blocks only the declined current version [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementAggregate.cs:131] — Decision 2026-09-24: a different decision (or a different administrator) on the same current version records a new `ProviderDataHandlingDecided` at the next revision; an identical decision by the same actor stays a no-op. `TenantProviderEligibility.Evaluate` returns `Declined` only when `DeclinedVersion` equals the current version, and `AcceptanceRequired` (blocked, no grace) when a newer version exists. Rationale: `DataHandlingVersion` advances only on field change, so a final decline could never be recovered.
- [x] [Review][Patch] Public create/enablement accept migration-only fields [src/Hexalith.Agents.Contracts/ProviderCatalog/Commands/CreateProviderModelEntry.cs:12] — `MigratedFrom` and `InitialCapabilityVersion` bind straight from the public request body; any non-null (even blank) `MigratedFrom` disables version-1 creation rules and records fabricated provenance. The same holds for `SetTenantProviderModelEnablement.MigratedFrom`. Reject these fields on the public write path so only `ProviderCatalogMigrationService` can supply them.
- [x] [Review][Patch] Exact-duplicate create with terms is rejected, not a no-op [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:681] — `SameTerms` compares `EffectiveAt`, which `EventStoreProviderCatalogOperations.Stamp` rewrites with server time on every submission, so a resubmitted identical create returns `ProviderModelEntryAlreadyExistsRejection`. The existing no-op test uses a fixed fixture timestamp and cannot see it; add a test whose duplicate differs only in `EffectiveAt`.
- [x] [Review][Patch] ISO currency set depends on host ICU and throws under invariant globalization [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:541] — The static initializer throws `ArgumentException` under `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1` (verified by probe), which becomes a `TypeInitializationException` for the whole aggregate; with ICU the accepted set varies by ICU version and omits valid ISO 4217 codes. Use a static ISO 4217 list.
- [x] [Review][Patch] Tenant enablement no-op ignores a null `MigratedFrom` [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementAggregate.cs:83] — `Apply` keeps the first provenance (`??=`), but the no-op check requires equality, so re-sending the same enabled state without provenance emits an event, bumps the tenant revision, and staleness-rejects concurrent decisions without changing state.
- [x] [Review][Patch] Test the terms-history fold that drives tenant eligibility [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogState.cs:89] — No test folds create plus terms-changing updates through `Apply` and checks `DataHandlingHistory` and the resulting eligibility; dropping the history append would leave a tenant `Current` under loosened terms with every test green.
- [x] [Review][Patch] Test the "terms required to enable" rejections [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:694] — Neither the create (`Enabled` with null terms) nor the enable (`DataHandling: null`) rejection is asserted anywhere.
- [x] [Review][Patch] Test platform selectability without terms [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogInspection.cs:95] — No sibling not-selectable test covers an enabled entry with null or version-0 terms.
- [x] [Review][Patch] Test the decline decision round trip [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementState.cs:47] — Every decision test uses `Accepted = true`; no test handles, applies, and evaluates a decline.
- [x] [Review][Patch] Test tightening-declaration rejections [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:632] — Client-supplied declarations on create/update and `DeclareDataHandlingTightening` with loosened or unchanged terms are rejected without any test; removing the check would let a caller forge the declaration that grants grace.
- [x] [Review][Patch] Complete XML docs for new public contracts [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderDataHandlingRecord.cs:5] — `ProviderDataHandlingRecord` lacks `<param>` for `EffectiveAt` and `TighteningDeclaration`; new command/event records and `TenantProviderEnablementAggregate.Handle` overloads lack param/returns docs required by the repository standard.
- [x] [Review][Defer] Pricing-version and initial-capability-version validation is untested [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:585] — deferred: today's UI always sends `PricingVersion: 0`; add theory rows when this area is next touched.
- [x] [Review][Defer] Raw EventStore command submission may bypass server stamping of `EffectiveAt`/`DecidedAt` [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:647] — deferred (maybe-false, medium if true): the aggregate trusts payload times and only `EventStoreProviderCatalogOperations` stamps them; settle by confirming whether the external EventStore gateway host (DW-21) exposes generic command submission for `provider-catalog`/`tenant-provider-enablement` to operators or tenant administrators.

**Rejected (chunk a):**

- rejected by decision 2026-09-24 — Tenant views disclose the Platform Operator's `TighteningDeclaration.ActorUserId`: PRD FR-4 (prd.md:207) makes the declaration and diff tenant-visible Audit Evidence, and the coordinator's exact rendered-terms confirmation depends on tenants receiving the full record.
- false — Retried enablement/decision returns `StaleRevision` instead of no-op: exact retries are deduplicated by EventStore message-ID idempotency (coordinator digest includes `MessageId`); revision-before-value ordering is the deliberate B7/E5 fix.
- false — `ConfirmedTerms` / enablement `CurrentTerms` unvalidated or fabricable: `AgentsProviderCatalogCoordinationPolicy.Validate` requires an exact rendered-snapshot match with the authoritative platform terms before tenant mutation.
- false — Operator controls `EffectiveAt`, future-dated terms treated as current, `AddDays` overflow near `MaxValue`: the public write path stamps `EffectiveAt` and `DecidedAt` from the server clock (raw-gateway residual deferred above).
- false — `Assign` NRE on null regions: `Validate` rejects null regions before `Assign`/`SameTerms` on create and update.
- false — Legacy streams can no longer be updated/disabled: freezing legacy writes is required by the spec.
- false — `EntryKey` format change breaks snapshots: legacy streams deny every write before `FindEntry`, new `system` streams post-date the change, and migration reads projections rather than aggregate state.
- false — Migration imports only current terms: legacy entries carried no data-handling record (B5).
- false — `EffectiveAt`-only update silently dropped: `EffectiveAt` is server-stamped; no caller can express such a correction.
- false — View exposes mutable `DataHandlingHistory`: views are mapped from freshly replayed state that is not mutated afterward.
- false — `IsPlatformEntry` bypass on blank IDs: blank IDs are rejected by metadata validation before any event.
- false — `Apply(ProviderDataHandlingDecided)` revision drift: the handler emits only for existing enabled entries.
- false — Decision no-op uses `SameFields` rather than snapshot: the coordinator enforces the exact snapshot before the aggregate runs.
- low — Magic-string statuses/role names: no present divergence; converting to enums is more than a direct fix.
- low — No upper bounds on retention, regions, justification, `MigratedFrom`: adding guards; not met in normal use.
- low — Projection message IDs on domain state, `_ = Revision` no-op, redundant checks, `SameSnapshot` byte comparison: cosmetic, no named harm.
- low — Disabling a never-enabled tenant entry records a disabled entry: indistinguishable from absent for tenant reads.

### Review Findings — chunk 1 re-review (2026-09-24)

Code review 2026-09-24, group 1 of 4: domain aggregates (`src/Hexalith.Agents/{ProviderCatalog,TenantProviderEnablement}`), `src/Hexalith.Agents.Contracts/**`, and `test/Hexalith.Agents{,.Contracts}.Tests`, diff `1d69f3f..ac8bde5`. Groups 2 (server/EventStore/projections/API), 3 (client/UI), and 4 (docs/eng/submodules) remain to be reviewed.

- [x] [Review][Patch] Document and pin the adjacent-step tightening rule [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEligibility.cs:243] — Decision 2026-09-25: keep the current rule. Grace requires every pending version to cumulatively tighten the accepted terms and to carry a recorded declaration against its immediate predecessor; declarations are platform-level and cannot know each tenant's accepted version, and the rule fails safe. Add a sentence to the `Evaluate` XML doc and Design Notes, and a test pinning accepted retention 90 → v2 30 (declared) → v3 60 to `TermsChanged`.
- [x] [Review][Patch] Pin the governance receipt `effect` payload [src/Hexalith.Agents/ProviderCatalog/ProviderGovernanceDomainResult.cs:14] — No test asserts `{"effect":"Applied"|"AlreadyApplied"}` from the provider/tenant handlers, and every server receipt fixture passes a null `ResultPayload`, so `ReceiptEffect` is never exercised. Swapping the two strings would report an unprojected write as `ProjectionConfirmed` with all tests green. Add handler-level assertions and one `EventStoreProviderCatalogOperationsTests` case per effect.
- [x] [Review][Patch] Test that `LifecycleRevision` reaches the view and survives the projection round trip [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogInspection.cs:122] — Only aggregate state asserts it. Dropping the `ToView` argument or the `ProviderCatalogProjectionFold.ToState` mapping would make every UI enable/disable after the first toggle reject as `ProviderModelLifecycleRevisionRejected`, undetected.
- [x] [Review][Patch] Test the platform aggregate-id check on the `system` tenant [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderCatalogIdentity.cs:33] — The legacy-freeze tests fail on the tenant check first. Nothing proves that a `system` envelope addressed to another entry's stream is denied, and the coordination policy returns early for `provider-catalog`, so the aggregate is the only guard.
- [x] [Review][Patch] Test the tenant aggregate's rejection branches [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementAggregate.cs:43] — `EntryNotEnabled` (missing or disabled entry), `InvalidCurrentTerms` (enable with null, version-0, or invalid terms), blank `Justification` (`InvalidDecision`), and the superseded-version `StaleRevision` branch have no assertions. The idempotency-key decision path skips server visibility checks, so the aggregate is the only enablement guard. Also fix `TenantProviderEnablementAggregateTests.cs:122`: it sends `DataHandlingVersion = 2` with v1 `ConfirmedTerms`, so it hits `InvalidDecision` instead of the intended path, and it asserts no reason.
- [x] [Review][Patch] Test `ProviderDataHandlingPolicy.Validate` rules through create and update [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderDataHandlingPolicy.cs:13] — Add cases for empty, duplicate (case-insensitive), or malformed regions, an invalid or over-long terms reference, negative retention, and a skipped-ahead or reused explicit version. Each should assert `InvalidProviderDataHandlingRejection`. Only exhaustion is tested today, and the platform write path has no other validator.
- [x] [Review][Patch] Test every tightening dimension in `IsCumulativeTightening` [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderDataHandlingPolicy.cs:104] — Only longer retention is proven to withhold grace. Add cases for a changed terms reference, a move from training opt-out to opt-in, and an added processing region. Also add the version-0 terms selectability case the chunk (a) patch named.
- [x] [Review][Patch] Pin the persisted `EntryId` stream address with a golden value [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderCatalogIdentity.cs:19] — Every test derives expected ids by calling `EntryId`, so a formula change (length prefix, hex case) would orphan existing and migrated platform streams with all tests green. Pin one literal and add a `("ab","c")` vs `("a","bc")` separation case.
- [x] [Review][Patch] Make the enable/disable version-regression test reach its handlers [test/Hexalith.Agents.Tests/ProviderCatalogVersionRegressionTests.cs:77] — The commands omit `ExpectedLifecycleRevision`, so both are rejected with `ProviderModelLifecycleRevisionRejected` and the test passes without ever enabling or disabling. Pass revisions 1 and 2 and assert `IsSuccess`.
- [x] [Review][Patch] Remove the non-currency ISO codes `XXX` and `XTS` from the pricing currency set [src/Hexalith.Agents.Contracts/ProviderCatalog/Iso4217CurrencyCodes.cs:18] — ISO 4217 defines them as "no currency" and "reserved for testing". Today an entry priced in either passes `HasValidPricing` and is selectable.
- [x] [Review][Patch] Complete the XML `<param>`/`<returns>` docs the chunk (a) patch marked done [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderDataHandlingPolicy.cs:13] — Missing on all seven `ProviderDataHandlingPolicy` methods, on `TenantProviderEligibility.Evaluate`, on the `TenantProviderEnablementState.Apply` overloads, on `ProviderCatalogState.Apply(InvalidProviderDataHandlingRejection)`, and on the records `InvalidProviderDataHandlingRejection` and `TenantProviderEligibilityResult`.
- [x] [Review][Defer] Explicit pricing-version rule on update is untested [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:621] — deferred: already recorded in `../../../deferred-work.md` (chunk (a), 2026-09-24). The UI always sends `PricingVersion: 0`.

**Rejected (chunk 1 re-review):**

- false — Retry returns `StaleRevision`/lifecycle rejection instead of no-op: already adjudicated in chunk (a). Exact retries are deduplicated by EventStore message-ID idempotency.
- false — `DecideProviderDataHandling` stores unvalidated `ConfirmedTerms` and a client `DecidedAt`: the server validates the terms with `Validate`, stamps `DecidedAt`, and the coordinator enforces the exact platform snapshot.
- false — Caller-controlled `EffectiveAt` skews the grace deadline or overflows `AddDays`: `Stamp` sets `EffectiveAt` from the server clock on every public create/update.
- false — `RoleBasis = "Agents.PlatformOperator"` records an unchecked role: the server populates the provider-admin extension only for `IsPlatformOperator` contexts.
- false — Zero-priced entries become unselectable without explanation: this was the 2026-09-24 decision, surfaced by the `Unpriced` verdict.
- false — `Apply(ProviderDataHandlingDecided)` revision drift on a missing entry: the aggregate emits decisions only for enabled entries (chunk (a) and FE7).
- false — `EntryKey` format change breaks snapshots: `system` streams post-date the change, and legacy streams deny writes before `FindEntry` (chunk (a)).
- false — `IsPlatformEntry` fails open on blank IDs: blank IDs reach only identifier validation or `NotFound`, never an event (chunk (a)).
- false — `Evaluate` assumes sorted history: `Apply` appends only strictly increasing versions, and `Evaluate` re-sorts pending versions.
- false — Null `ProviderId` throws `ArgumentNullException` inside the aggregate: the server computes `EntryId`, which throws on null before dispatch, and the tenant path returns `ValidationFailed` (FE2).
- false — `MetadataUpdated` with null `DataHandling` wipes current terms: `Assign` returns the current terms when none are proposed, so the aggregate never emits null over existing terms.
- false — The view exposes a live mutable `DataHandlingHistory`: `ProviderCatalogProjectionFold.ToState` copies it, and views come from freshly replayed state (chunk (a)).
- low — `CurrentTerms` checked but not recorded on `TenantProviderModelEnablementSet`: the server replaces it with the authoritative entry terms. Recording it would add public event surface.
- low — Blank or unvalidated `MigratedFrom` in the aggregate: the public path rejects any non-null value, and only the migration service supplies it.
- low — `ExpectedLifecycleRevision`/`ExpectedCapabilityVersion` declared `int?` although required: omission yields an explicit rejection, and the change would break the public contract.
- low — Magic-string eligibility statuses and rejection reasons: no divergence today, and enums add public surface (chunk (a)).
- low — Projection-only message IDs on `TenantProviderEntryState`: no named harm (chunk (a)).
- low — Re-enabling a disabled tenant entry restores its earlier acceptance: acceptance is bound to an unchanged terms version, and a newer version still requires acceptance.
- low — `SameSnapshot` byte comparison is fragile: the coordinator enforces exact snapshots (chunk (a)).
- low — No upper bounds on retention, regions, justification, or history growth: adding guards, not met in normal use (chunk (a)).
- low — `ProviderCatalogEntryView` lost structural equality: no consumer that relies on view equality was shown.
- low — Divergent tenant `MigratedFrom` never converges: migration-only, with deterministic provenance per legacy stream.
- low — `int.MaxValue` tenant or lifecycle revision overflow: implausible (FE3/FE4).
- low — `ProviderCatalogTestData.StateWith` may diverge from emitted events for imported creates: a test helper, with no false pass shown.
- low — `ToUpperInvariant` folds non-ASCII look-alikes (`ı`, `ſ`) into valid codes: the stored value is still a valid ISO code, so the harm is negligible.

### Review Findings — group A third pass (2026-09-25)

Code review 2026-09-25, group A of 3: domain aggregates (`src/Hexalith.Agents/{ProviderCatalog,TenantProviderEnablement}`), `src/Hexalith.Agents.Contracts/**`, and `test/Hexalith.Agents{,.Contracts}.Tests`, diff `1d69f3f..d42e9b4`. Groups B (server/EventStore/client) and C (UI) remain to be reviewed. All nine patches were applied and verified: a Release-equivalent build with `UseHexalithProjectReferences=true` had zero warnings; domain, contracts, server, and UI suites passed (898/689/762/1134); mutations removing the migration and UI lifecycle revisions, the tenant aggregate-id scope check, and the duplicate-create terms check each failed a new test. Items already adjudicated in the chunk (a) and chunk 1 re-review lists were re-checked, not re-litigated.

- [x] [Review][Patch] Restrict pricing currencies to ISO 4217 tender currencies [src/Hexalith.Agents.Contracts/ProviderCatalog/Iso4217CurrencyCodes.cs:6] — Decision 2026-09-25: remove the precious metals (`XAU`, `XAG`, `XPD`, `XPT`), bond-market units (`XBA`–`XBD`), `XDR`/`XSU`/`XUA`, and fund codes (`BOV`, `CHE`, `CHW`, `CLF`, `COU`, `MXV`, `USN`, `UYI`, `UYW`), for the same reason `XXX`/`XTS` were removed. Update the class summary, flip the `IsValid("xau")` assertion to a rejection theory, and add `XAU` to the migration non-currency rows.
- [x] [Review][Patch] Test that a duplicate create with different terms or provenance is rejected, not `AlreadyApplied` [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:138]
- [x] [Review][Patch] Test the two `UnknownEvidence` eligibility branches: same version with different fields, and current version below accepted [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEligibility.cs:42]
- [x] [Review][Patch] Test the tenant aggregate's `ValidScope` guard (reserved `system` tenant, `AggregateId != TenantId`) for both commands [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementAggregate.cs:137]
- [x] [Review][Patch] Assert `ExpectedLifecycleRevision` on the UI and migration enable/disable call sites [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:869]
- [x] [Review][Patch] Assert the `effect` payload for update, enable, and disable, not only create [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:258]
- [x] [Review][Patch] Test tampered `FieldDiff`, null `FieldDiff`, wrong `RoleBasis`, and `DeclaredAt != EffectiveAt` in `HasRecordedTightening` [src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderDataHandlingPolicy.cs:172]
- [x] [Review][Patch] Make the adjacent-step pin test discriminate: give v3 a valid declaration from v1 (the accepted version) and assert grace is still withheld [test/Hexalith.Agents.Tests/DataHandlingGraceDeadlineTests.cs:81]
- [x] [Review][Patch] Test a realistic superseded decision (v2 accepted, later v1 decision rejects `StaleRevision`) instead of only the version-0 case [test/Hexalith.Agents.Tests/TenantProviderEnablementAggregateTests.cs:125]

**Rejected (group A third pass):**

- false — `DecideProviderDataHandling` stores unvalidated or version-0 `ConfirmedTerms`: already adjudicated; the server validates and the coordinator enforces the exact platform snapshot.
- false — Tenant `CurrentTerms` not checked against the platform: `EventStoreProviderCatalogOperations.cs:291` replaces them with the authoritative entry terms after a freshness check.
- false — Caller-controlled or backdated `EffectiveAt`/`DecidedAt`, `AddDays` overflow: server-stamped on the public path; the raw-gateway residual is already deferred.
- false — Exact retry returns `StaleRevision` rather than `AlreadyApplied`: EventStore message-ID idempotency (already adjudicated).
- rejected by decision 2026-09-24 — Tenant views show `TighteningDeclaration.ActorUserId`.
- false — Platform operator has two authority keys: both `actor:agentsProviderAdmin` and `actor:platformOperator` are trusted, server-populated from the same `IsPlatformOperator` decision (`ProviderCatalogAdministrationOrchestrator.cs:31-33,103,174`); no divergence shown.
- false — `Evaluate` assumes sorted history; migration imports only current terms; `EntryKey` format change; view aliases mutable history: all already adjudicated.
- false — `LastEnablementMessageId`/`LastDecisionMessageId` never written: `TenantProviderEnablementProjectionHandler.cs:110,117` sets them and `TenantProviderCatalogViewFactory.cs:120` maps them.
- false — Disable fails on malformed `CurrentTerms`: the server nulls `CurrentTerms` on disable (`EventStoreProviderCatalogOperations.cs:255`).
- false — `IsPlatformEntry` true on blank IDs: already adjudicated.
- rejected by decision 2026-09-24 — Zero unit prices are accepted at write and existing zero-priced entries become unselectable.
- low — `Expected*` revisions declared nullable; divergent tenant `MigratedFrom`; blank `MigratedFrom`; phantom disabled tenant entry; `int.MaxValue` revisions; stringly typed statuses: already adjudicated as low.
- low — `Applied()` accepts rejection payloads or throws on empty input untested: every caller passes success events.
- low — Previously accepted withdrawn currency codes (e.g. `HRK`) now fail: a legacy entry with one surfaces as a visible migration rejection; no such data was shown.
- low — Enable/disable of an entry already in the requested state at the current revision rejects instead of `AlreadyApplied`: pre-existing; a current revision means the operator saw the current state, and exact retries dedupe by message ID.
- low — No test replays `TenantProviderGovernanceRejected` or a decision for an unknown entry; the `_and_replays` test folds incrementally: no named regression.
- low — Disable/re-enable keeps earlier acceptance: already adjudicated.
- already deferred — Explicit pricing-version rule on update is untested (chunk (a), `../../../deferred-work.md`).

### Review Findings — group 1 fourth pass (2026-09-25)

Code review 2026-09-25, group 1 of 3: domain aggregates (`src/Hexalith.Agents`), `src/Hexalith.Agents.Contracts`, and `test/Hexalith.Agents{,.Contracts}.Tests`, diff `1d69f3f..1333b34`. Layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor (none failed).

- [x] [Review][Patch] Remove the accounting unit `XAD` (Arab Accounting Dinar) from the tender currency set and add an `XAD` row to `Non_currency_iso_codes_cannot_price_a_selectable_entry` [src/Hexalith.Agents.Contracts/ProviderCatalog/Iso4217CurrencyCodes.cs:18] — missed by the 2026-09-25 tender-only decision; an XAD-priced entry passes `HasValidPricing` today.
- [x] [Review][Patch] Test a platform disable (`Enabled: false`, `CurrentTerms: null`, correct revision) through `TenantProviderEnablementAggregate.Handle`, asserting the event, `Revision == prior + 1`, and `MissingEnablementOrTerms` eligibility after `Apply` [src/Hexalith.Agents/TenantProviderEnablement/TenantProviderEnablementAggregate.cs:43] — every aggregate-level platform command in the tests enables; a regression in the `command.Enabled &&` guard or the no-op check would silently block revocation.
- [x] [Review][Patch] Test that a metadata-only update after a declared tightening keeps history `[1,2]` and `Grace` eligibility [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogState.cs:90] — no fold test runs an unchanged-terms update after a terms change; weakening the version guard would duplicate history and strip grace unnoticed.
- [x] [Review][Patch] Test the platform stream-address guard on Update, Enable, and Disable, not only Create [src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs:176] — the coordination policy returns early for `provider-catalog`, so the aggregate check is the only guard and three of four handlers are unpinned.
- [x] [Review][Patch] Correct the `ProviderModelEntryCreated` summary: it now carries governed terms with trusted `EffectiveAt`/`DeclaredAt` times and `MigratedFrom` provenance [src/Hexalith.Agents.Contracts/ProviderCatalog/Events/ProviderModelEntryCreated.cs:6]

**Rejected (group 1 fourth pass):**

- false — `ConfirmedTerms` unvalidated or version-0 in `DecideProviderDataHandling`: already adjudicated; the server validates and the coordinator enforces the exact platform snapshot.
- false — Decision replay for a missing entry skips `Revision`: the handler rejects `EntryNotEnabled` before any decision event exists, so no producer reaches that branch.
- false — Future-dated, backdated, or overflow-near-`MaxValue` `EffectiveAt`: server-stamped by `EventStoreProviderCatalogOperations.cs:577,582`; raw-gateway residual already deferred.
- false — Changed terms without `EffectiveAt` or declaration never earn grace: undeclared changes are specified to block (`TermsChanged`).
- false — Disable blocked by stale `CurrentTerms`: the server nulls `CurrentTerms` on disable (already adjudicated).
- false — View aliases the mutable `DataHandlingHistory`: already adjudicated; views come from freshly replayed state and the projection fold copies.
- false — `IsPlatformEntry` true on blank IDs; `EntryKey` format change breaks snapshots; state dictionary can hold foreign entries: already adjudicated.
- false — `ProviderCatalogTestData.CreatedEvent` drops `InitialCapabilityVersion`/`MigratedFrom`: no test passes a migration create through it.
- rejected by decision 2026-09-24 — Zero unit prices are accepted at write but never selectable.
- low — `Expected*` revisions declared `int?`: already adjudicated; omission yields an explicit rejection and the change breaks the public contract.
- low — `IsValid` uses `ToUpperInvariant` rather than ASCII-only folding: the stored code is normalized to a valid ISO code, so no bad value persists.
- low — `CurrentTerms` not recorded on `TenantProviderModelEnablementSet`: already adjudicated.
- low — Disable/re-enable keeps earlier acceptance: already adjudicated.
- low — Projection message IDs on aggregate entry state: already adjudicated.
- low — Views with `IReadOnlyList` members compare by reference; no-op check relies on `Assign` returning the same instance: no consumer depends on view value equality, and the no-op path is correct as written.
- low — Stringly typed statuses, role bases, and the 30-day constant: already adjudicated.
- low — Migration-only `MigratedFrom`/`InitialCapabilityVersion` unchecked in the aggregate: trusted Platform Operator path; bounds already adjudicated.
- low — Divergent same-state `MigratedFrom` retry bumps revision: already adjudicated.
- low — `LifecycleRevision` overflow at `int.MaxValue`: not reachable in normal use.
- low — Unknown-currency test uses `0m` prices: currency is rejected before price checks, so the test still isolates currency.

### Review Findings — group 3 first pass (2026-09-25)

Code review 2026-09-25, group 3 of 3: client (`src/Hexalith.Agents.Client`), UI (`src/Hexalith.Agents.UI`), `test/Hexalith.Agents.UI.Tests`, and `eng/verify-story-5.3.ps1`, diff `1d69f3f..54a5ad5` (submodule pointers and `_bmad-output` artifacts excluded). Layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor (none failed). Group 2 (server/EventStore/projections) remains to be reviewed. Items already adjudicated in earlier passes were re-checked, not re-litigated.

- [x] [Review][Patch] Map `PublishFailed` to `AwaitingProjection` so a stored-but-unpublished command keeps its pending lock until the exact message projects [src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs:124] — Decision 2026-09-25 (option a): `PublishFailed` means events were stored and EventStore drain recovery republishes them; today it maps to `Unavailable`, which every UI outcome loop treats as terminal, releasing the lock and showing a failure for a persisted governance change. `TimedOut` stays `Unavailable`. Add a server outcome test.
- [x] [Review][Patch] Show training use to tenants as allowed/not allowed, not "Selectable"/"Not selectable" [src/Hexalith.Agents.UI/Components/Pages/TenantProviderCatalog.razor:88] — both the terms line and the tightening-diff line reuse `Agents.ProviderCatalog.Selectable.*`, so the tenant confirms "Training use: Selectable". Add English/French allowed/not-allowed keys, use them on both lines, and assert the tenant training line in both cultures.
- [x] [Review][Patch] Surface every restored pending tenant enablement, independent of list-load timing [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:459] — first-render restore resolves `_enablementEntry` from `_result`, which is usually still null with an async gateway, and restores only the first pending enablement; the lock holds but its check-pending action is unreachable unless the operator knows and retypes the tenant. Render a check-pending action per pending enablement (as for catalog commands) or resolve after the list loads.
- [x] [Review][Patch] Give feedback when enabling a tenant for an entry without terms [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:510] — `SubmitEnablementAsync` returns silently and Save is not disabled for this case; set `ValidationFailed` before returning.
- [x] [Review][Patch] Disable the enablement tenant, revision, and enabled inputs while a write is in flight [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:188] — editing the tenant during polling resets the editor, then the loop writes the old tenant's truth or failure under the newly typed tenant.
- [x] [Review][Patch] Map a failed command-outcome read to `UnableToVerify` (keep `NotAuthorized`) instead of `Unavailable` [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientProviderCatalogGateway.cs:29] — the UI treats `Unavailable` as terminal and drops the lock, so an unverifiable read (e.g. the unavailable client) releases a command whose fate is unknown.
- [x] [Review][Patch] Localize the tightening declaration role basis [src/Hexalith.Agents.UI/Components/Pages/TenantProviderCatalog.razor:97] — the raw `Agents.PlatformOperator` identifier is interpolated into the English and French declaration text.
- [x] [Review][Patch] Assert the page `[Authorize]` policies: `ProviderCatalog` = `Agents.PlatformOperator`, `TenantProviderCatalog` = `Agents.Administrator` [test/Hexalith.Agents.UI.Tests/AgentsNavigationTests.cs:122] — render tests bypass page authorization, so reverting the operator page to the administrator policy passes every test.
- [x] [Review][Patch] Test the live gateway's new members: `GetCommandOutcomeAsync` success pass-through and failure mapping, the `Rejected` write mapping, and tenant read failure mapping [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientProviderCatalogGateway.cs:22]
- [x] [Review][Patch] Assert `IPendingProviderCommandStore` is registered Scoped as `BrowserSessionPendingProviderCommandStore` in the UI composition test [src/Hexalith.Agents.UI/Services/Gateways/AgentsUiServiceCollectionExtensions.cs:32]
- [x] [Review][Patch] Extend the deferred-gateway and unavailable-client fail-closed tests to the new enablement/decision writes, tenant reads, and outcome read [src/Hexalith.Agents.UI/Services/Gateways/DeferredProviderCatalogGateway.cs:37]
- [x] [Review][Patch] Test that an enabled Decline submits `Accepted == false` with the exact version, revision, and justification [src/Hexalith.Agents.UI/Components/Pages/TenantProviderCatalog.razor:118]
- [x] [Review][Patch] Test an edit that changes terms and sets the tightening switch, asserting `DataHandling` values and `DeclareDataHandlingTightening == true` [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:840]
- [x] [Review][Patch] Test that Rejected and Unavailable outcomes empty the pending store and re-enable the entry for catalog, enablement, and decision families [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:961]
- [x] [Review][Patch] Test that "Load tenant state" fills the revision and enabled controls without manual edits [src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor:686]
- [x] [Review][Patch] Correct the stale "nine ordered entries … Order 8" comment in the ten-entry navigation test [test/Hexalith.Agents.UI.Tests/AgentsNavigationTests.cs:29]

**Rejected (group 3 first pass):**

- low — `_storeUnavailable` latches on any post-submission or check-pending exception, with no explanatory message: already adjudicated (FB8); the page stays fail-closed and session locks recover on reload.
- low — Pre-submission gateway exception shows `AuthoritativePending`: same FB8 fail-closed path; the server write operations return typed failures rather than throwing.
- low — Grace refresh does not retry after a read failure: already adjudicated (LD9, FB10, R25B6).
- false — Grace refresh stops while a lagging projection or skewed clock still reports `Grace`: the UI gateway calls the in-process client with the same host `TimeProvider`, and eligibility is evaluated at read time, so a read at the exclusive deadline returns expired.
- false — Tenant page requests platform-disabled entries (`includeDisabled: true`): `TenantProviderCatalogViewFactory` always requires tenant enablement; platform-disabled rows show the required `PlatformNotReady` blocker (BH2 adjudication).
- false — `LoadEnablementRevisionAsync` exception crashes the circuit: the server read catches store failures and returns `Unavailable`; the gateway does not throw.
- low — Load gives no feedback for `NotAuthorized`/`Unavailable`: uncommon; a stale revision is rejected as `Conflict` on submit.
- low — Expected revision is a free-text field defaulting to `0`: by design with the Load action; the server rejects stale revisions.
- low — Pending decisions are visible only after selecting the row, and an entry whose terms became null cannot be reviewed: the lock holds; enabled entries always carry terms.
- low — Hard-coded `system`, `current`, role, and `Grace` literals: values match `ProviderCatalogIdentity` and `HttpAgentAdministrationContextProvider`; no divergence shown.
- low — The store repeats the server's tenant-claim order: identical list today; the key only scopes session storage, so drift cannot disclose data.
- low — Corrupt or old-schema session JSON throws on load: requires tampering; the key is versioned (`.v1.`).
- false — The lock is per tab, not per user: the spec scopes advisory locks to the browser session; server revision checks protect cross-tab writes.
- low — Leftover `expectedStatus`/`ExpectedStatus`/`ExpectedCapabilityVersion` values: no behavior depends on them.
- low — Truth stages held as strings and unknown `DataHandlingStatus` keys: values are fixed server-side; no typo shown.
- false — The UI focused filter omits `PendingProviderCommandStoreTests` and `AgentsNavigationTests`: the full UI project also runs (`eng/verify-story-5.3.ps1:175`).
- low — Verifier hard-codes `bin/Debug/net10.0`, relies on the xunit v3 runner, `-SkipBuild` may use stale builds, and gate labels are dated: all work as written today.
- low — A focused filter matching zero tests passes vacuously: every current filter matches existing tests (verified); a count guard adds tooling complexity.
- low — `TryBuildDataHandling` has a redundant whitespace check and no region dedupe: cosmetic; duplicates are rare operator input.
- low — One shared catalog truth line for several pending commands, and Create/Edit hides a restored truth line: each pending entry keeps its own labelled check-pending action and lock.
- false — The Fluent switch role test is a tautology: it asserts the role on the rendered element that assistive technology reads, and the change payload is asserted too.
- false — `Submitted` with null acceptance leaves an unlocked pending state: the gateway returns `Submitted` only with a non-null acceptance.
- false — Catalog lock removal recomputes the key from echoed IDs: the server echoes the submitted provider/model IDs.
- low — `System` in another case bypasses the client-side reserved-tenant guard: the server is the authority for tenant scope.
- low — Nonterminal outcomes keep a lock for the session with no abandon action: required by spec until exact terminal truth; an abandon action adds public UI.
- low — Check-pending calls use only the lifetime token: the in-process reads are bounded; no hang shown.
- low — `ConfigureAwait(false)` in component code may race rendering: established repository pattern (13 uses in this page before the story); no observed failure.

### Review Findings — group 2 slice 1 first pass (2026-09-26)

Code review 2026-09-26, group 2 slice 1 of 2 (commands and coordination): `src/Hexalith.Agents.EventStore`, `src/Hexalith.Agents.Server/Api`, `EventStoreProviderCatalogOperations`, `ProviderCatalogAdministration*`, the administration context provider, their server tests, and Hexalith.EventStore commits `ce04c33b` and `4defce8a`; Agents diff `1d69f3f..17116cd`. Layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor (none failed). Slice 2 (migration service, projections, freshness, query handlers, projected reader, selection verdict, and their tests) remains to be reviewed. Items already adjudicated in earlier passes were re-checked, not re-litigated.

- [x] [Review][Patch] Skip persisted `ProviderModelLifecycleRevisionRejected` events in coordinator source validation, and test a source stream containing it [src/Hexalith.Agents.EventStore/AgentsProviderCatalogCoordinationPolicy.cs:157] — high: the skip matches only names ending in `Rejection`; EventStore persists domain rejections as normal stream events, so one stale operator enable/disable makes `Validate` throw "unknown event" for every later tenant enablement and terms decision on that model, permanently.
- [x] [Review][Patch] Detect an already-committed non-fenced retry by event `CausationId`, not event `MessageId`, and test both the committed-retry and `command_identity_conflict` branches [references/Hexalith.EventStore/src/Hexalith.EventStore.Server/Actors/CoordinatedCommandActor.cs:115] — medium: `EventPersister` gives every event a fresh `MessageId` (causation carries the command message ID), so the guard never matches; a committed decision retried after a platform update stores a durable conflict and `SubmitCommandHandler` overwrites its status with `Rejected`. No test reaches either branch.
- [x] [Review][Patch] Compare the tenant-enablement absent-entry probe with the projected platform stream sequence instead of `0` [src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs:273] — medium: same defect as FE1 on the enablement path; after a rejected create the stream head is above zero with no row, so enablement reports `Unavailable` forever instead of `NotFound`.
- [x] [Review][Patch] Confirm an empty tenant catalog when the tenant enablement stream does not exist [src/Hexalith.Agents.Server/Projections/ProviderCatalogReadFreshness.cs:61] — medium: `IsTenantCurrentAsync` and `TenantProviderCatalogViewFactory.CreateList` treat a null tenant read model as pending, so a tenant never enabled for any model sees `Stale`/`AuthoritativePending` permanently; probe the tenant stream head at 0 (missing stream) and return a confirmed empty result.
- [x] [Review][Patch] Test coordinator source validation for `SetTenantProviderModelEnablement(Enabled: true)` with stale and matching `CurrentTerms`, and a decision whose source ends in `ProviderModelEntryDisabled` [test/Hexalith.Agents.Server.Tests/ProviderCatalogCoordinationIntegrationTests.cs:1] — dropping `|| enablementEnabled` from `GetScope` or `!enabled` from `Validate` passes every test.
- [x] [Review][Patch] Test role separation: a tenant-administrator-only context gets `NotAuthorized` without dispatch or store read for platform list/get/create/update/enable/disable, tenant enablement, and platform or other-tenant command outcomes; an operator-only context is refused a tenant decision [test/Hexalith.Agents.Server.Tests/EventStoreProviderCatalogOperationsTests.cs:46] — every denial test uses `Anonymous`, so swapping `IsPlatformOperator`/`IsAuthorized` gates stays green.
- [x] [Review][Patch] Test that dispatched create and update payloads carry `EffectiveAt` from the injected `TimeProvider`, overwriting a client value [src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs:575] — passing `command` instead of `Stamp(command)` passes every test.
- [x] [Review][Patch] Test that the platform create/update/enable/disable and tenant-enablement routes forward `X-Correlation-ID` and `Idempotency-Key` [test/Hexalith.Agents.Server.Tests/AgentsOperationEndpointsTests.cs:475] — only the data-handling route is covered.
- [x] [Review][Patch] Assert `CoordinatedCommandActor` is registered under `ActorTypeName` and that a DI-resolved `ICommandRouter` sends a claimed command to the coordinator [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:81] — deleting the `RegisterActor` line or the policy injection passes every test.
- [x] [Review][Patch] Add `(Completed, 1) → AwaitingProjection` and `(Completed, null) → UnableToVerify` to the command-outcome mapping tests [src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs:116]
- [x] [Review][Patch] Exclude server-derived `CurrentTerms` from the `SetTenantProviderModelEnablement` retry intent [src/Hexalith.Agents.EventStore/ProviderGovernanceCommandIntent.cs:21] — low: the server re-reads platform terms on each attempt, so a same-key retry after a terms update gets an idempotency conflict instead of replaying its prior outcome; the decision path already handles this (B9).
- [x] [Review][Patch] Return `Blocked` when enabling a tenant for a platform-disabled entry [src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs:286] — low: the server dispatches it and the coordinator stores a durable `ConcurrencyConflict`, surfacing `Conflict`/`Unavailable` instead of the server's own `Blocked` result.
- [x] [Review][Patch] Document `IsPlatformOperator` on `AgentAdministrationContext` [src/Hexalith.Agents.Server/Ports/IAgentAdministrationContextProvider.cs:13]
- [x] [Review][Defer] Coordinator scope reads `ProviderId`/`ModelId` from raw JSON properties while `Validate` and the aggregate deserialize case-insensitively [src/Hexalith.Agents.EventStore/AgentsProviderCatalogCoordinationPolicy.cs:195] — deferred: maybe-false, medium if true; a payload repeating an identity under two casings could validate entry A and record entry B. The server builds typed payloads, so this needs a raw EventStore submission; settle with the existing raw-gateway residual (DW-21) by confirming whether trusted-extension commands can reach EventStore other than through `EventStoreProviderCatalogOperations`.

**Rejected (group 2 slice 1 first pass):**

- low — Any `Idempotency-Key` skips the decision pre-checks: deliberate B9 retained-key path; the coordinator still enforces the exact current platform snapshot and the tenant aggregate enforces enablement, so only the error classification differs, and the UI sends no keys.
- false — `DeclaredAt`/declarer not server-stamped: the aggregate rejects client-supplied tightening declarations and builds its own from trusted `EffectiveAt`.
- false — Metadata-only updates re-stamp `EffectiveAt` and break pending decisions: `ProviderDataHandlingPolicy.Assign` returns the current record when governed fields are unchanged.
- false — Coordinated conflict reported as `Unavailable`: already adjudicated (EH6).
- false — `command_identity_conflict` is unhandled: `SubmitCommandHandler` completes admission and throws the deterministic failure for it; the missing test is covered by the coordinator patch above.
- false — A valid receipt fails when status `TenantId` is null: `4defce8a` populates the owning tenant in this change and the gateway test pins it.
- low — Policy `GetScope` exceptions escape the router try and mark admission unknown: only a malformed raw submission reaches it; typed server payloads always carry valid identity.
- low — Blank or whitespace provider/model/tenant IDs throw or misreport on tenant reads, decisions, and platform writes: API misuse only; FE2 covered the reachable enablement path.
- low — Rejection receipts are never cleaned up and source streams are reread in full: rejection keys already adjudicated (LC10); per-model platform streams hold few events.
- low — Duplicated extension-key and domain literals: `Hexalith.Agents.EventStore` references only Contracts, where these keys are not defined; moving them adds public surface without a shown divergence.
- false — `IsProviderAdmin`/hard-coded `IsPlatformOperator: true` lets the wrong authority through: `WriteAsync` and `WriteTenantAsync` gate on the caller context before building the request.
- low — Agents adapter depends on EventStore server policy types and registration is not startup-validated: host composition is tracked under DW-21.
- false — 92 has no authorization: `ProviderCatalogMigrationService.MigrateAsync` requires a Platform Operator before any read.
- low — A non-string receipt `effect` loses the message identity: EventStore never emits one; the behavior is deliberately pinned by test.
- low — The coordinated-conflict status write skips execution-fence validation: the coordinator returns the same durable result for every replica, so no divergent overwrite was shown; adding the guard is extra complexity.
- low — The command digest is computed before a rejection is needed: only a malformed raw payload that passes identity parsing is affected.

### Review Findings — group 2 slice 2 first pass (2026-09-26)

Code review 2026-09-26, group 2 slice 2 of 2 (migration, projections, freshness, query handlers, projected reader, selection verdict): `ProviderCatalogMigrationService`/`Result`, `ProviderSelectionVerdict`, `Application/Queries/*`, `Ports/ProjectedProviderCatalogReader`, `Projections/*`, `AgentSetupServiceCollectionExtensions`, and their server tests; Agents diff `1d69f3f..315ed46`. Layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor (none failed). Items already adjudicated in earlier passes were re-checked, not re-litigated.

- [x] [Review][Decision] Migration rerun semantics when the platform entry status diverges from this run's legacy inventory — resolved 2026-09-27: option 1, accept an Enabled platform target when this run expects Disabled, and upgrade Disabled→Enabled only while the entry is still at its migration-created lifecycle revision. Converted to the patch below.
- [x] [Review][Patch] Accept an Enabled platform target when this run expects Disabled, and refuse the Disabled→Enabled upgrade once the entry has left its migration-created lifecycle revision (report `TargetConflict`) [src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs:146] — medium: (a) a later run naming only a late-discovered disabled tenant hits `TargetConflict` after an earlier run enabled the platform entry; (b) rerunning the full inventory after a Platform Operator disabled a migrated entry re-enables it. Apply the same rule in the final check (line 304) and test both cases.
- [x] [Review][Patch] Make the selection reader treat a missing tenant enablement stream and a missing platform stream as absent, not `Unavailable`, by routing its head checks through `ProviderCatalogReadFreshness.HasHeadAsync`; make the `enabled-absent` test row throw the real 404 `missing-stream` [src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs:86] — medium: a tenant never enabled for any model gets `Unavailable` from selection while the query path (slice-1 patch) returns confirmed `EntryNotFound`; `IsPlatformStreamCommittedAsync` catches the gateway's 404 as `null` → `Unavailable`, so its `EntryNotFound` branch is unreachable in production and the test fixture returns a sequence-0 page EventStore never produces.
- [x] [Review][Patch] Compare the final tenant checkpoint with `(finalTenants[tenantId]?.LastSequenceNumber ?? 0)` [src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs:282] — medium: an inventoried tenant whose legacy catalog has no entries (for example only rejection events) never gets a tenant target, so lifted `null != 0` is true and every run returns `AuthoritativePending`, blocking the whole migration. Add a test with an empty legacy catalog.
- [x] [Review][Patch] Reject legacy entries with undefined `SafeCapabilityFlags` bits in migration preflight [src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogMigrationService.cs:81] — medium: the baseline legacy aggregate accepted undefined bits (LD10) while the platform create now rejects them, so such a row passes preflight and is rejected after earlier groups committed, leaving a partial migration that every rerun repeats (same principle as R25E1). Test it.
- [x] [Review][Patch] Stop declaring a canonical writer on the now-`Shared` platform catalog slot [src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionHandler.cs:36] — medium: EventStore's `ProjectionSlotRegistry.RegisterCanonicalWriter` throws for any slot that is not aggregate-owned, and `UseEventStoreDomainService` registers this declaration as a DI singleton; any host building the slot registry from it fails at resolution. The baseline declared `AggregateOwned`; this change flipped the kind but kept `declaresCanonicalWriter: true`.
- [x] [Review][Patch] Test platform-query authorization binding: `isGlobalAdmin: false` with an operator context, and a context `ActorUserId` different from `query.UserId`, each `NotAuthorized` without `cfg-*` in the payload [test/Hexalith.Agents.Server.Tests/ProviderCatalogQueryTests.cs:444] — deleting either term in `IsProviderAdminAsync` passes every test.
- [x] [Review][Patch] Test that persisted rejection events never enter the projected command-ID windows (platform fold and tenant handler) [test/Hexalith.Agents.Server.Tests/ProviderCatalogEventStoreIntegrationTests.cs:66] — dropping the payload filter or adding `TenantProviderGovernanceRejected` IDs would let a rejected write read as `ProjectionConfirmed` in the UI.
- [x] [Review][Patch] Test that the platform detail result carries `ProjectedCommandMessageIds` from `StreamCommandMessageIds[entryId]` [src/Hexalith.Agents.Server/Projections/ProviderCatalogViewFactory.cs:116] — server tests only assert null and UI tests stub the field; removing the initializer leaves operator writes stuck pending.
- [x] [Review][Patch] Test the tenant projection over `[enablement, TenantProviderGovernanceRejected, enablement]` reaching `Completed` at sequence 3 [test/Hexalith.Agents.Server.Tests/TenantProviderCatalogIntegrationTests.cs:97] — removing the rejection case would stall a tenant's projection forever after one stale-revision rejection.
- [x] [Review][Patch] Test a never-enabled tenant (no read model, gateway 404 `missing-stream`) through the list and get query handlers returning confirmed empty/`EntryNotFound` [test/Hexalith.Agents.Server.Tests/ProviderCatalogQueryTests.cs:56] — removing `tenant ??= new()` in the handler base passes every test.
- [x] [Review][Patch] Test the shared-slot rebuild ETag guard: prepare a platform-entry rebuild, project a different entry into the key, then apply and assert the batch fails and the other entry survives [test/Hexalith.Agents.Server.Tests/ProviderCatalogEventStoreIntegrationTests.cs:168] — reverting to `LastWrite` passes both rebuild tests.
- [x] [Review][Patch] Resolve `IAgentAdministrationContextProvider`, the provider-catalog `IDomainQueryHandler`s, and `ProviderCatalogMigrationService` from the composed service collection with and without a gateway, and assert the gateway-configured reader/migration reach the stub gateway [test/Hexalith.Agents.Server.Tests/AgentSetupCompositionTests.cs:35] — moving the context-provider registration back into the gateway branch or dropping the gateway from a factory passes every test.
- [x] [Review][Patch] Test final revalidation after a tenant enablement disable/re-enable with unchanged final state [test/Hexalith.Agents.Server.Tests/ProviderCatalogMigrationTests.cs:263] — only the platform-target toggle is pinned; the tenant checkpoint comparison is untested.
- [x] [Review][Patch] Return a confirmed empty tenant catalog when freshness is current but no platform read model exists yet [src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs:109] — low: `TenantProviderCatalogViewFactory.CreateList` returns pending for a null platform, so on a fresh deployment a never-enabled tenant sees pending until the first platform entry projects; substitute an empty platform read model once `current` is true.
- [x] [Review][Patch] Add the tenant-terms eligibility step (`IsSelectableForNewActiveUse` → `Unavailable`) to the verdict precedence remarks [src/Hexalith.Agents.Server/Application/Agents/ProviderSelectionVerdict.cs:13]
- [x] [Review][Patch] Delete the unreachable `platformEntry is null ? NotFound()` branch after the early return [src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs:122]
- [x] [Review][Patch] Correct the `LastSequenceNumber` XML doc: it is now the sum of per-entry stream sequences, not the highest aggregate sequence [src/Hexalith.Agents.Server/Projections/ProviderCatalogReadModel.cs:36]
- [x] [Review][Defer] Platform-scope catalog queries arriving through EventStore `/query` now require `HttpAgentAdministrationContextProvider` to prove `Agents.PlatformOperator` from the ambient `HttpContext` [src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs:193] — deferred: maybe-false, high if true. No `AddAuthentication`/JWT setup exists in `src/`, so the context is `Anonymous` in this repository's host; settle under DW-21 by confirming the deployed domain-service host authenticates the bearer token EventStore forwards on the Dapr-invoked `/query` call.
- [x] [Review][Defer] `ProviderSelectionVerdict.HasValidPricing` now uses the ISO 4217 list, but no selection-orchestrator test covers a non-ISO currency (`ZZZ`, `XTS`) mapping to `Unpriced` [test/Hexalith.Agents.Server.Tests/AgentProviderSelectionOrchestratorTests.cs:105] — deferred: aggregate and migration validate currency at write time, so only pre-validation data is exposed.

**Rejected (group 2 slice 2 first pass):**

- false — Migration accepts zero prices that selection rejects: the spec requires explicit nonnegative catalog prices and blocks zero prices at selection; legacy pricing versions were already assigned ≥1 by the legacy aggregate, and version 0 is normalized to 1.
- false — Operator list queries never confirm: deliberate "honest pending completeness truth" retained in review loop 5 KEEP.
- false — Summed `ProjectionVersion` collides or regresses: per-entry stream sequences only grow and an entry rebuild replays its full stream, so the sum is monotonic for the only consumer (`>=` comparison); the stale doc is patched separately.
- low — Tenants lose access between deploy and migration: inherent to the explicit, operator-run migration with legacy writes frozen.
- false — Corrupt or unknown events block projection forever: fail-closed retry instead of acknowledging is the intended behavior (loop adjudication; Acceptance Auditor confirmed).
- false — Tenant `TryFold` mutates state, can throw `KeyNotFoundException`, and skips tenant checks: state is a fresh deserialized copy, `Apply(TenantProviderModelEnablementSet)` always creates the entry, and aggregate handlers guard the stream address.
- false — Tenant rebuild uses `LastWrite`: the tenant slot is aggregate-owned (one stream per document), the same pattern as `AgentSetupProjectionHandler`.
- low — Shared platform document contention and linear freshness reads: the platform catalog holds few models; batching adds complexity with no shown bottleneck.
- false — Migration fingerprint rejects identical metadata (EffectiveAt, decimal scale, casing, regions): baseline legacy views have no `DataHandling`, the orchestrator path stamps no `EffectiveAt`, legacy pricing was already uppercased and versioned, and decimals round-trip with their scale.
- low — Migration statuses lack context, no logging, and store or dispatcher exceptions surface as 500: a rerun resumes from committed targets; adding wrappers is extra surface.
- low — Migration runs inline with 8 s waits: reruns resume, and inventories are small.
- low — Migration route returns 200 `NotAuthorized`: outside this slice; structured-result pattern shared by all operation routes.
- low — Generic test gaps (multi-entry revision, `EventCount 0`, retryable reject, cancellation, null gateway) and tenant list/detail visibility difference: the specific verified gaps are patched above; the rest show no reachable defect.
- false — Whitespace legacy provider/model IDs throw: the baseline legacy aggregate already rejected blank identifiers.
- false — An empty legacy catalog without a stream blocks on 404: a legacy read model exists only after its stream was projected.
- low — A concurrent duplicate migration reports `TargetConflict` for `EventCount 0`: requires simultaneous operator runs; a rerun returns `NoOp`.
- false — One legacy catalog holding the same provider/model twice: legacy entries are materialized from a dictionary keyed by `EntryKey`.
- low — Blank provider/model in a platform detail query throws from `EntryId`: platform-operator raw query only; the fix is an added guard.
- false — The tenant handler persists an empty model at sequence 0: a sequence-0 model and an absent one produce identical reader and query outcomes.
- low — Duplicate same-sequence events in one delivery retry forever: no such delivery shown, and the platform fold behaves identically.

## Implementation Notes

The staged implementation adds the reserved `system` catalog, tenant enablement and terms decisions, a Platform Operator migration endpoint, safe tenant joins, recorded tightening declarations, and command-message-specific UI confirmation. Migration reads the operator-supplied legacy tenant inventory from persisted projections and rejects divergent or mismatched records before dispatch. The supplied inventory cannot itself prove that every legacy tenant was named.

`TMPDIR=/home/administrator/tmp-story-5-3 pwsh ./eng/verify-story-5.3.ps1` passed after review fixes. Both builds had zero warnings. Focused EventStore/domain/server/UI suites passed (5/68/60/16 tests), as did all five full owning test projects (689/6/828/688/1104 tests). The review findings were triaged below and every accepted patch was verified. Both repositories passed `git diff --check`. The broader EventStore Server.Tests run had three failures in unchanged security/query paths; a clean baseline was not run, so their provenance is unconfirmed.

On 2026-09-24 the user chose to extend Hexalith.EventStore for the Terms matrix row. A provider/model keyed coordinator now serializes platform catalog mutations with tenant enablement and terms decisions, reads the authoritative platform events, and rejects superseded terms before tenant mutation. Focused tests cover both command orderings, persisted tenant revision, exact retry, cross-tenant message-ID isolation, and altered rendered terms. The ordering test uses the real router/coordinator/policy with simulated actors; a live Dapr sidecar concurrency test has not run. Keep `NC-5.3-PLATFORM-CATALOG-SCOPE` open until its evidence is accepted, the operator supplies a complete legacy tenant inventory, and the external EventStore gateway host registers `AddAgentsEventStore` (DW-21).

## Spec Change Log

- 2026-09-24 review loop 1: BH3, BH4–BH7, BH10, and EH2 exposed missing authoritative freshness, command-specific confirmation, legacy projection catch-up, and complete tenant-visible terms evidence. Added explicit code paths, tests, and acceptance above; the known-bad state is a stale or unrelated projection being treated as current truth. KEEP: reserved `system` streams, tenant-safe join, pure aggregates, EventStore coordination, server-stamped terms, explicit submitted/pending/confirmed stages, prior accepted review patches, and zero-warning test gates. Existing committed feature code is retained under repository Git instructions; this loop derives corrective changes forward without reverting commits.
- 2026-09-24 review loop 2: LB1–LB2, LB4–LB6, LB8–LB11, EH2, and VG1–VG2 exposed tenant-stream lag, migration upgrade/target conflicts, optional update evidence, projection truth gaps, a lost pending lock, incomplete operator controls, and missing boundary assertions. Added the corrective tasks and acceptance above. Known-bad state avoided: a committed tenant revocation remains selectable or a pending decision can be resubmitted. KEEP: the already verified platform checkpoint, exact command outcome path, bounded projected command IDs, localized terms view, legacy catch-up design, and prior review fixes. Existing committed feature code remains under repository Git instructions; derive corrections forward without reverting commits.
- 2026-09-24 review loop 3: LC1–LC8, EC3, and VG5 exposed public tenant truth based on lagging projections, deadline drift while reads/pages remain open, tenant enablement UI gates, migration target/status races, and a missing zero-event wire assertion. Added the corrective tasks and acceptance above. Known-bad state avoided: a stale projection presented as current or a different command's target state confirming migration. KEEP: both authoritative selection checkpoints, exact command ID UI confirmation, migration's one-way disabled-to-enabled upgrade, localized operator controls and pending locks, zero-warning gates, and all prior accepted fixes. Existing committed code remains under repository Git instructions; derive corrections forward.
- 2026-09-24 review loop 4: LD4–LD5, LD8, LD10, LD12, EC7, and VG6–VG7 exposed remaining projection-only query/operation surfaces, page-local pending identity, a final migration race, undefined capability bits, and an untested fenced source guard. Added shared freshness, session retention, final revalidation, validation, and tests above. Known-bad state avoided: a public read claiming confirmed stale terms or a refreshed page permitting a duplicate unresolved decision. KEEP: exact command outcome and projection identity checks, operator/tenant local locks, grace refresh, source/target migration checkpoints, localization, and warning-free gates. Existing committed feature code remains under repository Git instructions; derive corrections forward.
- 2026-09-24 review loop 5: L5E2, L5B1–L5B2, L5B5, L5B9–L5B10, and the verified patch findings exposed checkpoint-equivalent migration races, a query deadline race, missing-row selection truth, stale lifecycle intent, a model-wide enablement lock, and absent route/sequence tests. Added explicit checkpoint, clock, lifecycle, UI, and test requirements above. Known-bad state avoided: a migration or query claiming current truth after a source/target or grace change, and one tenant's pending enablement blocking another. KEEP: all previously verified exact command outcomes, authoritative named-head checks, tenant-safe reads, session locks, grace refresh, zero-warning gate, and the operator list's honest pending completeness truth. Existing committed feature code remains under repository Git instructions; derive corrections forward without reverting commits.

## Review Triage Log

| Finding | Verdict and evidence | Route |
| --- | --- | --- |
| B1 | medium — `EntryKey` accepts its own separator in IDs, and the new tenant fold also uses it; distinct pairs can alias. | patch |
| B2 | medium — migration fingerprints `Status`, so tenant-specific disabled state falsely conflicts with an enabled peer. | patch |
| B3 | false — `MigrateAsync` explicitly takes a complete operator inventory, reports only work for those IDs, and NC closure remains pending independent inventory acceptance; it does not attest global completeness. | reject |
| B4 | medium — platform `MigratedFrom` depends on the supplied tenant set, preventing a later omitted tenant from joining an existing exact platform target. | patch |
| B5 | false — the pre-migration legacy contract had no data-handling record or history; no historical terms exist to copy from those streams. | reject |
| B6 | medium — public tenant disable checks for terms before dispatch even though disable needs no current terms. | patch |
| B7 | medium — enablement's value-based no-op precedes `ExpectedRevision`, allowing a distinct stale command to succeed. | patch |
| B8 | medium — public decision precheck ignores effective time and declaration, then records the server snapshot as caller confirmation. | patch |
| B9 | medium — a committed decision retry after a terms update fails the projected-current check before EventStore can reconcile its message ID. | patch |
| B10 | medium — governance HTTP writes omit the available idempotency and correlation headers, preventing callers from controlling retry identity. | patch |
| B11 | medium — an absent projection returns pending truth but the initial tenant page renders Empty because it checks entry count only. | patch |
| B12 | false — the review artifact includes a separate prefixed EventStore submodule diff, so its changes can be reviewed or applied; repository instructions prohibit creating a submodule commit solely for this build. | reject |
| V1 | medium — authorized tenant list/get query handlers have no executed disclosure test, leaving a meaningful regression gap. | patch |
| V2 | medium — the migration test's fixture-based persistence bypasses label, limits, capabilities, configuration, pricing, and version. | patch |
| V3 | medium — the public authorized tenant decision dispatch is not exercised by current tests. | patch |
| E1 | medium — `HasValidPricing` applies a version-one creation rule to a valid migrated or updated version above one, blocking selection. | patch |
| E2 | medium — a non-null confirmed terms record with null regions reaches `SameFields` and throws rather than returning a safe rejection. | patch |
| E3 | medium — same full-snapshot mismatch as B8; the public precheck is weaker than the coordinator. | patch (B8) |
| E4 | medium — same stale enablement no-op as B7. | patch (B7) |
| E5 | medium — a distinct stale decision with the same value returns no-op before revision validation. | patch |
| E6 | low — imported data-handling version `int.MaxValue` can overflow on the next terms change. | patch |
| E7 | low — imported capability version `int.MaxValue` can overflow on update. | patch |
| E8 | false — `ProjectedProviderCatalogReader` is an internal server selection/activation port; its callers use only readiness and capability version and never serialize the returned platform view to a tenant. Public tenant queries use `TenantProviderCatalogEntryView`. | reject |
| A1 | low — final audit found the same `int.MaxValue` overflow in migrated pricing on a changed price; the guard and focused aggregate test now reject it before arithmetic. | patch |
| BH1 | medium — `CreateEntry` converts a missing projection's `AuthoritativePending` result into `EntryNotFound`; a detail read asserts absence before the join is known. | patch |
| BH2 | false — `PlatformNotReady` is the required platform blocker when the platform entry is disabled or invalid; the terms record remains on the tenant view. | reject |
| BH3 | medium — a committed platform terms update can precede its projection, leaving the old accepted terms selectable through the projected reader. The implementation plan lacks an authoritative freshness gate for selection and activation. | bad_spec |
| BH4 | medium — the catalog write path reports `Submitted` for a dispatched receipt without resolving a synchronous rejection or later terminal status; the UI can remain pending after a rejection. The plan lacks command-outcome correlation. | bad_spec |
| BH5 | medium — an unchanged tenant enablement is an aggregate no-op, so the UI's required new message ID and revision never arrive and polling stays pending. | bad_spec (BH4) |
| BH6 | medium — an identical tenant terms decision is also a no-op, leaving its UI confirmation poll pending for the same reason. | bad_spec (BH4) |
| BH7 | high — platform confirmation checks only capability version or status; another operator's successful update can satisfy it after this command was rejected. Command-specific outcome evidence is missing. | bad_spec (BH4) |
| BH8 | medium — the French catalog editor accepts only `true`/`false` text for training use, so the localized UI offers an English-only input format. | patch |
| BH9 | false — legacy create/update paths already validated label, limits, configuration reference, flags, pricing, and versions; their persisted projections cannot contain the described invalid source fields through normal writes. | reject |
| BH10 | medium — the new projection handler acknowledges undelivered legacy events without folding them, so migration can consume a permanently stale legacy model. Catch-up before migration is absent from the plan. | bad_spec |
| BH11 | low — selecting another tenant entry leaves the previous truth or failure beside its decision form; clearing those two local fields is a direct correction. | patch |
| BH12 | maybe-false — simulated coordinator actors passed, but a live Dapr sidecar ordering test has not run. The external gateway host and sidecar test are needed to establish whether runtime serialization fails. | defer (unverified medium) |
| EH1 | medium — the tenant reader passes an eligibility-derived selectability flag, but `ProviderSelectionVerdict` ignores it, permitting a `Valid` selection with unaccepted terms. | patch |
| EH2 | medium — the tenant terms page does not render the effective time or tightening declaration and diff that the confirmed terms snapshot and PRD make tenant-visible. | bad_spec |
| EH3 | low — tenant revision can overflow after 2,147,483,647 mutations; that scale is implausible for a tenant stream and a fix adds branches to both write paths. | reject |
| VG1 | medium — no live reader test proves that unaccepted or expired terms make a projected entry nonselectable and block the interaction gate; the current tests isolate the join and gate. | patch (EH1) |
| VG2 | medium — `ProviderSelectionVerdict` never checks the tenant selectability flag, so selection and activation can record `Valid` even when the join marked terms ineligible. | patch (EH1) |
| LB1 | high — the reader checks only the platform stream head; a committed tenant disable or decline can remain selectable until its projection catches up. | bad_spec |
| LB2 | medium — migration ignores target status when matching metadata, and only repairs disabled-to-enabled; an enabled target with disabled legacy sources passes as success. | bad_spec |
| LB3 | carried false — same inventory-completeness claim as B3; migration accepts the operator-supplied inventory and NC closure remains separately gated by complete inventory evidence. | reject |
| LB4 | medium — a public update with null expected capability version bypasses the only update concurrency check and can overwrite newer metadata; enable/disable operate on current status and do not overwrite those fields. | bad_spec |
| LB5 | medium — the delivery preflight resolves event types but does not deserialize payloads; a corrupt event makes `Fold` stop at checkpoint zero while the handler can acknowledge a partial model. | patch (moot under loopback) |
| LB6 | medium — `CreateList` with a missing model and no expected version marks the empty platform catalog current and confirmed. | patch (moot under loopback) |
| LB7 | carried false — same platform-blocker/status claim as BH2; `PlatformNotReady` is the required blocker and the terms record remains visible. | reject |
| LB8 | medium — `ReadPlatformModelAsync` catches a store failure as null, so tenant enablement reports `NotFound` for a store outage. | bad_spec |
| LB9 | medium — tenant decision polling times out to `AuthoritativePending` but releases `_busy`, allowing another decision while the earlier one has no terminal outcome; UX-DR31 requires the pending lock. | bad_spec |
| LB10 | medium — the operator editor hardcodes text generation on creation and preserves safe flags on edit, so the UI cannot govern those recorded fields. | bad_spec |
| LB11 | medium — blank configuration-reference input means retain, so an operator cannot explicitly clear the existing reference through the UI. | bad_spec |
| EH4 | high — same tenant stream freshness gap as LB1; a delayed disable or decline remains selectable. | bad_spec (LB1) |
| EH5 | medium — older legacy read models have only `LastSequenceNumber`; a delayed event at sequence two fails the new per-stream gap check forever because its checkpoint defaults to zero. | bad_spec |
| EH6 | false — `ConcurrencyConflict` is an infrastructure failure without a domain rejection event; `CommandStatusQueryResponse.IsRejected` deliberately excludes it, and `Unavailable` is the safe terminal result. | reject |
| VG3 | medium — the owning tenant is returned by the status controller but not asserted at the API boundary or by the story gate; removing it would cause the outcome reader to reject valid status. | patch (moot under loopback) |
| VG4 | medium — tenant UI tests check timestamp labels but not the supplied effective and declaration values; a wrong date would pass. | patch (moot under loopback) |
| LC1 | carried medium — same missing-projection detail claim as BH1: `CreateEntry` still sets `EntryNotFound` while the list truth is pending. | patch (rederive under loopback) |
| LC2 | high — public tenant list/detail marks existing projections current without reading either committed stream head, so a delayed terms change or revocation is displayed as current. | bad_spec |
| LC3 | medium — the open tenant page holds a grace status computed at load time past its exclusive deadline until another local refresh. | bad_spec |
| LC4 | medium — the operator page disables tenant enablement editing with no platform terms and its submit guard prevents a disable that the public path now permits. | patch (moot under loopback) |
| LC5 | medium — the operator page releases `_busy` after tenant enablement polling times out, allowing another same-target decision while the first outcome is unknown. | bad_spec |
| LC6 | medium — migration waits for matching target projections without checking the submitted command outcome, so a rejected command can be reported pending or another migration's matching projection can count as its confirmation. | bad_spec |
| LC7 | high — migration checks only legacy source freshness; an already committed change ahead of an existing platform or tenant target projection can produce a false `NoOp` or conflict. | bad_spec |
| LC8 | low — an arbitrary missing command-status record maps to `Submitted` indefinitely; the caller has no receipt evidence for that ID, so `UnableToVerify` states the uncertainty more accurately. | patch (moot under loopback) |
| LC9 | low — full platform replay adds linear validation cost as a model's update history grows, but normal catalog histories are small and a bounded state design adds substantial complexity without an observed latency problem. | reject |
| LC10 | low — each distinct source conflict adds a coordinator rejection key; retaining retry identity is required, and ordinary operator/tenant use adds few such keys relative to the durable status ledger. A bounded retention policy would add complexity without a demonstrated storage pressure. | reject |
| EC1 | low — a command identity may leave the 64-item projection window after 64 later same-stream commands before the caller checks; this volume during a governance poll is unlikely and a persisted-stream fallback adds significant complexity. | reject |
| EC2 | carried low — same `int.MaxValue` tenant revision overflow as EH3; that mutation count is implausible and the added guards would be disproportionate. | reject |
| EC3 | medium — tenant eligibility is computed before awaited authoritative checkpoint reads; the exclusive grace deadline can pass while those reads are in flight and leave a `Valid` result. | bad_spec |
| EC4 | false — production terms effective times are stamped from server time, legacy entries had no terms, and the near-`MaxValue` input is unreachable through the governed command path; raw gateway exposure remains separately deferred. | reject |
| EC5 | false — the projection consumes domain-produced catalog events; aggregate validation rejects semantically invalid values before emission, while the changed preflight handles unreadable bytes and unresolved event types. No normal producer of the proposed syntactically valid but invalid event was shown. | reject |
| VG5 | medium — no gateway client test deserializes a completed HTTP status with `EventCount = 0`; losing that nullable field would leave authoritative no-ops unconfirmed. | patch (moot under loopback) |
| LD1 | carried false — same operator-inventory completeness claim as B3/LB3; migration accepts a supplied inventory while NC closure still requires independent completeness evidence. | reject |
| LD2 | false — legacy aggregate pricing assignment already uppercases currency before projection, and legacy entries had no data-handling regions; normal persisted legacy sources cannot carry the proposed raw values. | reject |
| LD3 | false — the pre-migration legacy aggregate validates pricing and positive limits before emitting events; the proposed invalid later group cannot arise through the authoritative legacy write path. | reject |
| LD4 | high — operator list/detail operations read the platform projection without comparing its entry stream heads, so a committed disable or terms update can be labeled confirmed while the projection lags. | bad_spec |
| LD5 | medium — operator tenant-enablement inspection returns the projected revision/status without checking the committed tenant stream head, inviting an obsolete revision submission. | bad_spec |
| LD6 | false — a platform command committed during an already-running selection read is concurrent with that read; its platform-head check is a valid linearization point, and activation performs its own validation read. The specified stale-at-read case remains blocked. | reject |
| LD7 | carried low — same 64-identity eviction case as EC1; more than 64 same-stream governance events before a poll is unlikely, and fallback replay would add substantial complexity. | reject |
| LD8 | medium — component-local pending IDs disappear on navigation/refresh even though UX-DR31 scopes advisory locks to the user session; another command can then be sent before exact truth. | bad_spec |
| LD9 | low — a deadline refresh failure leaves the page visibly pending and blocked until manual reload; transient failure is uncommon and an automatic retry loop adds lifecycle complexity. | reject |
| LD10 | medium — create/update accept numeric capability bits outside the four declared safe flags, violating the allow-listed contract for direct API callers. | patch (moot under loopback) |
| LD11 | carried low — same full-history coordinator replay cost as LC9; ordinary per-model update histories are small and no latency breach is demonstrated. | reject |
| LD12 | medium — multi-entry migration checks each target as it goes but can return confirmed after an earlier target is concurrently changed; final target revalidation is missing. | bad_spec |
| EC6 | carried false — same semantically invalid direct event claim as EC5; normal projections consume validated domain events, and no reachable producer was shown. | reject |
| EC7 | high — EventStore tenant `/query` joins projections directly and labels them confirmed while a committed terms or enablement event may await projection. | bad_spec (VG7) |
| EC8 | false — an enabled tenant entry absent from the platform projection is explicitly detected by `IsTenantCatalogCurrentAsync`; a new entry not enabled for that tenant is correctly omitted. | reject |
| EC9 | medium — tenant enablement after a committed platform create but before its projection currently reports `NotFound` even though the authoritative entry stream exists. | bad_spec |
| VG6 | medium — fenced coordinator stale-source validation has no executed test after a reconciliation miss; a fenced-only bypass could persist superseded terms unnoticed. | patch (moot under loopback) |
| VG7 | high — the registered EventStore `/query` path lacks the committed-head check already added to client operations, so it can return stale tenant eligibility as confirmed. | bad_spec |
| L5V1 | medium — no test routes a fenced provider command through the real coordinator policy, so a fenced-only bypass could commit a stale tenant decision while actor-only and unfenced tests pass. | patch (moot under loopback) |
| L5V2 | medium — no test skips a tenant event before a later delivery; a removed sequence guard could advance the checkpoint to the head while leaving an old enabled state. | patch (moot under loopback) |
| L5E1 | medium — `BeginEnablement` marks an entire model pending when any tenant has an outstanding enablement, and the submit guard blocks a different tenant despite its distinct key. | patch (moot under loopback) |
| L5E2 | medium — final migration compares current target heads with current projections and expected metadata/status, but a concurrent disable/re-enable can advance a target checkpoint and restore the expected state unnoticed. | bad_spec |
| L5E3 | carried low — same deadline-refresh failure as LD9; the page becomes stale and blocked until manual reload, while retry scheduling adds lifecycle complexity for an uncommon transient fault. | reject |
| L5B1 | medium — tenant `/query` constructs eligibility before awaited stream-head reads; grace can expire during those reads and a serialized result can still report selectable Grace. | bad_spec |
| L5B2 | medium — the selection reader skips the platform head when its row is absent; an enabled tenant key whose platform create committed before projection can be reported as missing rather than pending. | bad_spec |
| L5B3 | false — the cited reader is an internal selection port and its public `SelectProviderModelAsync` route is still unavailable; no 5.3 tenant-facing read discloses this status. The tenant query path filters hidden keys before platform-specific checks. | reject |
| L5B4 | false — `AgentProviderSelectionOrchestrator` is internal and the public 5.3 selection operation returns `Unavailable` before invoking it, so the `NotConfigured` verdict is not disclosed to a tenant by this story's public surface. | reject |
| L5B5 | medium — platform enable/disable commands have no caller-observed version, so a stale operator lifecycle command can reverse a more recent status decision while the aggregate checks only present status. | bad_spec |
| L5B6 | false — catalog projection events are produced by the aggregate from a scope-validated envelope and command identity; no reachable producer of the proposed misaddressed payload was shown. Direct raw gateway exposure is tracked separately. | reject |
| L5B7 | false — tenant enablement/decision events are produced from the validated envelope tenant, and the aggregate rejects a mismatched command tenant before emission; the proposed cross-tenant event cannot arise through the governed write path. | reject |
| L5B8 | carried low — same 64-ID projection-window eviction claim as EC1/LD7; normal governance command volumes make it unlikely, and a persisted-stream fallback adds substantial complexity. | reject |
| L5B9 | medium — migration checks legacy source heads before dispatch but not at final confirmation; a previously admitted legacy event can commit during migration after preflight and leave copied targets stale. | bad_spec |
| L5B10 | medium — the operator editor hardcodes `Enabled: true` on create, so a model cannot be staged disabled through the UI before terms are complete even though the domain supports it. | bad_spec |
| L5B11 | false — a governed acceptance is coordinated against the exact current platform snapshot, which is then retained in immutable platform history; migration does not create accepted tenant terms. No reachable missing-history acceptance was shown. | reject |
| L5B12 | carried maybe-false — same live-Dapr ordering evidence gap as BH12; the external gateway host and sidecar remain unavailable, with no new observed runtime failure. | defer (unverified medium; already recorded) |
| FVG1 | high — a real EventStore no-op returns `EventCount = 0` but `AggregateActor.CompleteTerminalAsync` stores null for zero; the new status API and outcome reader therefore cannot confirm an authoritative no-op. The actor-to-status boundary lacks a test. | patch |
| FB1 | high — the stream controller returns 404 `missing-stream` for an absent target and the gateway throws; migration's sequence-zero preflight catches it as false, so a first migration remains pending before creating any target. | patch |
| FB2 | high — public tenant reads clear stale entries but retain projected command IDs; UI polling can use that ID to claim `ProjectionConfirmed` while either authoritative head is ahead. | patch |
| FB3 | high — catalog, enablement, and decision polling accept a projected ID with a nonterminal outcome when the receipt said pending, allowing confirmation before the exact command reaches successful terminal status. | patch |
| FB4 | carried low — same 64-ID eviction case as EC1/LD7/L5B8; normal governance volume makes it unlikely and persisted replay adds significant complexity. | reject |
| FB5 | medium — disabled entries created without terms cannot be edited because `_editing` alone forces terms validation, preventing label/pricing/capability staging until terms exist. | patch |
| FB6 | high — tenant disablement unnecessarily reads and validates platform terms first; an unavailable or lagging platform projection can block a safety revocation that needs no current terms. | patch |
| FB7 | medium — legacy full replay rebuild removes rows by hashed entry ID while the legacy stream ID is the tenant ID, so an orphaned projected legacy row survives a rebuild. | patch |
| FB8 | low — a transient post-submission failure leaves `_storeUnavailable` latched until navigation or refresh; the page stays fail-closed and session locks recover on reload, while safe in-place recovery needs separate storage/network fault state. | reject |
| FB9 | low — a malformed detail payload can be shaped as pending rather than a validation failure; such payloads are uncommon and a distinct handler/base validation path adds branching without a data leak or accepted write. | reject |
| FB10 | low — a pending grace refresh leaves the open page stale until manual reload; it remains blocked and the transient retry timer would add lifecycle complexity. | reject |
| FE1 | medium — a rejected create can advance a fully projected stream without a catalog row; comparing that stream with zero reports `Unavailable` forever instead of a confirmed missing entry. | patch |
| FE2 | medium — blank provider/model input reaches `ProviderCatalogIdentity.EntryId` in tenant enablement and throws instead of returning a shaped validation result. | patch |
| FE3 | carried low — same `int.MaxValue` tenant revision overflow as EH3/EC2; more than two billion successful mutations is implausible and guards would add complexity. | reject |
| FE4 | low — lifecycle revision can overflow after more than two billion status toggles; this is implausible and a guard adds a new rejection path without a realistic caller. | reject |
| FE5 | carried false — same misaddressed platform event claim as L5B6; governed events use the validated envelope and command identity, with no reachable alternate producer shown. | reject |
| FE6 | carried false — same cross-tenant event claim as L5B7; the aggregate emits the validated envelope tenant, not an arbitrary payload tenant. | reject |
| FE7 | false — the tenant aggregate emits a decision only after an enabled entry exists in the same stream, and the projection's contiguous-sequence guard prevents skipping its enablement event. | reject |
| FE8 | medium — same legacy rebuild orphaned-row defect as FB7; a tenant-wide legacy replay must replace rather than retain rows for that stream. | patch (FB7) |
| FE9 | low — slash-delimited grid keys can collide for otherwise valid provider/model pairs because identifiers have no slash restriction; using `ProviderCatalogIdentity.EntryId` is a direct correction in both grids. | patch |
| R25B1 | medium — the selection reader returns `EntryNotFound` from a stale tenant projection before checking its tenant stream head. A committed enablement can therefore be graded `Missing` instead of `Unavailable`; checking the tenant head first preserves hidden/absent equality. | patch |
| R25B2 | false — the tenant head read is a valid linearization point for a concurrent disable or decline; a command committed during later platform reads is concurrent with this read, and activation performs a new validation. Rechecking cannot eliminate a subsequent race. | reject |
| R25B3 | carried low — the same 64-ID eviction case as EC1, LD7, L5B8, and FB4 remains unlikely during a governance poll; durable fallback adds substantial complexity. | reject |
| R25B4 | medium — changing the selected tenant leaves the prior tenant's expected revision and enablement switch values in the form. A same-revision target can receive the wrong intent; reset both fields on tenant change. | patch |
| R25B5 | low — disabling from a newly opened operator page during a platform projection outage has no row to select, although an already selected row can still be disabled. Such outages are uncommon, and a separate tenant/model entry flow adds public UI and validation complexity. | reject |
| R25B6 | carried low — the same grace-refresh failure as LD9 and L5E3 leaves the page safely pending until reload; a retry scheduler adds lifecycle complexity for a transient fault. | reject |
| R25B7 | low — an open page does not live-update after another actor changes terms or enablement, but the server revalidates decisions and browser reload retrieves current truth. A periodic read loop adds ongoing network and lifecycle cost for a stale display that is not used to authorize a write. | reject |
| R25B8 | carried false — the governed aggregate emits tenant-matching, revision-ordered events and the projection rejects sequence gaps; the proposed malformed event has no reachable producer through this story's write path, as L5B7 and FE7 establish. | reject |
| R25B9 | low — an exceptional migration read returns an HTTP failure, while the repeatable migration preflight and exact-target checks safely resume after a partial run. Returning partial counts for a store outage needs broad exception wrapping without preventing false confirmation. | reject |
| R25B10 | false — operator lists deliberately remain `AuthoritativePending` without a global platform inventory; they do not claim that known row heads prove completeness. Adding an inventory is a separate capability, and the current truth is honest. | reject |
| R25B11 | low — the sprint comment still says eleven patches remain after they passed verification. Updating that one comment directly restores accurate tracking. | patch |
| R25B12 | carried false — the spec explicitly keeps `NC-5.3-PLATFORM-CATALOG-SCOPE` open for complete legacy inventory, gateway registration, and live Dapr evidence, as B3 and LB3 already establish; it makes no closure claim. | reject |
| R25E1 | medium — `XTS` and `XXX` were valid under the previous currency list, so persisted legacy entries can contain them. Migration preflight checks only null pricing; a later model can reject after earlier targets commit. Validate every legacy price under current rules before dispatch. | patch |
| R25E2 | low — `ReceiptEffect` calls `GetString()` on a non-string JSON effect, throwing after dispatch and obscuring the command identity. A `ValueKind` guard can return unverifiable truth without an exception. | patch |
| R25E3 | carried low — same 64-ID eviction claim as EC1, LD7, L5B8, FB4, and R25B3; normal governance volume makes it unlikely and durable fallback adds complexity. | reject |
| R25V1 | medium — no public `ListEntriesAsync` test pins `AuthoritativePending` when all known heads match and no expected version is supplied. Removing the list-completeness guard could show an incomplete operator catalog as confirmed with the current tests green. | patch |
| R26B1 | carried low — the tenant revision can overflow only after more than two billion successful mutations; EH3/EC2/FE3 already reject disproportionate exhaustion guards. | reject |
| R26B2 | carried low — lifecycle revision exhaustion likewise requires more than two billion toggles; FE4 already rejects the extra guard. | reject |
| R26B3 | carried low — the 64-ID projection window can evict an older pending command after 64 later same-stream writes; EC1/LD7/L5B8/FB4/R25B3 already reject a costly replay fallback for this unlikely polling volume. | reject |
| R26B4 | medium — a valid dispatched receipt without an effect loses its message identity if the immediate status lookup fails, so the UI may allow another write while the first is unresolved. Preserve the receipt as pending truth and test a failed lookup. | patch |
| R26B5 | carried low — a browser clock ahead of server time can leave a Grace page stale after the one scheduled refresh; LD9/L5E3/FB10/R25B6 already reject a retry scheduler for this safely blocked, uncommon condition. | reject |
| R26B6 | medium — deadline refresh can replace selected terms while retaining justification, allowing the newly displayed version to be accepted without a fresh confirmation. Clear decision input and truth when the selected terms snapshot changes, and test it. | patch |
| R26B7 | carried false — `MigrateAsync` operates only on its explicit operator inventory and never attests global completeness; B3/LB3 already keep NC closure gated on separately accepted inventory evidence. | reject |
| R26B8 | carried low — an exceptional migration read yields an HTTP failure, but exact-target preflight allows safe retry; R25B9 rejects broad exception wrapping that would not prevent false confirmation. | reject |
| R26B9 | low — a tenant without a projection remains pending rather than showing confirmed empty; absent projection is intentionally pending until completeness can be proven, and changing the read/result contracts adds branches without an unsafe claim today. | reject |
| R26B10 | low — sequential head checks add catalog-size latency, but no measured breach or everyday catalog size justifies batch infrastructure; the existing bounded catalog is small. | reject |
| R26B11 | carried false — `PlatformNotReady` is the required blocker when the platform entry is not selectable, while the tenant view still carries its terms; BH2/LB7 already refute the claimed loss of terms. | reject |
| R26E1 | carried low — same 64-ID eviction as EC1/LD7/L5B8/FB4/R25B3/R26B3; a fallback replay adds complexity for an unlikely 64-write polling race. | reject |
| R26E2 | medium — `PublishFailed` means the migration command's events are stored for drain recovery, yet migration labels it `DispatchFailed`; return pending truth for that status and test it. | patch |
| R26V1 | medium — the registered create/update admission adapters normalize server-stamped terms times, but no retry test pins that behavior. Add create and update equal-intent and semantic-divergence assertions. | patch |

## Design Notes

PRD FR-33 and UX restrict configured state/reference to Platform Operators despite broad Story 5.3 query wording. Use distinct views. PRD assumption A-10 remains a launch gate.

Grace requires each pending version to cumulatively tighten the tenant's accepted terms and carry a recorded declaration against its immediate predecessor. A platform declaration cannot know each tenant's accepted version, so an adjacent loosening blocks grace even when the newest terms still tighten the older accepted terms.

## Verification

**Commands:**
- `pwsh ./eng/verify-story-5.3.ps1` — warning-free owning build and focused/full test projects, including persisted end state and negative cases.

**2026-09-24 result:** The command passed with zero build warnings and no skipped tests. Focused suites passed 5/80/64/16 cases; the five full owning projects passed 689/6/843/694/1104 cases. The accepted chunk (a) patches are implemented and covered. Review chunks (b)–(d) remain pending. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open until the stated external evidence, complete legacy inventory, and gateway registration are accepted.

**Review loop 1 result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed after the freshness, outcome, UI, and migration corrections: zero build warnings; focused 5/80/79/22; full 689/6/843/709/1112; no skipped tests. Exact command ID windows are capped at 64 per stream. bUnit covers the Fluent switch role and boolean change event; native Space/Enter behavior remains for platform-host browser evidence. The EventStore submodule has three required uncommitted status-contract edits; its parent pointer remains unchanged.

**Review loop 2 result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed after the tenant checkpoint, migration, projection, operator controls, lock, and boundary-test corrections: three builds with zero warnings; focused EventStore server/client, domain, Agents server/UI 30/1/81/86/26; full owning projects 689/6/844/716/1116; composition 9/7; no skipped tests. Root and EventStore worktrees pass `git diff --check`.

**Review loop 3 result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed after the public read, grace, migration outcome, and enablement UI corrections: three builds with zero warnings; focused EventStore server/client, domain, Agents server/UI 30/2/81/94/28; full owning projects 689/6/844/724/1118; composition 9/7; no skipped tests. Returning to a pending enablement shows localized pending truth and keeps the target locked. Both worktrees pass `git diff --check`.

**Review loop 4 result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed after the authoritative read, session lock, final migration, and safe flag corrections: three builds with zero warnings; focused EventStore server/client, domain, Agents server/UI 31/2/83/104/33; full owning projects 689/6/846/734/1125; composition 9/7; no skipped tests. Root and EventStore worktrees pass `git diff --check`. Operator catalog lists remain `AuthoritativePending` because EventStore exposes no global provider/model stream inventory; named detail reads and tenant lists can confirm from their authoritative stream heads. The external `NC-5.3-PLATFORM-CATALOG-SCOPE` evidence gate remains open.

**Review loop 5 result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed after the checkpoint, query-time grace, missing-row, lifecycle revision, operator UI, and integration corrections: three builds with zero warnings; focused EventStore server/client, domain, Agents server/UI 31/2/84/114/35; full owning projects 689/6/847/744/1127; composition 9/7; no skipped tests. The external `NC-5.3-PLATFORM-CATALOG-SCOPE` evidence gate remains open.

**Final review patch result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed after the zero-event status, exact missing-stream, read freshness, safe revocation, legacy rebuild, validation, and UI truth corrections: three builds with zero warnings; focused EventStore server/client, domain, Agents server/UI 32/2/84/123/40; full owning projects 689/6/847/753/1132; composition 9/7; no skipped tests. Root and EventStore staged and unstaged diffs passed `git diff --check`. All final review patch findings were fixed and covered by focused tests. Rejected low-probability and unsupported findings remain documented in the triage log. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open pending accepted complete legacy inventory, external gateway registration (DW-21), and live Dapr sidecar evidence.

**2026-09-25 re-review patch result:** `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with zero build warnings and no failed or skipped tests after all eleven accepted re-review patches. Focused domain tests passed 115 cases; focused EventStore server/client passed 32/2. Root `git diff --check` passed. The external NC evidence gate remains open.

**2026-09-25 final review result:** Three independent review layers completed; six verified direct fixes were applied and all other findings were triaged above. `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with three zero-warning builds, focused EventStore server/client/domain/Agents server/UI suites of 32/2/115/131/40 cases, full owning projects of 689/6/879/761/1132 cases, and composition suites of 9/7 cases; no tests failed or skipped. `git diff --check` passed. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open pending complete legacy inventory, external gateway registration (DW-21), and live Dapr sidecar evidence.

**2026-09-25 group 1 fourth-pass result:** Four review layers completed on domain and contracts; five verified patches were applied (XAD removed from tender currencies, `ProviderModelEntryCreated` summary corrected, and tests for platform disable, metadata-only history/grace, and the stream-address guard on every handler). `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with three zero-warning builds and no failed or skipped tests (domain 904, contracts 689, server 762, UI 1134). Groups 2 (server/EventStore/projections) and 3 (client/UI) remain for review.

**2026-09-25 group 3 first-pass patch result:** All 16 accepted review patches are implemented. `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with three zero-warning builds, focused EventStore server/client/domain/Agents server/UI suites of 32/2/140/134/53 cases, full owning projects of 689/6/904/764/1156 cases, and composition suites of 9/7 cases; no tests failed or skipped. The shared Builds catalog selects EventStore `3.108.1`, so the build conformance test now compares the effective value to the catalog instead of hardcoding `3.106.0`. Root `git diff --check` passed. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open pending complete legacy inventory, external gateway registration (DW-21), and live Dapr sidecar evidence.

**2026-09-26 review patch result:** Four new review findings were patched: valid receipts retain pending identities after an unverifiable immediate status read, migration treats stored `PublishFailed` events as pending, changed terms clear a prior tenant decision input on refresh, and create/update admission retry normalization is pinned by tests. `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with three zero-warning builds, focused EventStore server/client/domain/Agents server/UI suites of 32/2/140/137/54 cases, full owning projects of 689/6/904/769/1157 cases, and composition suites of 9/7 cases; no tests failed or skipped. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open pending complete legacy inventory, external gateway registration (DW-21), and live Dapr sidecar evidence.

**2026-09-26 group 2 slice 1 patch result:** All 13 accepted patches are implemented. `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with three zero-warning builds, focused EventStore server/client/domain/Agents server/UI suites of 34/2/140/159/54 cases, full owning projects of 689/6/904/798/1157 cases, and composition suites of 9/7 cases; no tests failed or skipped. Root and EventStore worktrees pass `git diff --check`; the EventStore coordinator fix and its tests are uncommitted submodule edits. Slice 2 (migration, projections, freshness, query handlers, projected reader, selection verdict) remains to be reviewed. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open pending complete legacy inventory, external gateway registration (DW-21), and live Dapr sidecar evidence.

**2026-09-27 group 2 slice 2 patch result:** All 17 accepted patches (including decision option 1) are implemented. `pwsh -NoProfile -File eng/verify-story-5.3.ps1` passed with three zero-warning builds, focused EventStore server/client/domain/Agents server/UI suites of 34/2/140/174/54 cases, full owning projects of 689/6/904/816/1157 cases, and composition suites of 12/7 cases; no tests failed or skipped. With the migration, reader, and query-base fixes reverted, all nine fix-dependent new tests failed. Root `git diff --check` passed. All four review groups are now complete. `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open pending complete legacy inventory, external gateway registration (DW-21), and live Dapr sidecar evidence; the platform-query authentication residual is deferred under DW-21.

## v7 requirement trace

- R4 (FR-4) — Manage Global Providers Aggregate; see the imported criteria and governing epic.
- R5 (FR-5) — Select Provider And Model Per Agent; see the imported criteria and governing epic.
- R8 (FR-19) — Enforce Tenant Isolation; see the imported criteria and governing epic.
- R9 (FR-20) — Enforce Role And Policy Authorization; see the imported criteria and governing epic.
- R10 (FR-21) — Fail Closed On Dependency Uncertainty; see the imported criteria and governing epic.
- R11 (FR-22) — Provide Admin UI; see the imported criteria and governing epic.
- R12 (FR-23) — Provide API And Client Contracts; see the imported criteria and governing epic.
- R13 (FR-24) — Capture Agent Audit Evidence; see the imported criteria and governing epic.
- R14 (FR-25) — Expose Operational Status; see the imported criteria and governing epic.
- R15 (FR-28) — Define Launch Readiness Controls; see the imported criteria and governing epic.
- R18 (FR-32) — Configure Tenant Cost Caps And Consumption Bounds; see the imported criteria and governing epic.

## v6 epic acceptance and dependencies

As a Platform Operator,
I want one platform Provider/model catalog with explicit tenant enablement,
So that catalog truth is administered once while every tenant sees and selects only entries enabled for it.

**Primary Demonstrable Outcome:** Shipped tenant-scoped catalog state is migrated idempotently into the platform `ProviderCatalog` under reserved tenant `system` plus tenant-scoped `TenantProviderEnablement`, and public tenant queries expose only the enabled safe join.

**Dependencies:**

- **Prior stories:** 5.1.
- **External:** None. Catalog governance and migration do not invoke the Provider; runtime use remains gated by `EXT-PROVIDER-1` in consuming stories.
- **Non-conformance:** `NC-5.3-PLATFORM-CATALOG-SCOPE` remains open in the external-dependency register until the shipped tenant-scoped catalog is migrated and frozen as historical evidence.
- **Resolved historical-consumption ruling:** Product selected Branch B on 2026-09-10: completed historical Story 5.3 executed no `EXT-PROVIDER-1` seam, so no dependency non-conformance was created. This ruling does not commit `EXT-PROVIDER-1`, advance its status, or change its current consumers.
- **Forward dependencies:** None; this story publishes catalog truth but does not invoke the Provider.

**Acceptance Criteria:**

**November audit regression criterion.** For duplicate catalog delivery, use the checkpoint of the addressed stream, including a pre-upgrade tenant catalog. A wholly checkpointed batch produces no write. A mixed batch validates every pending event and rejects a gap before writing. Compare allocations for a duplicate on catalogs of 10, 100 and 1,000 entries.

**Given** an AD-30 `Platform` principal and valid Provider/model capability and pricing metadata
**When** a create, update, enable, or disable command is accepted
**Then** the command targets reserved tenant `system` and one `ProviderCatalog` stream per (`ProviderId`, `ModelId`) and durably records label, platform enablement, text-generation capability, positive context/output/timeout limits, secret reference/configured state, versioned pricing units/currency, and a non-reusable monotonic CapabilityVersion
**And** tenant principals cannot mutate platform catalog state and replay and duplicate delivery produce the same state.

**Given** Provider/model data-handling terms are created or changed
**When** platform catalog governance accepts the change
**Then** the catalog owns and advances `DataHandlingVersion` with the governed capability/pricing record
**And** replay, migration, API/client, UI, and evidence surfaces preserve that version without inferring Provider behavior or consuming `EXT-PROVIDER-1`.

**Given** an enabled Provider/model has a current data-handling record whose four governed fields are presented to an authorized Tenant Agent Administrator
**When** the administrator accepts or declines the named `DataHandlingVersion` with a non-whitespace justification at the expected tenant-enablement revision
**Then** one lock-bearing `DataHandlingAcceptance` command records the decision, actor and role basis, version, exact rendered confirmation set, and authoritative pending/projection-confirmed references without changing platform catalog truth
**And** a stale or superseded version, missing justification, unauthorized actor, duplicate divergent submission, or cross-tenant target is rejected before mutation or Provider work.

**Given** the Provider/model publishes a newer data-handling version
**When** its declared and structurally verified change is a tightening relative to the tenant's last accepted version
**Then** one cumulative grace deadline is derived from the first unaccepted tightening version, later unaccepted versions cannot extend it, and the tenant remains callable only until `EvaluatedAt >= GraceExpiresAt`
**And** a neutral/loosening change, explicit decline, lapsed grace, or missing current/in-force version blocks readiness and Provider invocation with the defined safe reason.

**Given** an authorized Platform Operator and a tenant
**When** a Provider/model entry is enabled or disabled for that tenant
**Then** `TenantProviderEnablement(TenantId)` records the system-catalog entry visibility independently of platform enablement
**And** tenant administrators cannot mutate enablement or infer any other tenant's enablement.

**Given** shipped tenant-scoped Provider catalog streams and read models
**When** the catalog migration runs
**Then** it writes deterministic platform-catalog and tenant-enablement targets carrying `MigratedFrom`, treats an exact repeat as a no-op, and reports a typed conflict for divergent duplicates
**And** legacy streams and projections are frozen for history rather than rewritten or deleted.

**Given** a Provider/model catalog query or Agent model selection
**When** the public client/API and Provider catalog UI consume the projection
**Then** tenant results join `provider-catalog` with `tenant-provider-enablement` and expose current safe capability, pricing, platform and tenant eligibility, configured-state, CapabilityVersion, projection version, and freshness without secret values or Provider SDK types
**And** absent and non-enabled entries return the identical not-found result while a platform-only blocker renders `PlatformNotReady`.

**Given** secret-backed configuration
**When** commands, events, projections, responses, logs, traces, audit summaries, browser output, or accessible names are inspected
**Then** only the secret reference and configured/not-configured state are present
**And** poison secret values are absent from every captured artifact.

**Given** unauthorized, wrong-principal-kind, cross-tenant Agent-selection, stale-revision, regressed-version, or invalid-pricing input
**When** the operation executes
**Then** it fails before durable mutation or secret resolution with a typed support-safe outcome
**And** existing Agents and historical evidence are not rewritten.

**Evidence Manifest:**

| Field | Story 5.3 evidence |
| --- | --- |
| Requirements | FR4, FR5, FR19-FR25, FR28; OQ-29; NFR1, NFR4, NFR6, NFR10; UX-DR4, UX-DR11-UX-DR17, UX-DR21, UX-DR26, UX-DR30, UX-DR41; AD-2, AD-9, AD-10, AD-12, AD-14, AD-15, AD-17, AD-21, AD-22, AD-28 |
| OwnedClauses | FR4.live-provider-catalog; FR4.disabled-not-usable; FR4.data-handling-version-and-governed-record; FR5.future-only-selection; FR5.tenant-data-handling-accept-decline; FR21.missing-or-unaccepted-provider-blocks; FR24.provider-and-acceptance-change-evidence; OQ29.DataHandlingVersion; NFR6.secret-nondisclosure; NFR10.current-pricing-input; UX-DR4.safe-provider-grid; UX-DR21.provider-result-not-inferred; AD-2.platform-catalog-and-tenant-enablement; AD-9.adapter-boundary; AD-10.capability-version-limits-and-data-handling-readiness; AD-12.DataHandlingAcceptance-lock; AD-14.secret-safety; AD-22.acceptance-audit; AD-28.grace-deadline-authority; AD-30.platform-principal |
| Dependencies | Story 5.1; no external dependency; closes `NC-5.3-PLATFORM-CATALOG-SCOPE` |
| EvidenceLevel | Levels 2 and 4: catalog aggregate behavior and live EventStore/query/UI component path |
| TestOrArtifact | ProviderCatalogMigrationTests; ProviderCatalogAggregateTests; TenantProviderEnablementAggregateTests; DataHandlingAcceptanceAggregateTests; DataHandlingGraceDeadlineTests; ProviderCatalogEventStoreIntegrationTests; ProviderCatalogQueryTests; ProviderCatalogUiTests; DataHandlingAcceptanceUiTests; secret poison-sweep report |
| VerificationCommand | pwsh ./eng/verify-story-5.3.ps1 |
| NegativeEvidence | ProviderCatalogAuthorizationTests.CrossTenantSelectionIsDenied; ProviderCatalogAuthorizationTests.TenantPrincipalCannotMutatePlatformCatalogOrEnablement; DataHandlingAcceptanceIsolationTests; StaleSupersededOrUnjustifiedDataHandlingDecisionTests; GraceCannotExtendAcrossUnacceptedVersionsTests; ProviderCatalogVersionRegressionTests; ProviderCatalogMigrationConflictTests; ProviderSecretLeakTests; invalid pricing/limit cases |
| Result | Done under the September 27 review. NC-5.3-PLATFORM-CATALOG-SCOPE remains open for legacy inventory, DW-21 and live sidecar evidence. |

## Prior builds

### spec-5-3-fix-review-readiness-gate

Original record: _bmad-output/initiative-agents/archive-v6/spec-5-3-fix-review-readiness-gate.md.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

##### Intent

**Problem:** Story 5.3 cannot enter adversarial review because its completed specification lacks the mandatory Dev Agent Record and nested File List required by the fail-closed readiness gate.

**Approach:** Add the smallest canonical record structure, list every path changed by this repair, and run the readiness command so it generates fresh managed Release-test evidence and confirms exact File List parity.

**2026-10-10 decision:** Close this repair as superseded. Retain the existing Story 5.3 record and File List, leave the readiness gate retired, and do not generate new gate evidence.

</frozen-after-approval>

##### Implementation Notes

- Added the canonical `## Dev Agent Record` and nested `### File List` to Story 5.3.
- Kept test counts out of hand-authored prose so the readiness command remains the sole owner of managed Release-test evidence.
- Included both artifacts changed by this bounded repair so the File List can match Git status exactly.
- 2026-10-10 continuation: Story 5.3 already contains the record and File List, and the worktree was clean. Commit `2e3fd00ccc07f88e00824e5dfbca059e452af6a0` deliberately removed `tools/check-story-review-readiness.py`, its tests, and the code-review override on 2026-09-23 because Git and CI already covered the checks. The approved intent still requires running that retired command, so implementation stopped for replanning.
- 2026-10-10 resolution: The human chose to close this repair as superseded. No gate was restored and no fresh gate evidence was generated.

##### Code Map

- `_bmad-output/initiative-agents/archive-v6/spec-5-3-govern-provider-models-and-pricing-through-live-operations.md` already has `## Dev Agent Record`, a managed Release-test evidence block dated 2026-09-08, and `### File List` naming both repair artifacts.
- `tools/check-story-review-readiness.py` was deleted in commit `2e3fd00ccc07f88e00824e5dfbca059e452af6a0`; the same commit removed the code-review override and gate tests.
- `eng/verify-story-5.3.ps1` still exists as the Story 5.3 verifier, but it is distinct from the retired readiness gate.

### spec-5-3-govern-provider-models-and-pricing-through-live-operations

Original record: _bmad-output/initiative-agents/archive-v6/spec-5-3-govern-provider-models-and-pricing-through-live-operations.md.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

##### Intent

**Problem:** Provider catalog create, update, enable, disable, and inspection still hit deferred or unavailable seams, and catalog records have no versioned pricing. Administrators cannot persist safe capability and pricing truth through EventStore or see the same current projection on the API, client, and Provider catalog UI.

**Approach:** Bind the existing `ProviderCatalog` aggregate and public catalog surface to a live DomainService/EventStore command-query-projection path; add administrator-supplied versioned pricing units and currency; publish one authoritative catalog read model with CapabilityVersion, projection version, and freshness; and prove replay, eligibility, authorization, and secret non-disclosure with persisted end-state evidence. Do not invoke a Provider or claim adapter availability.

##### Boundaries & Constraints

**Always:** Treat `_bmad-output/initiative-agents/archive-v6/epics.md` Story 5.3 as executable authority. Authorize provider-catalog administration (`actor:agentsProviderAdmin`, trusted-extension style from Story 5.2) before mutation or lookup-dependent disclosure. Keep aggregate handlers pure; impure work stays in application adapters. Persist only through Hexalith.EventStore (`IReadModelStore` + freshness). Reuse `EventStoreAgentCommandDispatcher`, the Agent-setup projection/query/truth-flow, and existing `IProviderCatalogOperations` / `MapProviderCatalog` routes. CapabilityVersion stays monotonic and non-reusable (1 on create, +1 on metadata or pricing updates, unchanged by enable/disable). Disabled, unconfigured, unpriced, invalid-limit, regressed, or unknown entries are not eligible for a new active selection. Public types expose secret reference and configured/not-configured state only. UI uses FrontComposer and Fluent UI V5; writes follow submitted → authoritative-pending → projection-confirmed; Success is never inferred callability.

**Ask First:** If a newly committed EXT-PROVIDER-1 artifact requires reshaping catalog contracts or inventing a generation or prepared-attempt adapter, stop and ask. If pricing must be a live Provider price feed, FX conversion, or SDK price object rather than administrator-supplied versioned units and currency, stop and ask. If catalog-admin HTTP identity must be a new role distinct from the existing `Agents.Administrator` policy already on `/agents/providers`, stop and ask.

**Never:** Do not implement `IAgentGenerationProvider`, prepared-attempt execution, or Provider SDK types. Do not mark EXT-PROVIDER-1 Committed or Available, and do not claim production enablement. Do not bind live Agent provider-selection writes, Party or approver readiness, launch-readiness, host topology, or activation (Stories 5.4–5.7). Do not treat host configuration, lifecycle active, or optimistic UI as catalog truth or callability. Do not disclose another tenant's existence, catalog rows, counts, diagnostics, secret values, or configuration references in browser or accessible output. Do not leave Deferred or Unavailable as the production catalog path when EventStore is configured.

##### I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Authorized catalog command | Valid create, update, enable, or disable with capability, versioned pricing, and secret reference | Persist ProviderCatalog events; replay reconstructs identical state; return structured accepted identity (provider/model, message/correlation, Submitted) | Typed validation or conflict; no partial mutation or infrastructure leak |
| Catalog query and UI | Accepted events projected | Same safe capability, pricing, enablement, configured-state, CapabilityVersion, projection version, and freshness; writes show submitted / authoritative-pending / projection-confirmed; ineligible rows are not selectable | Never infer callability or Provider readiness triples |
| Duplicate, stale, invalid, or regressed | Duplicate command, stale revision, invalid or missing pricing or limits, reused or decreased CapabilityVersion, or replayed projection | Exact duplicates are idempotent; others fail closed with a typed outcome; persisted read-model end state stays deterministic | Do not overwrite prior state or accept optimistic success |
| Unauthorized, cross-tenant, or secret | Missing catalog-admin authority, other tenant, or poison secret value | Deny before mutation, disclosure, or secret resolution; selection via `IProviderCatalogReader` is Unauthorized or ineligible | No target existence, rows, counts, diagnostics, secret values, or SDK types in any captured artifact |

</frozen-after-approval>

##### Code Map

- `_bmad-output/initiative-agents/archive-v6/epics.md:1262-1309` -- authoritative Story 5.3 ACs and evidence manifest. EXT-PROVIDER-1 Uncommitted does not authorize inventing an adapter.
- `src/Hexalith.Agents/ProviderCatalog/{ProviderCatalogAggregate,ProviderCatalogState,ProviderModelEntryState,ProviderCatalogInspection}.cs` -- pure handlers and replay; `[EventStoreDomain("provider-catalog")]`; `actor:agentsProviderAdmin`; CapabilityVersion already 1 then +1; add pricing; tighten `IsSelectableForNewActiveUse` beyond enabled-only (`ProviderCatalogInspection.cs:97`).
- `src/Hexalith.Agents.Contracts/ProviderCatalog/Commands/{Create,Update,Enable,Disable}ProviderModelEntry.cs` -- public writes exist; Create/Update lack pricing (`CreateProviderModelEntry.cs:18-28`).
- `src/Hexalith.Agents.Contracts/ProviderCatalog/Events/` + `ProviderCatalogEntryView.cs:29-42` -- events and view lack pricing, projection version, and freshness; keep `ConfigurationReferenceId` as the only secret-adjacent field.
- `src/Hexalith.Agents.Contracts/ProviderCatalog/Queries/{ListProviderCatalogEntriesQuery,GetProviderCatalogEntryQuery}.cs` -- contracts exist; no handlers.
- `src/Hexalith.Agents.Server/Application/Agents/ProviderSelectionVerdict.cs:36-55` -- add unpriced, regressed, and unknown eligibility; keep fail-closed precedence.
- `src/Hexalith.Agents.Server/Ports/{IProviderCatalogReader,DeferredProviderCatalogReader}.cs` + `Program.cs:59` -- replace the deferred throw with a live projected reader when EventStore is configured.
- `src/Hexalith.Agents.Server/Application/Agents/AgentProviderSelectionOrchestrator.cs` -- consume the live reader and prove cross-tenant selection is denied; do not add a public `SelectProviderModel` write.
- Reuse: `EventStoreAgentCommandDispatcher.cs`; `AgentAdministrationOrchestrator.cs` (trusted-extension template); `AgentSetupProjectionHandler.cs` / `Fold` / `ViewFactory` / `QueryHandlerBase`; `EventStoreAgentAdministrationOperations.cs`; `AgentSetupServiceCollectionExtensions.cs:46-66`; `AgentsOperationEndpoints.MapProviderCatalog:34-49`; `AgentCommandAcceptance.cs` as the catalog-acceptance analogue.
- `src/Hexalith.Agents.Client/{IProviderCatalogOperations,UnavailableOperations,AgentsClient}.cs` -- `WithAdministration` still leaves catalog Unavailable (`AgentsClient.cs:69-76`); add live operations and `WithProviderCatalog`.
- `src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor` + `IProviderCatalogGateway` -- read-only grid today; add writes and truth flow; never render `ConfigurationReferenceId` or secrets; FrontComposer and Fluent UI V5 only.
- Read-only reuse: `references/Hexalith.Parties/.../PartyDetailSdkProjectionHandler.cs`; `references/Hexalith.EventStore/.../IReadModelStore.cs`; `IReadModelFreshness.cs`.
- Tests to extend or add: existing `ProviderCatalog*Tests`; clone `EventStoreAgentAdministrationOperationsTests`, `AgentSetupProjectionTests`, `AgentSetupQueryHandlerTests`, `AgentSetupCompositionTests`; add EventStore integration, query, authorization, version-regression, and secret-leak suites; `eng/verify-story-5.3.ps1` cloned from `eng/verify-story-5.2.ps1`.

##### Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Agents/` + `src/Hexalith.Agents.Contracts/ProviderCatalog/` -- add versioned pricing units and currency to commands, events, state, and views; reject invalid or missing pricing and CapabilityVersion regression; eligibility includes configured, text-generation, limits, and pricing; add projection version and freshness on catalog reads.
- [x] `src/Hexalith.Agents.Server/` -- add catalog orchestrator, projection handler/fold/view factory/read model, query handlers, live `IProviderCatalogReader`, live operations, and composition gated on `Agents:EventStore:BaseUrl`; reuse the existing dispatcher; keep generation and selection-write deferred.
- [x] `src/Hexalith.Agents.Client/` + `AgentsOperationEndpoints` -- bind live `IProviderCatalogOperations`; return structured accepted identities; keep EventStore and SDK types off the public surface.
- [x] `src/Hexalith.Agents.UI/` -- bind a live gateway; support create, update, enable, and disable with submitted / pending / confirmed; render a safe grid (capability, pricing, enablement, configured-state, CapabilityVersion, freshness); keep EN/FR parity; keep secrets and configuration references out of markup and accessible names.
- [x] `test/` + `eng/verify-story-5.3.ps1` -- add aggregate/replay, live EventStore command-query-projection, duplicate/conflict/regression, cross-tenant auth and no-disclosure including selection-denied, UI truth-flow, and poison-secret sweep tests; assert persisted read-model end state; prove live catalog seams in DI composition.

**Acceptance Criteria:**
- Given an authorized catalog administrator and valid capability and pricing metadata, when create, update, enable, or disable is accepted, then EventStore persists the catalog events with CapabilityVersion and a secret reference only, replay matches, and the response is a structured accepted identity.
- Given accepted catalog events, when the API, client, and `/agents/providers` load, then they expose the same safe projection (capability, pricing, enablement, configured-state, versions, freshness) and ineligible entries cannot be newly selected.
- Given duplicate, stale, invalid-pricing, invalid-limit, or regressed-version input, when focused tests run, then duplicates are idempotent, failures are typed, and the persisted read model is unchanged except for exact duplicates.
- Given unauthorized, cross-tenant, or poison-secret input, when commands, queries, selection reads, logs, or UI markup are inspected, then the operation fails before mutation or secret resolution and no secret value or other-tenant existence is present.

##### Spec Change Log

- 2026-09-10: Product ruled that Story 5.3 executed no `EXT-PROVIDER-1` seam. Substituted or deferred generation-provider ports did not constitute execution of a live external Provider adapter; Branch B is recorded in the external dependency register without changing the dependency's `Uncommitted` status.

##### Design Notes

Sprint-status slug `5-3-bind-eventstore-operations-and-setup-read-models` is archived Agent-setup numbering; numeric Story 5.3 in `epics.md` is authority. EXT-PROVIDER-1 stays Uncommitted: this story publishes catalog truth only and must not invent or invoke the generation adapter. Pricing is administrator-supplied catalog truth, not a Provider SDK quote. Mirror Agent-setup freshness (`IReadModelFreshness`) rather than inventing catalog-only metadata.

##### Verification

**Commands:**
- `pwsh ./eng/verify-story-5.3.ps1` -- expected: exit 0; focused catalog suites plus composition DI prove the live seams.

**Manual checks (if no CLI):**
- After an authorized catalog create, API, client, and `/agents/providers` show identical projection-confirmed safe state; the secret reference is absent from the grid; Success is not shown as callable.

##### Suggested Review Order

**Live command path**

- EventStore BaseUrl swaps deferred catalog ops and the projected reader.
  [`AgentSetupServiceCollectionExtensions.cs:66`](../../../../../src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs#L66)

- Trusted `actor:agentsProviderAdmin` is stripped then repopulated before dispatch.
  [`ProviderCatalogAdministrationOrchestrator.cs:24`](../../../../../src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogAdministrationOrchestrator.cs#L24)

- Public writes return provider/model identity at Submitted only.
  [`EventStoreProviderCatalogOperations.cs:180`](../../../../../src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs#L180)

**Pricing and eligibility**

- Administrator-supplied versioned pricing is the catalog truth type.
  [`ProviderModelPricing.cs:14`](../../../../../src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderModelPricing.cs#L14)

- Metadata and pricing updates bump CapabilityVersion; enable/disable do not.
  [`ProviderCatalogAggregate.cs:187`](../../../../../src/Hexalith.Agents/ProviderCatalog/ProviderCatalogAggregate.cs#L187)

- Selectable means enabled, configured, text-gen, limits, and valid pricing.
  [`ProviderCatalogInspection.cs:85`](../../../../../src/Hexalith.Agents/ProviderCatalog/ProviderCatalogInspection.cs#L85)

- Selection verdicts add Unpriced/Regressed with the same ISO-3 currency rule.
  [`ProviderSelectionVerdict.cs:59`](../../../../../src/Hexalith.Agents.Server/Application/Agents/ProviderSelectionVerdict.cs#L59)

**Projection and queries**

- Checkpointed catalog projection owns the durable read-model slot.
  [`ProviderCatalogProjectionHandler.cs:18`](../../../../../src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionHandler.cs#L18)

- Empty or corrupt payloads do not advance the fold checkpoint.
  [`ProviderCatalogProjectionFold.cs:90`](../../../../../src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionFold.cs#L90)

- Create catch-up treats a missing entry plus expected version as pending.
  [`ProviderCatalogViewFactory.cs:88`](../../../../../src/Hexalith.Agents.Server/Projections/ProviderCatalogViewFactory.cs#L88)

- Query auth runs before the store; store faults return structured Unavailable.
  [`ProviderCatalogQueryHandlerBase.cs:58`](../../../../../src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs#L58)

**Authorization**

- Unauthorized or cross-tenant selection never addresses the other tenant store.
  [`ProjectedProviderCatalogReader.cs:45`](../../../../../src/Hexalith.Agents.Server/Ports/ProjectedProviderCatalogReader.cs#L45)

**Public client and UI**

- Client composition can bind live catalog operations independently of setup.
  [`AgentsClient.cs:85`](../../../../../src/Hexalith.Agents.Client/AgentsClient.cs#L85)

- Catalog writes poll submitted → pending → confirmed; lifecycle waits on Status.
  [`ProviderCatalog.razor:473`](../../../../../src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor#L473)

- Configuration reference stays write-only and is never rendered on the grid.
  [`ProviderCatalog.razor:108`](../../../../../src/Hexalith.Agents.UI/Components/Pages/ProviderCatalog.razor#L108)

**Verification**

- Story verifier gates focused suites, owning projects, and live-seam anchors.
  [`verify-story-5.3.ps1:33`](../../../../../eng/verify-story-5.3.ps1#L33)

##### Dev Agent Record

<!-- dev-agent-test-evidence:start -->
###### Latest Release Test Evidence

Run (UTC): 2026-09-08T15:32:15Z

| Test project | Total | Passed | Failed | Skipped | Pending | Other |
|---|---:|---:|---:|---:|---:|---:|
| Hexalith.Agents.Client.Tests | 6 | 6 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Contracts.Tests | 327 | 327 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Server.Tests | 458 | 458 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Tests | 739 | 739 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.UI.Tests | 1039 | 1039 | 0 | 0 | 0 | 0 |
| **Total** | 2569 | 2569 | 0 | 0 | 0 | 0 |

Result: PASS
<!-- dev-agent-test-evidence:end -->

###### File List

- `_bmad-output/initiative-agents/archive-v6/spec-5-3-fix-review-readiness-gate.md`
- `_bmad-output/initiative-agents/archive-v6/spec-5-3-govern-provider-models-and-pricing-through-live-operations.md`
