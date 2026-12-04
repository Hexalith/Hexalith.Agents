# Story 5.4 dependency recheck

Checked 2026-09-27 during `bmad-build 5.4`. Full Story 5.4 remains in planning: no accepted external target or executable compatibility command was found. This report records observations, not owner acceptance or live readiness evidence.

## Inspected revisions

| Repository | Full HEAD |
| --- | --- |
| Agents | `ce129c60cc0b5d02764506c8d168cfa2f261015a` |
| Tenants reference | `49ca5b46c6cab066b5a939a5551a27aa8db1e541` |
| Parties reference | `c069af07af5f1e42bdfa1287705d943b8b4cadf7` |
| Conversations reference | `30fffc2cd427e837c719b87cb33475e34a6fc8de` |
| EventStore reference | `68492519b868899e6ab6bf64931f19f0cb1ca6a7` |
| Builds reference | `0610f7837221c9859e280f06f333d7452a40f5b1` |
| Sibling Platform | `98db8cf9fd6058c17e36d45b1935ec5301a68e00` |

Agents started clean on `main`. The sibling Platform worktree contains pre-existing edits and is not an immutable acceptance target; it was inspected read-only.

## Owner requests

Read through `gh issue view --json title,state,url,body,comments`; each issue is open with an empty comments collection:

