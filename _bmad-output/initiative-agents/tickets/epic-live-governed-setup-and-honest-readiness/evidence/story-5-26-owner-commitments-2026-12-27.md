# Story 5.26 owner commitments for the live control plane

**2026-12-27 · 0 of 3 accepted · blocked.** These are unsent requests for owner review. Each ID identifies a draft with the [nine register fields](../../../external-dependency-register.md#record-schema). Roles, artifacts, tests and consumers describe what Agents needs. No maintainer has accepted these drafts in the register. Ask each owner to confirm all nine fields, especially the immutable target, supportable integration date and executable compatibility command, or state what they cannot deliver. No installed Level 4 result was found for any replacement.

## Evidence boundary

The Agents checkout at `0484b9f6` pins [Platform](https://github.com/Hexalith/Hexalith.Platform/tree/5981ffabbddeb4089d75c62f424548659121492c) and [Parties](https://github.com/Hexalith/Hexalith.Parties/tree/b4aa462828315a977c35206c11f5bfb3082d79bd) at their observed GitHub main revisions. Source links below use those pins. Neither repository contained a tracked acceptance under the replacement IDs. The older requests [Platform #2](https://github.com/Hexalith/Hexalith.Platform/issues/2), [Platform #1](https://github.com/Hexalith/Hexalith.Platform/issues/1) and [Parties #54](https://github.com/Hexalith/Hexalith.Parties/issues/54) concern the bundled contracts. Keep their [existing records](../../../external-dependency-register.md#critical-dependency-records), missed 2026-10-08 date and verifier bindings intact. No target, command or approval carries over.

Use the [staged scope](../../../scope-amendment-2026-12-26-staged-v1-claim-check.md), [architecture prerequisites](../../../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#external-v1-prerequisites) and [AD-17 operation families](../../../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#ad-17---readiness-registry-freshness-projections-and-test-gates). The drafts cover the operational control plane (`RQ-R0`) and its reuse in `RQ-R1a` and `RQ-R1b`. The latter profiles retain all additional dependencies. The deferred governance, deletion signing and history custody contracts stay closed in `RQ-R2`.

## EXT-HOST-BASE-1

| Commitment field | Draft for review |
| --- | --- |
| `Owner` | Platform Maintainer, acceptance pending |
| `Repository` | `Hexalith.Platform` |
| `RequiredArtifact` | Platform-owned Agents DomainService and UI composition with authenticated ingress, Tenants and Parties authority, EventStore, Dapr Workflow, private replay registrar, replicated content-free denial spool, drain worker, health and safe telemetry. Bind the Content Vault only under its separate R1b gate. |
| `TargetVersionOrCommit` | TBD |
| `TargetIntegrationDate` | TBD |
| `CompatibilityContractAndVerificationCommand` | AD-3/16/17/23/30 and [host checks](#host-checks). Executable owner command TBD. |
| `RequiredEvidenceLevel` | Level 4 installed component, then Level 5 cross-system qualification |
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

| Commitment field | Draft for review |
| --- | --- |
| `Owner` | Platform Maintainer, acceptance pending |
| `Repository` | `Hexalith.Platform` |
| `RequiredArtifact` | Operational OpenBao 2.6.2 through Platform and Dapr, trusted-envelope HMAC and replay profile, reserved-system observation and release-manifest keys, tenant-versioned DigestKey and opaque Provider credential resolution |
| `TargetVersionOrCommit` | TBD |
| `TargetIntegrationDate` | TBD |
| `CompatibilityContractAndVerificationCommand` | AD-9/14/16/17/21/22/29/30 and [secrets checks](#secrets-checks). Executable owner command TBD. |
| `RequiredEvidenceLevel` | Level 4 installed component, then Level 5 cross-system qualification |
| `AcceptedStatus` | `Uncommitted` |
| `ConsumingStories` | 5.26 live qualification, prospective 5.27 contract only, 5.5 manifest, 5.6 installed proof for 5.25, 5.7 activation, 5.8 vault digests, 6.1, 6.3, 6.4, 7.3, 8.4 and the `RQ-R0`, `RQ-R1a` and `RQ-R1b` gates |

### Secrets checks

**Existing evidence.** [Envelope timing][timing], [Dapr HMAC authority][hmac] and [one enrolled credential lookup][credential] are reusable. The [retained metadata report][metadata] covers four tenant paths whose version 2 verification windows ended 2026-11-03. The temporary metadata grant was reversed. The single-case lookup does not implement the Agents observation port. [Local results][local] report both `LiveReady` and `DependencyAvailable` false. The [verifier][secrets-runner] reads the bundled Secrets record and coordinated protection inputs.

**Missing proof.** All six references under [`mvpOperationalInputs.currentOperationalProfile`][form] are null. Return the accepted current profile, fresh readiness, separate effective data and metadata grants, owner metadata credential record, timestamp compatibility and rotation/revocation evidence. Use sanitized references only. The [preservation gap][preservation] stays open.

1. Pin issuer, audience, version, validity and numeric limits. Reconfirm or explicitly replace the earlier lifetime, skew, overlap, recovery and retention values of 300, 30, 600, 86400 and 604800 seconds. Retention must cover the greater of lifetime plus skew plus overlap and the recovery horizon. Test canonical HMAC-SHA-256 verification, wrong audience, expiry, overlap and immediate revocation. Redispatch keeps logical identity and payload fingerprint with a fresh nonce and signature.
2. Prove key isolation by tenant, purpose and version, retained digest verification through rotation, and system-keyed observation digests. The [purpose list][purpose] lacks a dedicated manifest purpose. Demonstrate the separate `SoloOperatorV1` system key over RFC 8785 JSON excluding `HmacTag`, constant-time verification and refusal on tamper or unknown version.
3. Bind the [Agents observer][observer] to authenticated Provider/model/opaque-handle lookup. Return only UTC observation time and `Resolvable`, `Missing`, `Denied`, `Unresolved` or `Unavailable`. Only a valid positive observation supports `Configured`. Prove incorrect scope, rotation, stale authority and outage fail closed. Sweep events, projections, Workflow state, responses, logs, traces and evidence for secrets and vault locations. No Provider inference in R0.

## EXT-PARTIES-IDENTITY-1

| Commitment field | Draft for review |
| --- | --- |
| `Owner` | Parties Maintainer, acceptance pending. Preserve Product's Branch B selection. |
| `Repository` | `Hexalith.Parties` |
| `RequiredArtifact` | Public versioned Branch B provisioning and current identity API and client. Return fresh classification, liveness and active Human actor binding independently of post-erasure history custody. |
| `TargetVersionOrCommit` | TBD |
| `TargetIntegrationDate` | TBD |
| `CompatibilityContractAndVerificationCommand` | AD-2/7/8/17/30 and [identity checks](#identity-checks). Executable owner command TBD. |
| `RequiredEvidenceLevel` | Level 4 installed component, then Level 5 cross-system qualification |
| `AcceptedStatus` | `Uncommitted` |
| `ConsumingStories` | 5.26 live qualification, prospective 5.27 contract only, 5.5–5.7 where Party evidence is required, 5.10 approver inputs, 6.1, 6.6, 7.1–7.5, 8.8 and the `RQ-R0`, `RQ-R1a` and `RQ-R1b` gates |

### Identity checks

**Existing evidence.** The [client contract][client], [tenant/Agent mapping][mapping] and [aggregate][aggregate] support immutable Organization provisioning with a marker, exact retry and conflict. The [December report][parties-tests] records 18 verifier and 13 persisted fixture tests at `10a4fc05`. [LivePlan is offline and both Live branches refuse][parties-runner].

**Missing proof.** [Binding writes][writes], [current Human reads][reads] and [client validation][validation] still depend on history custody. The current Human read expects an actor ID. Explain how an authorized predefined-approver lookup starting with a Party ID obtains a trustworthy actor without caller assertions. Coordinate subject mapping and both missing `currentIdentityAndApprovers` references in the [Platform form][form]. The [Agents adapter][adapter] still gates on old IDs, validates custody, uses a source-only current client and refuses legacy provisioning.

1. Pin the versioned provisioning intent, tenant and Agent ULID mapping and retry receipt. Prove only the Agents Service Principal can create one `hexa` Organization. Verify the immutable ID on every path. Test simultaneous retries, lost acknowledgement, occupied or divergent intent, tenant-role denial and cross-tenant isolation after restart. Never remap an existing identity from a legacy label.
2. Prove current binding establishment, rebind, revocation and unique fresh resolution across two tenants without history custody. Return scope, source position, observation time, stable non-PII `AuthenticatedHumanActorId`, binding version and validity interval. Verify actor match and validity through admission. Exercise missing, ambiguous, overlapping, expired, stale, rollback, mismatch, inactive, restricted, erased, denied and unavailable outcomes. No non-Human approvers or Party PII.
3. Show matching source and package behavior and persisted results over the authenticated gateway. Keep historical `ResolveAtAsync` closed without qualified history custody. Never substitute today's binding for historical evidence.

## Owner prompts

Copy the relevant prompt into the owning repository. Give it this file from the Agents working tree if its pinned copy predates the review.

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

**Source conflict:** [PRD §8](../../../prd-agents-2026-06-23/prd-agents-2026-06-23.md#8-integration-and-dependencies) and the [December register amendment](../../../external-dependency-register.md#approved-architectural-decoupling-direction-and-landed-prd-amendment--2026-12-26) require live Level 4 proof before these replacements leave `Uncommitted`. The [general status rules](../../../external-dependency-register.md#accepted-status-semantics) allow the owner to run the registered command at `Committed` to establish `Available`. The [Epic 5 decision](../epic-live-governed-setup-and-honest-readiness.md#notes) uses that distinction for the split. No authority to execute an uncommitted seam follows from these drafts.

### Product and register owner prompt

```text
Reconcile the staged replacement wording in Agents PRD §8 and the external
dependency register with its Accepted Status Semantics and the December 26
Epic 5 decision. Record the exact transition and authority for the first
owner-only Level 4 run, including any cross-owner dependencies. Preserve
all nine fields, the three accepted-record prerequisite for the local split,
and exact-target Available plus passing verification before consumer use.
Do not infer authorization from the legacy Story 5.4 cohort.
```

### When the owners respond

1. Collect both owner returns and resolve the sequencing conflict. Reconcile all nine fields per ID in the register. Require explicit acceptance with reproducible commands, immutable matching targets, dates and input references. Keep partial or declined records blocked. Retain the harness, environment, target and input digests, timestamps, case results, persisted end state and sanitized evidence links for each duly authorized run. Fixtures, skipped cases and refusal-only commands cannot establish live integration.
2. Only after **all three** register entries have reached at least `Committed` under the reconciled rules, split and refine 5.27 for local contracts. Follow AD-17 matrix v9 across the 110 routes and both prefixes, preserve the AD-15 retired-route HTTP 422 refusal, align Server ports and keep `CommittedAgentDependencyAvailability` fail-closed. No external execution. Keep 5.26 for live qualification with `after = [2, 23, 24, 25, 27]`. No split was made in this review.
3. Require all three `Available` with passing commands at the installed targets before 5.26 consumes them. Drift or failed verification blocks use. Preserve `DependencyNotAvailable`, existing runtime guards, the separate 5.6 topology obligations and the [launch decision](../../../launch-readiness-register.md#current-release-decision). Level 5 remains a separate cross-system gate. All profiles remain **NOT READY**.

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
