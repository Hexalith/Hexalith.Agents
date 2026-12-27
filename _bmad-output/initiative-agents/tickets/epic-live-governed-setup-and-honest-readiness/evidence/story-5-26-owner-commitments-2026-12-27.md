# Story 5.26 owner commitments for the live control plane

**2026-12-27 · 0 of 3 commitments accepted · Story 5.26 blocked.** Platform returned separate `Uncommitted` nine-field responses for Host and Secrets (`c5ad3211`) with draft verifier stories `12.8` and `12.5` (`refined: false`). Parties returned an `Uncommitted` nine-field response (`a8688a6b`) with an approved four-story local delivery backlog (`10`–`13`). Both maintainers retained earlier scope approvals only and explicitly withheld full nine-field acceptance. No replacement qualifies for registration, owner execution or the local Story 5.27 split.

## Owner response reconciliation

The follow-up [Platform Host response][platform-host-response], [Platform Secrets response][platform-secrets-response] and [Parties identity response][parties-owner-response] answer the `a4270577` reconciliation and supersede the earlier [Platform scope returns][platform-returns] and [Parties scope approval][parties-return] for planning tracking. Each identifies the owner, repository, required artifact, evidence levels and consumers matching the [original handoff][original]. The three tables below validate all [nine fields](../../../external-dependency-register.md#record-schema) independently.

All three returns leave `TargetVersionOrCommit` (`TBD`), `TargetIntegrationDate` (`TBD`) and the executable portion of `CompatibilityContractAndVerificationCommand` (`TBD` — literal invocation, confirmed working directory and independently pinned sanitized inputs) open, and none includes explicit, dated maintainer acceptance of all nine fields with a source reference. Proposed working directories (clean `Hexalith.Platform` root at verifier revision; pinned `Hexalith.Parties` root) are unconfirmed proposals. The Platform offline restore comparison (`10685157`, direct Agents `5c38aab5` vs sibling `a4270577`, SDK `11.0.100` vs `11.0.101`, lock drift) and Parties comparison pins (`v4.2.1`/`6ab8ae75`, cached `4.1.0`/`4.2.0` packages, Story 10 local synthetic-fixture work at `7519b329`) are planning observations only and confer no target nomination, commitment or Level 4 evidence. The earlier Host 3/3, Secrets 4/4, Parties 13/13 and `ReleaseManifestHmacVerifier` 55-test results cover mocks, synthetic fixtures or offline checks only.

For **each ID**, the maintainer must supply the missing delivery and verifier details below, confirm the working directory and independently pinned sanitized inputs, then explicitly accept all nine fields in the [Agents register](../../../external-dependency-register.md#accepted-status-semantics) with a new dated decision and source link. The integration date must cover consumable evidence. Reconcile one compatible installation across owners, including active source roots, SDK selection, resolved packages and hashes, loaded assemblies, images and profile digests. The [Platform installation comparison][platform-host-install], [Parties comparison pins][parties-owner-pins] and current gitlinks confer no delivery commitment. A live pass is required only for `Available`, after [commitment](#acceptance-and-sequencing).

## Evidence boundary

The [Platform Host response][platform-host-response] (SHA-256 `572245575a63be23b7e977cf49ca243daaec3f7ad056fe063552a3dbe78e9da5`) and [Platform Secrets response][platform-secrets-response] (SHA-256 `a8b05a4d96bc5dd293f41e33df5ce775f9837b6b90d9d1da7696a8336790a75b`) at `c5ad3211` (unchanged through Platform `e03089e8`), together with the [Parties identity response][parties-owner-response] (SHA-256 `a287d9509b4a661fe3da234c3bd0ccba1bb1c058332110a015ec01f9d2e618fb`) at `a8688a6b` (unchanged through Parties `7519b329`), preserve the earlier [Platform decision inventory][decisions] and [Parties scope approval][parties-return]. In Parties, the project owner's 2026-12-27 "approve" reply covered only the `Uncommitted` handoff and the four-story delivery order (`10`–`13`), explicitly excluding nine-field acceptance, register edits or live execution. None of these responses changes the [current lifecycle](../../../external-dependency-register.md#accepted-status-semantics) or any registered pin.

The Agents checkout at `0484b9f6` pins [Platform](https://github.com/Hexalith/Hexalith.Platform/tree/5981ffabbddeb4089d75c62f424548659121492c) and [Parties](https://github.com/Hexalith/Hexalith.Parties/tree/b4aa462828315a977c35206c11f5bfb3082d79bd) for the original source review. The later owner decisions cited here supply planning evidence only. The older requests [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54) concern the bundled contracts. Keep their [existing records](../../../external-dependency-register.md#critical-dependency-records), missed 2026-10-08 date and verifier bindings intact. No target, command or approval carries over.

Use the [staged scope](../../../scope-amendment-2026-12-26-staged-v1-claim-check.md), [architecture prerequisites](../../../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#external-v1-prerequisites) and [AD-17 operation families](../../../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#ad-17---readiness-registry-freshness-projections-and-test-gates). The drafts cover the operational control plane (`RQ-R0`) and its reuse in `RQ-R1a` and `RQ-R1b`. The latter profiles retain all additional dependencies. The deferred governance, deletion signing and history custody contracts stay closed in `RQ-R2`.

## EXT-HOST-BASE-1

[Platform approved][host-cases] authenticated ingress, current authority, private replay with 604800-second retention, replicated denial recording and drain, readiness and safe telemetry.

| Commitment field | Owner response and remaining action |
| --- | --- |
| `Owner` | Platform Maintainer. Scope approved on 2026-12-27 (`d71e2691...`); [follow-up return][platform-host-response] explicitly omits nine-field acceptance. Full dated acceptance with source link pending. |
| `Repository` | `Hexalith.Platform` |
| `RequiredArtifact` | Platform-owned Agents DomainService and UI composition with authenticated ingress, Tenants and Parties authority, EventStore, Dapr Workflow, private replay registrar, replicated content-free denial spool, restricted drain and recovery, health and safe telemetry. Bind the Content Vault only under its separate R1b gate. |
| `TargetVersionOrCommit` | **TBD.** Nominate immutable R0 Host and UiHost bundles, matching services, pinned SDK and installed verifier revision after reconciling one active source root and Release graph across owners. |
| `TargetIntegrationDate` | **TBD.** Agree an overlapping calendar window with Epic 3, Host, Secrets, Tenants, Parties, EventStore, replicated storage and verifier owners covering delivery and reviewable evidence. |
| `CompatibilityContractAndVerificationCommand` | AD-3/16/17/23/30 and [host checks](#host-checks). Behavior approved. **Executable verification TBD.** Platform [12.8][platform-host-verifier] (after 12.1, 12.4, 12.6, 12.7) must supply the standalone executable, confirm the proposed clean `Hexalith.Platform` root working directory via offline preflight, and pin sanitized inputs (bundles, services, images, transport, release/signing/operational profiles, accepted identity integration, replica placement and failure model, principals, gateway trust, private ACLs, storage topology/epoch, harness and case manifest). |
| `RequiredEvidenceLevel` | Live installed Level 4 for availability. Separate Level 5 cross-system qualification at release. |
| `AcceptedStatus` | `Uncommitted` |
| `ConsumingStories` | 5.26 live qualification, prospective 5.27 contract only, 5.5–5.7 readiness through activation, 5.8 vault binding, 6.1 workflow recovery, 8.9 cleanup and the `RQ-R0`, `RQ-R1a` and `RQ-R1b` gates |

### Host checks

**Existing evidence.** [Replay verification][replay], [denial recording][denial] and the [spool worker][worker] exist. The [November report][host-tests] records 12 ACL, 63 spool, 3 worker and 19 replay tests passing in source suites. [Admission][admission] and [deployment validation][deployment] still select the old Host and Secrets IDs. [Bootstrap][bootstrap] requires the protection engine. [Full verification][host-runner] reserves success for the old joint qualification. A component run cannot pass the base contract.

**Missing proof.** The [Platform owner form][form] has two null evidence references under `mvpOperationalInputs.authenticatedIngressAndReplay` and three under `durableDenialAndRecovery`. Return installed adapters and access controls, persisted replay recovery, accepted replica placement and failure model, worker permissions and persisted denial recovery. A single-node pilot label supplies no replication evidence.

1. Prove real authenticated ingress and tenant isolation. Bind the subject to current tenant, role and Party authority where required. Keep Party-free administrators independent of Party membership. Deny forged extensions and wrong-role, wrong-stream or wrong-event writes.
2. Before target construction, conditionally record one first use in reserved `system/TrustedEnvelopeReplay(Issuer, DeliveryNonce)`. Verify concurrent first use, exact retry into domain idempotency, lost acknowledgement, restart, changed fields or tenant, and ledger outage. Inspect the persisted digest, tenant, logical ID and original retention deadline. Stop dispatch whenever the first-seen result is uncertain.
3. Before returning a classified denial, durably record one deterministic `SecurityObservationId`. Route by authenticated tenant or reserved `system`, never the claimed foreign tenant. Prove exact retry, conflict, replica failure, daily load, outage backlog, restart and lost-ack lookup. Verify one eventual `SecurityEventRecorded` on the computed tenant/UTC-day stream under a separate restricted worker identity. Block tenant-access and audit readiness until drained. Spool refusal must yield `SecurityAuditUnavailable` before command construction.
4. Keep R0 content execution disabled. Report the [host status reader's exclusion of system scope][composition] to Story 5.6 alongside installed gateway enrollment, catalog observation and Dapr concurrency proof. Story 5.26 cannot close those obligations.

## EXT-SECRETS-BASE-1

[Platform reconfirmed][secrets-cases] the envelope limits in seconds. Lifetime is 300, skew 30, healthy-key overlap 600, recovery 86400 and replay retention 604800. Retention matches Host and exceeds the required floor of `max(300 + 30 + 600, 86400) = 86400`. The current profile and key inventory still require evidence.

| Commitment field | Owner response and remaining action |
| --- | --- |
| `Owner` | Platform Maintainer. Scope approved on 2026-12-27 (`90740316...`); [follow-up return][platform-secrets-response] explicitly omits nine-field acceptance. Full dated acceptance with source link pending. |
| `Repository` | `Hexalith.Platform` |
| `RequiredArtifact` | Operational OpenBao 2.6.2 through Platform and Dapr, trusted-envelope HMAC and replay profile, distinct reserved-system observation and release-manifest keys, tenant-versioned DigestKey and authenticated resolution of opaque Provider references |
| `TargetVersionOrCommit` | **TBD.** Nominate the exact adapter package or immutable delivery commit, compatible operational profile and pinned independent verifier revision. |
| `TargetIntegrationDate` | **TBD.** Schedule overlapping windows across inventory/HMAC, OpenBao, cluster owners, Agents interoperability, 12.4 delivery and 12.5 verifier readiness through reviewable evidence. |
| `CompatibilityContractAndVerificationCommand` | AD-9/14/16/17/21/22/29/30 and [secrets checks](#secrets-checks). Behavior approved. **Executable verification TBD.** Platform [12.5][platform-secrets-verifier] (after 12.3 wire-vector review and 12.4) must supply the literal invocation, confirm the proposed clean `Hexalith.Platform` checkout working directory via offline preflight, and pin sanitized inputs (Dapr transport, OpenBao image digest, inventory, authority, accepted current profile and owner metadata credential record, trust/profile digests, key versions/windows, separate data/metadata policies, observer contract and versioned case list). |
| `RequiredEvidenceLevel` | Live installed Level 4 for availability. Separate Level 5 cross-system qualification at release. |
| `AcceptedStatus` | `Uncommitted` |
| `ConsumingStories` | 5.26 live qualification, prospective 5.27 contract only, 5.5 manifest, 5.6 installed proof for 5.25, 5.7 activation, 5.8 vault digests, 6.1, 6.3, 6.4, 7.3, 8.4 and the `RQ-R0`, `RQ-R1a` and `RQ-R1b` gates |

### Secrets checks

**Existing evidence.** [Envelope timing][timing], [Dapr HMAC authority][hmac] and [one enrolled credential lookup][credential] are reusable. The [retained metadata report][metadata] covers four tenant paths whose version 2 verification windows ended 2026-11-03. The temporary metadata grant was reversed. The single-case lookup does not implement the Agents observation port. [Local results][local] report both `LiveReady` and `DependencyAvailable` false. The [verifier][secrets-runner] reads the bundled Secrets record and coordinated protection inputs.

**Missing proof.** All six references under [`mvpOperationalInputs.currentOperationalProfile`][form] are null. Return the accepted current profile, fresh readiness, separate effective data and metadata grants, owner metadata credential record, timestamp compatibility and rotation/revocation evidence. Use sanitized references only. The [preservation gap][preservation] stays open.

1. Pin issuer, audience, version, validity and numeric limits. Test canonical HMAC-SHA-256 verification, wrong audience, expiry, overlap and immediate revocation. Redispatch keeps logical identity and payload fingerprint with a fresh nonce and signature.
2. Prove key isolation by tenant, purpose and version, retained digest verification through rotation, and system-keyed observation digests. The [original purpose list][purpose] lacked a dedicated manifest purpose. [Platform 12.3][manifest] later tested manifest verification offline with synthetic authority. Installed key isolation remains unproven. Demonstrate the separate `SoloOperatorV1` system key over RFC 8785 JSON excluding `HmacTag`, constant-time verification and refusal on tamper or unknown version.
3. Bind the [Agents observer][observer] to authenticated Provider/model/opaque-handle lookup. Return only UTC observation time and `Resolvable`, `Missing`, `Denied`, `Unresolved` or `Unavailable`. Only a valid positive observation supports `Configured`. Prove incorrect scope, rotation, stale authority and outage fail closed. Sweep events, projections, Workflow state, responses, logs, traces and evidence for secrets and vault locations. No Provider inference in R0.

## EXT-PARTIES-IDENTITY-1

[Parties approved seven scenarios][identity-cases] covering one-time provisioning, original receipt recovery, binding transitions, caller and candidate separation, minimum evidence, approver rules and tenant isolation without history custody.

| Commitment field | Owner response and remaining action |
| --- | --- |
| `Owner` | Parties Maintainer. Branch B scope approved on 2026-12-27 (`ee153e87...`); project owner approved the `Uncommitted` handoff and four-story backlog order (`10`–`13`) only. [Follow-up return][parties-owner-response] explicitly withholds nine-field acceptance. Full dated maintainer acceptance with source link pending. |
| `Repository` | `Hexalith.Parties` |
| `RequiredArtifact` | Public versioned `Hexalith.Parties.Contracts`, `Hexalith.Parties.Client` and matching service through the authenticated EventStore gateway. Provide create-only Branch B provisioning, current classification and liveness, authorized Human binding writes, caller verification and approver lookup by Party ID independently of history custody. |
| `TargetVersionOrCommit` | **TBD.** Nominate exact public `Contracts` and `Client` versions plus matching immutable server source/image and verifier revisions. (`v4.2.1`/`6ab8ae75`, cached `4.1.0`/`4.2.0` packages and Story 10 local work at `7519b329` are comparison/local observations only.) |
| `TargetIntegrationDate` | **TBD.** Agree a release slot and compatible installation/evidence window with Platform, Tenants, EventStore and Agents covering both client modes, restart, rerun and sanitized review. |
| `CompatibilityContractAndVerificationCommand` | AD-2/7/8/17/30 and [identity checks](#identity-checks). Behavior approved. **Executable verification TBD.** Parties Story 13 (after Stories 10–12) must supply the literal installed seven-scenario invocation, runtime version, confirmed pinned `Hexalith.Parties` working directory and sanitized manifest path/digest pinning both client roots/package hashes, expected assembly identities, server image, gateway/extensions, Platform/Tenants/EventStore/Agents references, two synthetic tenants/principals, restart/fault controls, persisted-state reader, access observer and case digests. |
| `RequiredEvidenceLevel` | Live installed Level 4 for availability. Separate Level 5 cross-system qualification at release. |
| `AcceptedStatus` | `Uncommitted` |
| `ConsumingStories` | 5.26 live qualification, prospective 5.27 contract only, 5.5–5.7 where Party evidence is required, 5.10 approver inputs, 6.1, 6.6, 7.1–7.5, 8.8 and the `RQ-R0`, `RQ-R1a` and `RQ-R1b` gates |

### Identity checks

**Existing evidence.** The [client contract][client], [tenant/Agent mapping][mapping] and [aggregate][aggregate] support immutable Organization provisioning with a marker, exact retry and conflict. The [December report][parties-tests] records 18 verifier and 13 persisted fixture tests at `10a4fc05`. [LivePlan is offline and both Live branches refuse][parties-runner].

**Missing proof.** [Binding writes][writes], [current Human reads][reads] and [client validation][validation] still depend on history custody. The current Human read expects an actor ID. For a predefined approver, Parties must select the sole current binding by scoped Party ID. Platform must verify that actor and revision against current authority through admission. Keep caller verification separate and reject caller-supplied candidate identities. Coordinate subject mapping and both missing `currentIdentityAndApprovers` references in the [Platform form][form]. The [Agents adapter][adapter] still gates on old IDs, validates custody, uses a source-only current client and refuses legacy provisioning.

1. Pin the versioned provisioning intent, tenant and Agent ULID mapping and retry receipt. Prove only the Agents Service Principal can create one `hexa` Organization. Verify the immutable ID on every path. Test simultaneous retries, lost acknowledgement, occupied or divergent intent, tenant-role denial and cross-tenant isolation after restart. Never remap an existing identity from a legacy label.
2. Prove current binding establishment, rebind, revocation and unique fresh resolution across two tenants without history custody. Return scope, source position, observation time, stable non-PII `AuthenticatedHumanActorId`, binding version and validity interval. Verify actor match and validity through admission. Exercise missing, ambiguous, overlapping, expired, stale, rollback, mismatch, inactive, restricted, erased, denied and unavailable outcomes. No non-Human approvers or Party PII.
3. Show matching source and package behavior and persisted results over the authenticated gateway. Keep historical `ResolveAtAsync` closed without qualified history custody. Never substitute today's binding for historical evidence.

## Next owner work

**2026-12-27 board check.** Each owner still owes an immutable target, a supported integration date, a runnable installed check with its working directory and pinned inputs, and a dated decision accepting all nine fields. Work can proceed offline while the owners agree on targets, evidence dates and executable commands. None of the three delivery paths has a new story ready to start development.

| Owner response | Next action and dependencies |
| --- | --- |
| [Platform Secrets](https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/EXT-SECRETS-BASE-1-owner-response-2026-12-27.md) | **Refine [12.4, operational keys and opaque Provider references](https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/tickets/tickets.toml#L18-L32) first.** [12.3, manifest verification][manifest] is built and in review. Check shared wire examples with Agents before relying on them. Use synthetic Dapr responses for 12.4. The independent verifier (12.5) follows. A complete Secrets check may precede Host and Parties only if it uses neither and meets every owner execution gate. |
| [Platform Host](https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/EXT-HOST-BASE-1-owner-response-2026-12-27.md) | Epic 3 gates the 12.1 declaration. Both 12.1 and 12.4 feed 12.6 admission, then 12.7 denial recovery and the 12.8 verifier. After 12.5 and 12.8, 12.9 compares actual loaded artifacts and independent receipts on one installation. It does not delay an eligible individual check. |
| [Parties identity](https://github.com/Hexalith/Hexalith.Parties/blob/a8688a6b348611a1518b6942023c2a596b9bff67/_bmad-output/initiative-parties/EXT-PARTIES-IDENTITY-1-owner-response-2026-12-27.md) | The response named Story 10 first. The Parties working copy now marks [original receipt tests](https://github.com/Hexalith/Hexalith.Parties/blob/7519b32909df2a9a9a5ad1281139d0866008f888/_bmad-output/backlog/story-preserve-hexa-provisioning-receipt-result.md) done locally. The linked commit records the build. Story 11 needs owner agreement on current protection, validity, replay and rollback, plus revocation after actor disablement and a separate start decision. Story 12 separates caller and approver reads. Story 13 supplies the installed verifier. |

**One installation remains unresolved.** Platform’s offline restore of Agents.Server used EventStore 8.1.0 and Parties 4.2.0 under the direct root, versus 8.0.0 and 4.1.0 under the sibling root. The [later Platform lock refresh](https://github.com/Hexalith/Hexalith.Platform/commit/e03089e86cc419ad8a79f8daeb807292836c96fc) supplies no owner nomination or installed proof. Reconcile the selected root, SDK, package graph, generated gateway bindings and images across owners.

**Separate planned inputs from installed proof.** Pin the intended profile, identities, access policies, replica placement and failure model before acceptance. Collect effective grants, deployed identities, persisted outcomes and recovery evidence during authorized owner checks. The Platform form tracks both stages. Neither offline work nor the old bundled commands establish availability.

## Owner prompts

These original review prompts are retained for context. The next requests concern the outstanding fields in the [owner response reconciliation](#owner-response-reconciliation).

### Hexalith.Platform

```text
In Hexalith.Platform, read the attached Story 5.26 handoff or
../agents/_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/evidence/story-5-26-owner-commitments-2026-12-27.md
Review the host and secrets checks. Return two separate nine-field
records for EXT-HOST-BASE-1 and EXT-SECRETS-BASE-1. Reconcile one compatible
Platform deployment with exact Agents, EventStore, Parties and profile pins.
Start from mvpOperationalInputs in the Platform owner form. Identify which
installed references exist, who owns each gap and which base verifier can
succeed independently of old protection and joint qualification. Cover
authenticated replay, spool failure and drain, authority, OpenBao grants,
manifest HMAC and the Agents secret observer. Keep the old gates intact.

For each record supply a dated maintainer decision and source link, exact
artifact/commit, supported integration date, executable command with working
directory and sanitized input pins, evidence level and consumers. Attach
existing exact-target live receipts or state what remains unrun. If you
cannot commit, return Uncommitted with missing fields, blockers and next
owner action. Do not infer consent, change access, run live or send secrets.
```

### Hexalith.Parties

```text
In Hexalith.Parties, read the attached Story 5.26 handoff or
../agents/_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/evidence/story-5-26-owner-commitments-2026-12-27.md
Review the identity checks. Return a nine-field EXT-PARTIES-IDENTITY-1 record.
Trace ProvisionAgentParty, binding writes, ResolveAsync and HTTP client
validation. Specify the immutable Branch B intent and the authorized
PartyId-only approver lookup, caller match, rebind and revocation without
history custody. Preserve ResolveAtAsync refusal. Identify a genuine
installed two-tenant verifier with restart and persisted-state assertions.
Explain how Platform supplies authenticated subject and role evidence.

Supply a dated maintainer decision and source link, exact client/package
and server target, supported integration date, executable command with
working directory and sanitized Platform/EventStore/Agents input pins,
evidence level and consumers. Attach existing exact-target live receipts
or state what remains unrun. If you cannot commit, return Uncommitted
with missing fields, blockers and next owner action. Do not infer consent,
change access, run live or disclose personal data or credentials.
```

## Acceptance and sequencing

**Product decision approved 2026-12-27.** [PRD §8](../../../prd-agents-2026-06-23/prd-agents-2026-06-23.md#8-integration-and-dependencies) and the [register](../../../external-dependency-register.md#accepted-status-semantics) place explicit nine-field acceptance before the first owner-only Level 4 run. The [Epic 5 split condition](../epic-live-governed-setup-and-honest-readiness.md#notes) still applies. Approval covers sequencing only. All three drafts remain `Uncommitted` and no run is authorized.

### When the owners respond

1. Reconcile Platform's two records and Parties' one record independently. Record `Committed` only when the owning maintainer explicitly accepts all nine fields for that ID in the register. Require the dated decision and source, immutable target, supported integration date, executable command and pinned input references. Partial or declined returns stay `Uncommitted`.
2. Check the dependencies of each owner's command before scheduling verification. An owner may qualify an eligible record before all three are committed. The local split and live consumer qualification have separate gates.

| Activity | Gate |
| --- | --- |
| Owner Level 4 verification | At `Committed`, only the owner may run the registered command on the exact accepted installation. Each additional seam must be `Available` with a pass at the target used, or `Committed` under a separately approved and registered joint owner procedure. Missing or `Uncommitted` dependencies block the run. Story 5.4 supplies no authority. Retain the [required evidence](../../../external-dependency-register.md#accepted-status-semantics) and record `Available` only on a live pass. |
| Split and refine local Story 5.27 | **All three** at least `Committed`. Follow AD-17 matrix v9 across the 110 routes and both prefixes, preserve the AD-15 retired-route HTTP 422 refusal, align Server ports and keep `CommittedAgentDependencyAvailability` fail-closed. No external execution. At the split, set 5.26 to `after = [2, 23, 24, 25, 27]`. |
| Story 5.26 live consumer qualification | Complete 5.27 and all other prerequisites. Require **all three** `Available` with passing commands at the exact installed targets. Drift or failed verification blocks use. |

No joint procedure is approved for the replacements. Preserve the global four-record filter, `CommittedAgentDependencyAvailability`, `AgentLaunchReadinessPolicy`, `DependencyNotAvailable`, `PayloadProtectionUnavailable`, FR-34, the separate 5.6 topology obligations and the [launch decision](../../../launch-readiness-register.md#current-release-decision). Level 5 remains a separate cross-system gate. All profiles remain **NOT READY**.

[platform-host-response]: https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/EXT-HOST-BASE-1-owner-response-2026-12-27.md
[platform-host-install]: https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/EXT-HOST-BASE-1-owner-response-2026-12-27.md#installation-comparison
[platform-host-verifier]: https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/tickets/story-verify-the-authenticated-host-component-independently.md
[platform-secrets-response]: https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/EXT-SECRETS-BASE-1-owner-response-2026-12-27.md
[platform-secrets-verifier]: https://github.com/Hexalith/Hexalith.Platform/blob/c5ad32110f5964059e3b5cdff4dcc994059eadbb/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/tickets/story-verify-the-operational-secrets-component-independently.md
[parties-owner-response]: https://github.com/Hexalith/Hexalith.Parties/blob/a8688a6b348611a1518b6942023c2a596b9bff67/_bmad-output/initiative-parties/EXT-PARTIES-IDENTITY-1-owner-response-2026-12-27.md
[parties-owner-pins]: https://github.com/Hexalith/Hexalith.Parties/blob/a8688a6b348611a1518b6942023c2a596b9bff67/_bmad-output/initiative-parties/EXT-PARTIES-IDENTITY-1-owner-response-2026-12-27.md#comparison-pins-only
[platform-returns]: https://github.com/Hexalith/Hexalith.Platform/blob/6a870ca208faadc75623bfa2de8e7d0ddb3ca3d1/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/operational-control-plane.md#separate-owner-returns
[decisions]: https://github.com/Hexalith/Hexalith.Platform/blob/6a870ca208faadc75623bfa2de8e7d0ddb3ca3d1/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/operational-control-plane.md#decision-sources
[parties-return]: https://github.com/Hexalith/Hexalith.Parties/blob/8d57904c37f6f53165382ba3834bda75aeef9888/_bmad-output/initiative-parties/EXT-PARTIES-IDENTITY-1-scope-approved-2026-12-27.md#nine-field-return
[original]: https://github.com/Hexalith/Hexalith.Agents/blob/2dead34c90383f7622ac8c861763debea1004334/_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/evidence/story-5-26-owner-commitments-2026-12-27.md
[installation]: https://github.com/Hexalith/Hexalith.Platform/blob/6a870ca208faadc75623bfa2de8e7d0ddb3ca3d1/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/operational-control-plane.md#one-installation
[host-cases]: https://github.com/Hexalith/Hexalith.Platform/blob/6a870ca208faadc75623bfa2de8e7d0ddb3ca3d1/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/operational-control-plane.md#host-cases
[secrets-cases]: https://github.com/Hexalith/Hexalith.Platform/blob/6a870ca208faadc75623bfa2de8e7d0ddb3ca3d1/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/operational-control-plane.md#secrets-cases
[manifest]: https://github.com/Hexalith/Hexalith.Platform/blob/8970f9465355d533a106bae8774cad74641967e4/_bmad-output/initiative-platform/tickets/epic-enroll-the-agents-host-composition-ext-host-1/tickets/story-verify-solooperatorv1-manifests-with-a-dedicated-system-key-result.md
[identity-cases]: https://github.com/Hexalith/Hexalith.Parties/blob/8d57904c37f6f53165382ba3834bda75aeef9888/_bmad-output/initiative-parties/EXT-PARTIES-IDENTITY-1-scope-approved-2026-12-27.md#approved-compatibility-scenarios
[replay]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Custody/TrustedEnvelopeReplayVerifier.cs
[denial]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Custody/PlatformSecurityDenialRecorder.cs
[worker]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Custody/ReplicatedSecurityObservationSpoolWorker.cs
[host-tests]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/docs/implementation/ext-host-1-continuation-2026-11-02/README.md
[admission]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Agents.Host/PlatformAgentTrustedCommandAdmission.cs#L225
[deployment]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Composition/AgentsDeploymentProfile.cs#L99-L115
[bootstrap]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Agents.Host/PlatformAgentsOwningProcessBootstrap.cs#L28-L51
[host-runner]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/eng/ext-host-1/verify_full.py#L535-L639
[form]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/docs/implementation/story-5-4-coupled-delivery-2026-10-25/owner-decisions.json
[composition]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Agents.Host/PlatformAgentsHostComposition.cs#L493-L500
[timing]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Custody/PlatformAcceptedEnvelopeTiming.cs
[hmac]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Secrets.Runtime/DaprHmacAuthorityAdapter.cs
[credential]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Secrets.Runtime/QualificationProviderCredentialWorkflow.cs
[metadata]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/docs/implementation/ext-secrets-1-operational-security-2026-11-02/README.md
[local]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/docs/implementation/ext-secrets-1-operational-security-2026-11-02/target39-local-evidence.json
[secrets-runner]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/eng/ext-secrets-1/qualify.py#L198-L244
[preservation]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/docs/implementation/story-5-4-operational-continuation-2026-12-08.md
[purpose]: https://github.com/Hexalith/Hexalith.Platform/blob/5981ffabbddeb4089d75c62f424548659121492c/src/Hexalith.Platform.Custody/PlatformHmacPurpose.cs
[observer]: ../../../../../src/Hexalith.Agents.Server/Ports/IProviderSecretReferenceObserver.cs
[client]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/src/Hexalith.Parties.Client/Abstractions/IPartiesIdentityClient.cs
[mapping]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/src/Hexalith.Parties.Contracts/ValueObjects/AgentPartyIdMapping.cs
[aggregate]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/src/Hexalith.Parties/Domain/PartyAggregate.Identity.cs#L22-L68
[parties-tests]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/docs/implementation/ext-parties-1-readiness-2026-12-01.md
[parties-runner]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/eng/verify-ext-parties-1.ps1#L34-L63
[writes]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/src/Hexalith.Parties/Domain/PartyDomainProcessor.cs#L179-L226
[reads]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/src/Hexalith.Parties/Queries/PartyIdentityQueryService.cs#L96-L159
[validation]: https://github.com/Hexalith/Hexalith.Parties/blob/b4aa462828315a977c35206c11f5bfb3082d79bd/src/Hexalith.Parties.Client/HttpPartiesIdentityClient.cs#L64-L89
[adapter]: ../../../../../src/Hexalith.Agents.Server/Ports/PartiesAgentPartyDirectory.cs