| Dependency | Request | Missing acceptance |
| --- | --- | --- |
| `EXT-CONV-AI-1` | [Conversations #4](https://github.com/Hexalith/Hexalith.Conversations/issues/4) | Complete six-seam target, date, final typed public contract and live verification command |
| `EXT-PARTIES-1` | [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54) | Product/maintainer Branch A or B decision plus complete identity and current/historical human-binding target, date and live command |
| `EXT-SECRETS-1` | [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) | Owning repository, full custody target/date/command and numeric signing/replay profile |
| `EXT-HOST-1` | [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2) | Complete host target/date/command, replicated security spool and restricted replay/recorder capabilities |

The authoritative [dependency register](../../../external-dependency-register.md) still marks all four `Uncommitted`, with target, date and command `TBD`. Local implementation, a partial test, or a newer submodule revision cannot establish acceptance. No messages were sent to owners.

## Code evidence

- **Tenants:** `references/Hexalith.Tenants/src/Hexalith.Tenants.Client/Projections/TenantLocalState.cs` and `TenantProjectionEventMetadata.cs` supply status, membership and sequence metadata. `Handlers/TenantProjectionEventHandler.cs` does not prove contiguous delivery: it accepts sequence jumps and equal-sequence events. Agents still binds `DeferredTenantAccessReader` in `src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs`.
- **Parties:** `references/Hexalith.Parties/src/Hexalith.Parties.Contracts/Models/PartyDetail.cs` supplies type/liveness and nullable freshness; no stable authenticated human actor ID, binding version/interval or historical binding query was found. `ValueObjects/PartyType.cs` has only Unknown, Person and Organization. Existing-state `CreateParty` handling in `src/Hexalith.Parties/Domain/PartyAggregate.cs` returns no-op before divergent-request validation. Agents' `PartiesAgentPartyDirectory` relies on ambient tenant scope, does not verify the returned ID, and accepts absent freshness.
- **Conversations:** `IConversationClient.GetConversationAsync`, `ConversationDetailsV1.Participants` and `ParticipantRole.Facilitator` are reusable public primitives. `ConversationDetailResult.Hidden` does not distinguish `ConversationDeleted` from `PrincipalRemovedFromConversation`; the complete six-seam contract is absent.
- **Approvers:** Agents binds `DeferredApproverPolicyResolver`; its result lacks an exact current human binding/evidence basis. `AgentAggregate` still accepts Caller, `ApproverPolicy.razor` still offers it, and current domain/UI tests assert that behavior. Local retirement can preserve the wire enum while rejecting new writes and removing the choice, without calling an external seam.
- **Ingress:** `HttpAgentAdministrationContextProvider` trusts JWT roles; `AgentSetupQueryHandlerBase` accepts `query.IsGlobalAdmin`. `AgentsTrustedCommandExtensionPolicy` checks authenticated Dapr identity and allowlisted literal flags, not AD-30 signatures. `EventStoreAgentCommandDispatcher` forwards the supplied envelope with `MessageId` as idempotency key and no separate nonce admission.
- **EventStore:** `ITrustedCommandExtensionPolicy`, `IIdempotencyIntentAdapter`, `IIdempotencyAdmissionCoordinator` and `CanonicalIdempotencyIntentEncoder` are existing integration seams. The business-idempotency encoder has its own format; it is not the AD-29/30 signing format. No replay ledger or security observation/spool implementation was found in Agents, EventStore or Builds source.
- **Platform:** `../platform/docs/ext-host-1-agents-composition.md` describes the historical scaffold. `../platform/eng/verify-agents-host.sh` builds that scaffold and explicitly defers live Agents composition. It cannot establish the expanded host/secrets contracts.

## Planning disposition and verification

The full draft retains its frozen intent and remains `draft`; sprint status remains `backlog`. The unresolved choice is to retain this complete scope until owner acceptance, or explicitly narrow to local Caller-policy retirement and its regression tests. Narrowing would not select Branch B, close the four dependencies, or complete live readiness.

`eng/verify-story-5.4.ps1` does not exist yet. No source code changed, builds/tests were not run, and no external seam was executed. Implementation still needs persisted-state replay/denial recovery, restricted-capability ACL, cross-tenant non-disclosure and live dependency evidence after the applicable gates are satisfied. Prior Story 5.3 test results are continuity context only.

## Full-scope owner implementation follow-through — 2026-09-27

The user has resolved the scope choice above: preserve **all** of Story 5.4. The [owner implementation proposal](../../../spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md) replaces the proposed narrowing option with concrete work: Parties identity-by-id, tenant isolation, divergent-retry conflicts and durable current/historical human binding first; then the complete six Conversations seams, full custody profile and complete Platform composition including v21/v23.

Branch B was recommended from the current Organization provisioning code and selected by the user as the implementation path on 2026-09-27; formal Product/Parties acceptance remains pending. The proposal's [evidence and acceptance handoff](../../../spec-story-5-4-dependency-unblock/evidence-and-acceptance.md) records the newer inspected reference/owner revisions, existing in-memory identity-binding work and EventStore crypto core without treating them as delivered contracts or live evidence. Read-only owner issue checks still found four open issues with no comments.

The original inspection above remains historical evidence. The story is still draft/backlog; all four complete records remain Uncommitted with no accepted target/date/command. The register now records the Branch B implementation direction; its commitment fields and all original entry/execution gates are unchanged. No owner messages were posted and no external seam was executed.

## Current reference and owner recheck — 2026-10-03

Rechecked during `bmad-build 5.4` after the root reference update. Agents started clean on `main`. The full-scope and Branch B choices remain settled; this recheck does not request narrowing or another identity-branch decision.

### Inspected immutable source positions

| Checkout | Full HEAD |
| --- | --- |
| Agents | `88105d4178d3827c7a5488e9008f358cb7b8db15` |
| Tenants reference | `bfc10cb62dff6784c4b4bcabadfd537ef74fd77a` |
| Parties reference | `937cb2a343aaa74963db9bb867a2c3a01ff48677` |
| Conversations reference | `35121cab6bfc963fb2a8d411a51800f6ef5a2a70` |
| EventStore reference | `2c58ffda41759e895ace4b9625c9bd931a217672` |
| Builds reference | `c16249a6a0c88b903e14c7f6612632e2c70d4e94` |
| Sibling Platform | `c3c473a4aa8da421896e4795fcdb0f4d2771a0be` |

Each identifier was obtained directly with `git rev-parse HEAD`. They identify inspected source, not accepted dependency targets. Sibling Platform and references were read-only; no fetch, submodule update or nested initialization occurred.

### Owner acceptance and entry gates

Fresh `gh issue view --json number,title,state,url,body,comments` reads found [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54), [Conversations #4](https://github.com/Hexalith/Hexalith.Conversations/issues/4), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2) all OPEN with empty comments. None supplies owner acceptance, an immutable complete target, integration date or executable command.

| Record | Current disposition | Missing input beyond target/date/command |
| --- | --- | --- |
| EXT-PARTIES-1 | Uncommitted | Product/Parties acceptance of Branch B, final tenant-scoped provisioning and authoritative current/historical human-binding contract |
| EXT-CONV-AI-1 | Uncommitted | Final complete six-seam contract and live component verification |
| EXT-SECRETS-1 | Uncommitted | Custody repository, independent trust authorities, numeric signing/recovery/retention profile and full custody contract |
| EXT-HOST-1 | Uncommitted | Complete host/protection/migration composition, replicated spool durability, restricted replay/recorder credentials and full v21/v23 contract |

The [register](../../../external-dependency-register.md#authority-and-entry-gate) requires complete Committed/Available records before ready-for-dev. Available and passing evidence for the exact installed target are required before consumer seam execution; only an accepted owner's exact compatibility command can qualify a Committed seam. New source primitives and local tests cannot establish either gate.

### Updated code findings

- **Tenants:** `TenantProjectionEventHandler.ApplyAsync` still ignores only lower sequences and accepts jumps/equal conflicts. `TenantLocalState.LastEvent` is not a contiguous checkpoint/high-water proof. `AddHexalithTenants` defaults to an in-memory consumer store and does not register a global-administrator consumer. Public global-administrator set/remove events and the `system/global-administrators` identity are reusable; do not depend on Tenants Server's internal singleton projection as authority.
- **Parties:** Identity/provisioning/binding domain and public contracts remain unchanged from the prior inspected reference. `PartyDetail` still mixes PII with nullable freshness and lacks stable actor/version/interval/history. Create on any existing state returns no-op before divergent intent validation. UI identity binding still defaults to in-memory storage. Branch B preserves the existing Organization identity, but this is not the complete authoritative contract.
- **Conversations:** Domain, Server, Client and Contracts have no six-seam completion changes from the prior inspected reference. `IConversationClient` supplies general get/append and `ParticipantRole.Facilitator` remains reusable. Public restricted membership/removal, accepted trace/provenance, typed MessageId/existence/deletion/removal results, authoritative denominator and atomic durable approved-deletion delivery remain absent. Hidden detail still collapses access outcomes.
- **Agents authority:** `HttpAgentAdministrationContextProvider` trusts JWT roles; setup and audit query bases trust global-admin flags. Composition still binds deferred authority/Party/approver readers. `AgentInteractionGateOrchestrator` performs downstream reads after tenant denial. `IApproverPolicyResolver` has no acting actor/binding/Conversation/exclusion context; `ApproverPolicyVerdict` does not prove returned source correspondence and unknown outcomes can pass. These require fresh authority admission before protected reads/effects and exact stable-human approver evidence.
- **Caller:** Aggregate configuration and UI still accept/offer Caller, with existing tests affirming it. Retirement remains a prerequisite inside full 5.4: preserve enum deserialization and historical event folds, reject new writes and legacy runtime eligibility, remove configuration choices, update shared fixtures and focused domain/UI tests. This alone cannot complete the story.
- **EventStore:** `ITrustedCommandExtensionPolicy`, `IIdempotencyIntentAdapter`, `IIdempotencyAdmissionCoordinator` and `IAggregateActor` provide extension/admission/fenced-read primitives. New `DaprSecretIdempotencyDigestKeyProvider`, `IIdempotencyDigestKeyProvider` and `IdempotencyDigestKeyRing` support active/retained business-idempotency keys and production secret-source validation. `CanonicalIdempotencyIntentEncoder` has its own framing; these do not supply AD-29/30 trusted-envelope custody, issuer-wide nonce replay or security-denial durability. Payload-protection core/interface remain reusable, while default DI still registers `NoOpEventPayloadProtectionService`.
- **Platform/Builds:** No trusted-envelope profile, replay registrar, replicated security spool/worker or exact-stream/event capability implementation was found. `../platform/apphost.cs` still defers Agents DomainService/UI to 5.6, and its host verifier only builds the historical scaffold. New Platform planning assigns Agents enrollment to post-MVP Epic 12; that is not a delivery commitment. Builds' per-run development signing helpers do not establish production custody.

### Planning result and validation limits

Refreshed the Story 5.4 draft Code Map and epic context. Preserve the frozen intent, original acceptance criteria, Branch B implementation direction, Story 5.3 behavior, dependency commitment fields and sprint backlog status. No source implementation, owner message, migration, deployment, build/test, compatibility command or consumer seam execution occurred. `eng/verify-story-5.4.ps1` remains unimplemented.

Required next evidence is the complete owner acceptance packet, not another approval of full scope or Branch B. The existing [owner implementation plan](../../../spec-story-5-4-dependency-unblock/owner-implementation-plan.md) remains the handoff for delivering missing contracts. Full 5.4 cannot become ready-for-dev from these static findings.

## Post-reference-update gate recheck — 2026-10-03

Rechecked after the two latest Agents reference-update commits during `bmad-build 5.4`. Agents began clean on `main`. Independent read-only investigations covered authority/identity, all six Conversations seams, and custody/host composition. Full scope and Branch B remain settled. No owner messages, Git mutations, builds/tests, compatibility commands or consumer seams were executed.

### Inspected source positions

| Checkout | Full HEAD |
| --- | --- |
| Agents | `1b101eb0adca6387b66ec4b456e204f26e38a9c8` |
| Parties reference and sibling owner | `5388884eec84b16545fdc008b2fc04547b0ed5b6` |
| Tenants reference and sibling owner | `a46c127c8be1d8d6ecccdf0d710e25befa644cc6` |
| Conversations reference | `f415298801097caa5f745e6976d67a79e4e2aab4` |
| Sibling Conversations owner | `932548e2f222dce546f8f777b8827af5b43be417` |
| EventStore reference | `b51978dd1d2a3721ad239db2623e1560377c7583` |
| Builds reference | `688eec9a4333245cc0ff7772115c769094471863` |
| Platform reference | `c3c473a4aa8da421896e4795fcdb0f4d2771a0be` |
| Sibling Platform owner | `909321c40e36074d345b707b942c74a7c8f5c075` |

These identifiers came directly from Git and locate inspected source only. Sibling Parties and Platform contain existing uncommitted implementation, preserved read-only; their working-tree contents are not covered by their HEAD identifiers or installed in Agents' clean references.

### New implementation evidence and remaining gaps

- **Parties:** The reference adds a [draft Branch B identity specification](../../../../../references/Hexalith.Parties/_bmad-output/implementation-artifacts/spec-ext-parties-1-branch-b-authoritative-identity.md), without committed source contracts. The [sibling owner spec](../../../../../../parties/_bmad-output/implementation-artifacts/spec-ext-parties-1-branch-b-authoritative-identity.md) is in-progress and records design approval for Platform actor authority, trusted identity-service binding writes and finite Parties attribution history. Its uncommitted `IPartiesIdentityClient`, `PartyIdentityEvidence`, `HumanActorBindingEvidence`, `PartyIdentityAuthority` and authoritative source/query folds address explicit tenant scope, immutable provisioning, source correspondence and historical intervals. This is owner implementation progress, not formal acceptance of the complete dependency target. The [owner implementation notes](../../../../../../parties/_bmad-output/implementation-artifacts/ext-parties-1-implementation-notes.md) still identify pending production retention settings, no production `IIdentityHistoryCustody`, missing irreversible cleanup/restore guarantees and no purpose-scoped retained-history source/checkpoint after profile erasure. The [proposed verifier](../../../../../../parties/eng/verify-ext-parties-1.ps1) explicitly exits 1 in Live mode even with every input supplied because production custody/history and authenticated persisted P-01–P-10/restart/restore/failure-injection lanes are missing. Final typed outcomes also need reconciliation with the register. No verifier was run here.
- **Tenants:** New correction UI/state/tests do not change the authority seam. `TenantProjectionEventHandler` still accepts equal and jumping sequences, has no global-administrator event consumer and retains nullable last-event metadata rather than contiguous/high-water proof. Reuse exact `TenantIdentity` source addresses; current membership and global-administrator revocation still need authoritative admission.
- **Conversations:** Neither reference nor newer sibling has any `src/` change since the previous recheck. Existing `MessageId`, idempotency and Facilitator primitives remain reusable. Restricted membership/read/removal, accepted trace/provenance, typed message/existence/deletion/removal results, authoritative denominator and durable approved-deletion delivery remain incomplete. A generic `Hidden` detail result still collapses access outcomes.
- **EventStore/Platform:** New operation-bound RSA-PSS identity admission and stable actor registry are reusable through `IdentityAdmissionProof`, `IdentityAdmissionSigner` and `IdentityActorRegistryActor`; sibling Platform adds purpose-separated identity configuration. These do not implement AD-29/30 envelope HMAC custody, the numeric signing/recovery/retention profile, issuer-wide nonce replay or independent decision-approval authority. No replicated denial spool, restricted exact-stream replay/recorder credentials or complete v21/v23 host/protection protocol was found. Both Platform host verifiers still defer live Agents composition to Story 5.6. Builds changes add no relevant custody/host contract.
- **Agents:** Source/test/verifier files are unchanged from the previous inspected root revision. JWT/global-admin flags, deferred authority/approver bindings, unchecked Party scope/freshness, Caller acceptance, post-denial downstream reads and unsigned trusted extensions remain implementation work. Preserve Story 5.3 catalog/enablement and exact command outcomes.

### Owner evidence and disposition

Fresh authenticated `gh issue view --json number,title,state,url,body,comments` reads found [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54), [Conversations #4](https://github.com/Hexalith/Hexalith.Conversations/issues/4), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2) OPEN with empty comments. No complete accepted target/date/command packet was found in those requests or inspected owner artifacts. Parties design approval is recorded as progress without filling the register's commitment fields.

All four complete records remain `Uncommitted`. The register requires accepted complete commitments before `ready-for-dev`; Available and passing exact-target compatibility evidence remain prerequisites to consumer execution. Preserve frozen intent, original acceptance criteria, full scope, Branch B, draft/backlog and every dependency commitment field. Updated only this report and the draft's questions, Code Map and planning notes. `eng/verify-story-5.4.ps1` remains absent; no live readiness or story completion is claimed.

## Owner and contract gate recheck — 2026-10-04

Rechecked during `bmad-build 5.4`. Agents began clean on `main`, one commit ahead of its tracked remote. Three independent read-only investigations covered identity/authority, Conversations, and custody/hosting. Full scope and Branch B remain settled.

### Inspected source positions

| Checkout | Full HEAD |
| --- | --- |
| Agents | `844c86173435504cad7d20ed9a4c0e53fc586aca` |
| Parties reference and sibling owner | `5388884eec84b16545fdc008b2fc04547b0ed5b6` |
| Tenants reference | `a46c127c8be1d8d6ecccdf0d710e25befa644cc6` |
| Sibling Tenants owner | `29e92cdae986ab990ca640fdeb690b46f705deab` |
| Conversations reference | `f415298801097caa5f745e6976d67a79e4e2aab4` |
| Sibling Conversations owner | `d68378fff8aefa58a6158c50d798e7e0f7d80cb4` |
| EventStore reference | `b51978dd1d2a3721ad239db2623e1560377c7583` |
| Builds reference | `688eec9a4333245cc0ff7772115c769094471863` |
| Platform reference | `c3c473a4aa8da421896e4795fcdb0f4d2771a0be` |
| Sibling Platform owner | `909321c40e36074d345b707b942c74a7c8f5c075` |

Each identifier was obtained directly with `git rev-parse HEAD` in the owning checkout. Parties and Platform siblings contain pre-existing uncommitted work; sibling Tenants reports a dirty nested EventStore reference. Those changes were preserved read-only and are not described by the owning HEAD. No submodule was initialized, updated or deinitialized.

### Current evidence and unresolved commitments

- **Parties:** Installed source still lacks the complete identity/history contract. Sibling `IPartiesIdentityClient`, `PartyIdentityEvidence`, `HumanActorBindingEvidence`, `PartyIdentityAuthority` and `PartyIdentityQueryService` remain uncommitted implementation proposals. The owner notes still require production retention settings, production custody, purpose-scoped retained-history source/checkpoint after profile erasure, and cleanup/restore guarantees. `../parties/eng/verify-ext-parties-1.ps1` still unconditionally exits 1 in Live mode because authenticated persisted P-01–P-10/restart/restore/failure-injection lanes and production custody/history are missing; it was inspected, not executed. Final typed outcomes and complete Branch B acceptance remain pending.
- **Tenants:** The newer sibling revision adds audit/command tests, with no Client authority-contract change. `TenantProjectionEventHandler` still accepts equal/jumping sequences and supplies neither contiguous/current-head proof nor a global-administrator consumer. `TenantIdentity.ForGlobalAdministrators()` supplies the reusable exact source address.
- **Conversations:** The newer sibling revision has no `src/` change since `932548e2f222dce546f8f777b8827af5b43be417`. General get/append, deterministic MessageId/idempotency and Facilitator vocabulary remain reusable. Restricted membership/state/removal, accepted posting trace/provenance and typed MessageId lookup, authoritative denominator, Agents Service Principal content/access reads, and durable approved-deletion publication/checkpoint/retry/acknowledgement/quarantine remain incomplete. `ConversationDetailResult.Hidden` still collapses deletion/removal into Forbidden.
- **Custody/host:** Reference and sibling HEADs are unchanged from the previous recheck. Identity admission, digest-key and protection primitives do not implement the complete AD-29/30 custody profile, issuer replay, replicated denial spool, private exact-target capabilities or v21/v23 composition. Both host verifiers still defer live Agents composition to Story 5.6.
- **Agents:** `git diff 1b101eb0adca6387b66ec4b456e204f26e38a9c8 HEAD -- src test eng references _bmad-output/initiative-agents/external-dependency-register.md` is empty. Existing authority, Party, approver, Caller, unsigned-extension and downstream-after-denial findings remain. The draft Code Map now explicitly includes the approver port/verdict and setup/audit query bypasses; preserve Story 5.3 outcomes.

Fresh authenticated `gh issue view --json number,title,state,url,body,comments` reads found [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54), [Conversations #4](https://github.com/Hexalith/Hexalith.Conversations/issues/4), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2) all OPEN with empty comments. No complete owner-accepted contract, immutable target, integration date or executable compatibility command was found.

### Disposition and validation

All four complete records remain `Uncommitted`. Required next input is links to their complete owner acceptance packets, as detailed in the [handoff](../../../spec-story-5-4-dependency-unblock/evidence-and-acceptance.md#per-owner-acceptance-packet). This is missing delivery evidence; another approval of full scope or Branch B cannot supply it. The register's ready-for-dev and Available/exact-target execution gates remain unchanged.

Updated only this recheck and the draft's open question, Code Map and planning notes. Preserve frozen intent, original acceptance criteria, full scope, Branch B and draft/backlog. Verification is limited to preservation, document references and whitespace; no source implementation, build/test, owner message, Git mutation, deployment, compatibility command or consumer seam execution occurred. `eng/verify-story-5.4.ps1` remains absent and no live readiness or story completion is claimed.

**Subsequent specification approval — 2026-10-04:** The user replied "I accept". Recorded approval in the spec frontmatter and notes; no further specification approval is required. The response supplies no immutable owner target, integration date or executable verification command and does not waive the register's entry/execution gates. All four records remain Uncommitted; draft/backlog and the approved frozen intent/acceptance criteria are preserved. This approval update changes documentation only.

## Owner and contract gate recheck — 2026-10-06

Resumed `bmad-build 5.4` from the accepted specification. The initial two documentation edits were committed externally before the VCS gate was evaluated; Agents was then clean on `main`, two commits ahead of its tracked remote. Those commits and all sibling work were preserved. Full scope, Branch B and the 2026-10-04 specification approval remain settled.

### Inspected source positions

| Checkout | Full HEAD |
| --- | --- |
| Agents | `b252fcfde51bd04317ce5843a0a42bfe4dce5170` |
| Parties reference | `5388884eec84b16545fdc008b2fc04547b0ed5b6` |
| Sibling Parties owner | `b3794a4dcbe2fff3e9ea5c420a3c4695e2d1a8ca` |
| Tenants reference | `a46c127c8be1d8d6ecccdf0d710e25befa644cc6` |
| Sibling Tenants owner | `f92bf34159c40b6f7fe12eb746565868422dc035` |
| Conversations reference | `f415298801097caa5f745e6976d67a79e4e2aab4` |
| Sibling Conversations owner | `9938aa8aa5cfc082de6be3d28eede22957b14a26` |
| EventStore reference | `b51978dd1d2a3721ad239db2623e1560377c7583` |
| Builds reference | `688eec9a4333245cc0ff7772115c769094471863` |
| Platform reference | `c3c473a4aa8da421896e4795fcdb0f4d2771a0be` |
| Sibling Platform owner | `3d8eaf400582f0698297d393f4330a54709c9a07` |

Every identifier was obtained directly with `git rev-parse HEAD` in the owning checkout. Installed references are clean and unchanged from the prior recheck. Sibling Parties has six pre-existing planning/tracking document edits; sibling Platform has five staged administration-exposure files; sibling Tenants has a modified EventStore gitlink. Their HEADs do not describe those working-tree changes. Sibling Conversations is clean. No reference or sibling was mutated and no submodule operation occurred.

### New implementation evidence and remaining contract gaps

- **Parties:** Identity work previously described as uncommitted is now tracked in the sibling, introduced by `37d87f5a2869b076c651a58714d60f64647848bc`. `src/Hexalith.Parties.Client/Abstractions/IPartiesIdentityClient.cs` exposes per-call tenant provisioning/current/history operations. `src/Hexalith.Parties/Queries/PartyIdentityQueryService.cs` checks admission before source reads, exact scope, current evidence and action-time actor/version with no current-binding fallback. `src/Hexalith.Parties/Domain/PartyAggregate.Identity.cs` and `src/Hexalith.Parties.Contracts/State/PartyState.cs` supply pure binding transitions and folds. The installed reference still lacks these contracts. The owner implementation preserves `PartyType.Organization` while safe evidence uses `PartyIdentityClassification.Agent`; the accepted contract must settle their mapping without treating either type alone as identity proof.
- **Parties live delivery:** `../parties/eng/verify-ext-parties-1.ps1` still unconditionally exits 1 in Live mode. It identifies missing production custody, purpose-scoped retained-history source after profile erasure and authenticated persisted P-01–P-10/restart/restore/failure-injection lanes. `PartyPayloadProtectionService` has an optional history-custody seam, but `PartiesServiceCollectionExtensions` does not register a production provider. Owner notes still leave retention policy/duration/expiry and cleanup/restore guarantees pending. Static source progress and recorded owner unit-test results establish no new live evidence; no verifier was executed here.
- **Platform:** Sibling `src/Hexalith.Platform.Identity/PlatformIdentityServiceCollectionExtensions.cs` and `PlatformActorRegistry.cs` now commit purpose-separated admission signing/verification and a private EventStore actor registry. `src/Hexalith.Platform.EventStoreHost/Program.cs` and `apphost.cs` compose that identity host for the development preview. These are reusable primitives, not the complete AD-29/30 canonical HMAC/custody profile, issuer/nonce replay, replicated denial spool/recovery worker, restricted replay/security capabilities or expanded v21/v23 host contract. Both `eng/verify-agents-host.sh` copies still explicitly defer live Agents composition to Story 5.6; `docs/ext-host-1-agents-composition.md` remains the historical scaffold contract.
- **Conversations/Tenants:** The newer Conversations owner has no `src/` change since the previous inspected owner revision. `IConversationClient` still supplies general get/append and `ConversationDetailResult.Hidden` still collapses deletion/removal into Forbidden; complete six-seam delivery is missing. The Tenants owner's new source changes affect UI; `TenantProjectionEventHandler.ApplyAsync` still accepts equal/jumping sequences, and registration defaults to an in-memory projection store with no global-administrator consumer. Reuse `TenantIdentity.ForGlobalAdministrators()` for the exact authority address, without treating nullable last-event metadata as current contiguous proof.
- **Agents:** Authority/approver readers remain deferred; `HttpAgentAdministrationContextProvider.GetContext()` still derives roles from JWT claims. `PartiesAgentPartyDirectory` still uses ambient tenant scope and nullable freshness, while `ApproverPolicyVerdict` lacks exact actor/binding/source correspondence. Caller remains accepted/offered, setup/audit queries retain global-admin flag bypasses, and `AgentInteractionGateOrchestrator.ExecuteAsync` continues downstream reads after tenant denial. Trusted extensions remain unsigned literals; there is no replay/security-spool implementation or `eng/verify-story-5.4.ps1`. Story 5.3's verified catalog, tenant enablement and command-outcome behavior remain continuity constraints.

### Owner acceptance and disposition

Fresh authenticated `gh issue view --json number,title,state,url,body,comments` reads found [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54), [Conversations #4](https://github.com/Hexalith/Hexalith.Conversations/issues/4), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2) all OPEN with zero comments. Their full bodies remain requests for commitments, not owner acceptance packets. No complete accepted contract, immutable target, integration date or executable compatibility command was found in issues or inspected owner artifacts.

The four complete records remain `Uncommitted` with required fields `TBD`. The [register's entry gate](../../../external-dependency-register.md#authority-and-entry-gate) prevents ready-for-dev until complete commitments are accepted; consumer execution additionally requires `Available` and passing exact-target evidence. The limited Branch-B development provision supplies neither the other three commitments nor readiness for this approved full scope. Required input remains the four [owner acceptance packets](../../../spec-story-5-4-dependency-unblock/evidence-and-acceptance.md#per-owner-acceptance-packet); further spec approval is unnecessary.

Updated only this report and the spec's open question, Code Map and notes. Validation covers unchanged approved frozen intent/acceptance criteria, frontmatter approval, register/sprint gates, local document references and whitespace. No source code, test, dependency pointer or acceptance field changed; no build, test suite, consumer seam, deployment, owner message or compatibility command ran. Story 5.4 remains approved in draft/backlog with implementation blocked by delivery evidence.

## Reviewed prerequisite corrections and current gates — 2026-10-07

Resumed `bmad-build 5.4` under the existing full-story approval and accepted owner-prerequisite implementation. Full scope, Branch B and the accepted 365 fixed days from binding-effective-at remain settled. Three independent read-only investigations rechecked identity/authority, Conversations and custody/hosting. Three further independent reviewers reviewed the separate local correction child.

[Read-only source and issue observations](../../../../implementation-artifacts/tests/identity-completion-2026-10-07/gate-recheck/evidence.json) retain full Git identifiers and the final issue-read timestamp, 2026-10-07T06:36:36 UTC. Agents remained at `44f98b14188640e69991079fb4379cf17c318733`; installed and sibling Parties remained at `b3794a4dcbe2fff3e9ea5c420a3c4695e2d1a8ca`. These identify inspected source, not accepted dependency targets. Retained-history/policy/cancellation/completion corrections remain selected owner working-tree changes beyond that commit.

Concurrent sibling Conversations and Platform commits were preserved. The first comparisons found conformance tooling/planning or administration exposure evidence changes with no Story 5.4 contract-source addition. Platform subsequently reached `9cb2dc13f8e993293810ccbd984772a1e2feb019`, including the earlier local cleanup commit and reference updates. All six selected cleanup source/test hashes match the previous reviewed lifecycle evidence. [Concurrent-change record](../../../../implementation-artifacts/tests/identity-completion-2026-10-07/gate-recheck/concurrent-changes.json) retains immutable comparison targets and these hash checks; no new Platform test run or production qualification is inferred.

### Delivered correction and remaining gaps

- **Parties:** The installed reference now contains `IPartiesIdentityClient`, current/action-time evidence and pure Branch-B binding transitions; earlier statements that those APIs are absent are superseded. The [completed correction child](../../../archive-v6/spec-5-4-identity-completion-and-readiness-fixes.md) prevents query/client evidence release after expiry or clock rollback and checks current authority after waits. Its verifier independently checks nested scope, actor/version/provenance, exact retention, opening and revoke/rebind intervals and source checkpoint; rejects contract-invalid JSON objects/revisions/timestamps; bounds streamed receive and refuses redirects. Caller-relative paths are normalized before directory changes. Qualified production custody/restore and complete installed-target acceptance remain missing.
- **Tenants:** Equal/conflicting or gapped event sequences still cannot establish current authority. No global-administrator consumer or contiguous high-water proof was added; in-memory default projections do not supply authoritative revocation admission.
- **Conversations:** Complete authenticated command-source/compare-append, catalogue/authority and automatic C4 discovery/backfill/worker/real receiver/acknowledgement remain absent. Story 9.1 labels Agents public API growth unapproved drift; local identity/post/deletion primitives do not supply an accepted complete six-seam target.
- **Custody/host:** Local S1/S2 signing/digest and lifecycle evidence remains useful. Qualified production secret custody, the numeric trusted-envelope profile, independent decision authority, S3/S4, issuer replay, replicated denial spool, private replay/recorder credentials and full v23/H1–H4 compatibility remain absent. Host gates continue to refuse full live composition.

Root freshly reran both complete affected source lanes after review: **140 Parties query/admission/retention/SDK tests + 98 client identity/DI/command/query tests = 238 passed**, zero errors/failures/skips/not-run. Both Debug builds reported zero warnings/errors. All **42 synthetic HTTP/path/gate cases** met their expected outcomes, including zero-HTTP mismatched-receipt/actual-register refusals and zero-destination 307 refusal. No earlier passing lane was reused. [Final evidence and review](../../../../implementation-artifacts/tests/identity-completion-2026-10-07/README.md) retain exact commands, logs/XML, source/snapshot/artifact hashes and the 12-finding triage. Seven narrow groups were patched; owner privacy/schema-drift qualification was deferred and the local harness portability concern was rejected. Earlier B01/B02/B04/B05/B06 remain outside this completed correction. The earlier broad Local result remains 489/490 with the unchanged strict SDK `json-redacted` replay failure; it was not rerun or waived.

### Full-story disposition

Fresh authenticated read-only issue requests found [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54), [Conversations #4](https://github.com/Hexalith/Hexalith.Conversations/issues/4), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2) OPEN with zero comments. Their bodies remain commitment requests rather than complete accepted target/date/command packets. The previously approved 365-day duration is no longer a missing Product decision; qualified custody/destruction/restore and complete exact-target owner commitments still are.

The original Story 5.4 spec, sprint status and dependency register are byte-equivalent to this workflow's baseline. All four records remain Uncommitted, full Story 5.4 remains accepted in draft/backlog with blocked-external-commitments, and `eng/verify-story-5.4.ps1` remains absent. The prerequisite parent remains in-progress; only the correction child is done. No live consumer seam or real compatibility command ran. No staging, commit, push, deployment, submodule mutation or owner message was performed by this workflow. Further approval of full scope, Branch B or the 365-day duration is unnecessary; the next full-story gate needs complete owner acceptance packets and passing exact installed-target qualification.

## Direct project-owner declaration — 2026-10-07

After that verification, the user stated “I owner do commitments”. The [owner commitment packet](story-5-4-owner-commitments-2026-10-07.md) records the project owner acting as Parties, Conversations and Platform Maintainer and explicitly assigns EXT-SECRETS-1 to Hexalith.Platform. The register's owner/repository fields and the spec's open question now reflect that direct instruction. Another GitHub owner response is not required to establish this recorded accountability.

Complete targets, delivery dates and complete executable compatibility commands remain unknown, so all four records remain Uncommitted and full Story 5.4 stays draft/backlog. Existing Live/Full script paths are proposed entry points; their current branches refuse missing complete implementation/qualification. No partial observed HEAD, artificial date or passing production evidence was substituted. The preceding unchanged-register/spec hashes are the historical correction-completion evidence before this authorized owner update. Frozen intent, original acceptance criteria, full contract behavior/evidence/consumers and the sprint backlog remain unchanged. No code, Git operation, external message, deployment or live seam invocation accompanied this owner record.

## Commitment and entry reconciliation — 2026-10-10

The [register](../../../external-dependency-register.md#critical-dependency-records) now records `EXT-PARTIES-1`, `EXT-CONV-AI-1`, `EXT-SECRETS-1`, and `EXT-HOST-1` as `Committed`, each with accepted owner/repository, complete artifact/contract, immutable target, 2026-10-08 integration date, pinned executable compatibility command, evidence level, and consumers. Stories 5.1 and 5.2 are done; Story 5.4's full-scope human approval is recorded. Every `ready-for-dev` entry condition is met, so the story spec and sprint status advance from draft/backlog to `ready-for-dev`. The earlier dated `Uncommitted` and missing-field findings in this report remain historical evidence. The approved frozen intent, Branch B, acceptance criteria and full scope are unchanged.

The four pinned Live/Full commands have not passed and none of the records is `Available`. Each owner's accepted exact-target command is the only permitted execution of its Committed seam to establish availability; consuming runtime, test, qualification and launch-evidence paths remain blocked with `DependencyNotAvailable` for every relevant unavailable record. Story 5.4 implementation and completion evidence, including `eng/verify-story-5.4.ps1`, remain outstanding. This reconciliation records planning status only and claims no live qualification.
