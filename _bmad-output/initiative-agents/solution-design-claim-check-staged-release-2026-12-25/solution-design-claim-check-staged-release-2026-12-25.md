---
title: "Solution Design: Claim-Check Content Vault, Seam Unbundling, and Staged V1 Release (Option 3b + Option 4)"
template: solution-design
version: 1.0.0
category: decisions
status: final
created: "2026-12-25"
updated: "2026-12-26"
approval_source: "Project Owner instruction: apply recommended (2026-12-25 architecture; 2026-12-26 PRD amendment)"
sources:
  - ../../../docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md
  - ../reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md
  - ../reviews-2026-12-25/story-5-4-custody-evidence-2026-12-25.md
  - ../reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md
  - ../external-dependency-register.md
  - ../launch-readiness-register.md
  - ../prd-agents-2026-06-23/prd-agents-2026-06-23.md
  - ../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - ../advanced-custody-withdrawal-2026-12-08.md
---

# Solution Design: Claim-Check Content Vault, Seam Unbundling, and Staged V1 Release (Option 3b + Option 4)

## Table of Contents

- [Executive summary](#executive-summary)
- [Problem and constraints](#problem-and-constraints)
- [Options considered](#options-considered)
- [Proposed solution](#proposed-solution)
- [Integration and data flows](#integration-and-data-flows)
- [Operational and security posture](#operational-and-security-posture)
- [Rollout and risks](#rollout-and-risks)
- [Cost and effort](#cost-and-effort)
- [Open questions](#open-questions)

## Executive summary

Hexalith Agents already passes 8,586 local tests, yet cannot ship because four constraints in the current V1 contract are mutually unsatisfiable under the project's actual operating posture (one human maintainer, one Kubernetes node `192.168.1.30`, AWS excluded, dedicated HSM spend rejected): instant all-backup cryptographic non-revival paired with site-loss survivor recovery (`EXT-PROTECTION-1`), permanent total-authority-loss refusal (Platform AD-18), mandatory multi-human separation of duties (`OD-RELEASE-RECORDER-SCOPE-1` and FR-30), and monolithic coupling across Parties, Host, Secrets, and `RQ-1`.

This design implements the Project Owner's December 25 approved direction (**Option 3b + Option 4**, recorded in [ADR-0001](../../../docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md)):

1. **Externalized Claim-Check Content Vault (`Option 3b`):** Keep Agents EventStore streams **100% content-free** by storing only `ContentBlobRef` handles and keyed HMAC `ContentDigest` values in EventStore, while mutable sensitive text (prompts/context snapshots when retained, pending proposal draft versions) lives in a tenant-encrypted Dapr Content Vault (`EXT-CONTENT-VAULT-1`) with real `DELETE` and bounded backups (`B <= 7 days`). Live-code inspection confirmed that only **9 `.cs` files** in `Hexalith.Agents/src/` reference `ProtectedContent` and [ProtectedContentReference.cs](../../../src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs) already exists.
2. **Seam Unbundling, `SoloOperatorV1`, and Staged Release Profiles (`Option 4`):** Split live Human identity (`EXT-PARTIES-IDENTITY-1`) from 365-day post-erasure history custody (`EXT-PARTIES-HISTORY-CUSTODY-1`); split operational OpenBao/Host (`EXT-SECRETS-BASE-1`, `EXT-HOST-BASE-1`) from advanced deletion governance (`EXT-SECRETS-CUSTODY-1`, `EXT-HOST-GOVERNANCE-1`); introduce an explicit `AssuranceProfile` (`SoloOperatorV1` | `DualControlV1`); and replace binary `RQ-1` with three progressive, honest profiles: **`RQ-R0`** (live control plane), **`RQ-R1`** (shippable Automatic + Confirmation conversational `hexa`), and **`RQ-R2`** (regulated enterprise governance).

**Headline trade-offs and cost:** Requires formal PRD/Spine amendments (FR-34, §9, §11, AD-14, AD-22), introduces a two-store content-first write contract with HMAC tamper detection, accepts a bounded `<= 7d` physical backup-expiry horizon on the mutable vault, and discloses `SoloOperatorV1` transparently on readiness surfaces. Ongoing non-AWS EU infrastructure cost is estimated at ~€15–€50/month `[ASSUMPTION: Scaleway Managed PostgreSQL Dev/HA or encrypted off-node Postgres + Object Storage bucket]`, with an estimated 6–8 weeks of solo implementation `[ASSUMPTION: unmeasured implementation velocity]` to reach `RQ-R1`. Existing runtime fail-closed guards remain intact until the PRD amendment, owner commitments, and live verification pass.

## Problem and constraints

### Verified live-code and infrastructure baseline

| Area | Verified fact | Source |
| --- | --- | --- |
| **Deployment topology** | Single Kubernetes node `node1` (`192.168.1.30`, `openebs.io/local`) running OpenBao 2.6.2 (`3/3` pods on one host) and `ext-secrets-1-isolated`. AWS is excluded; dedicated HSM budget was rejected (EUR 0 authorized). | [installation-decision.md](../../../../platform/docs/implementation/story-5-4-coupled-delivery-2026-10-25/installation-decision.md), [custody feasibility](../reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md) |
| **Staffing** | One accountable human (project owner acting as Platform, Parties, Conversations, and Agents maintainer). No distinct human deputy, archive custodian, or independent compliance inspector exists. | [custody feasibility](../reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md) |
| **Agents `ProtectedContent` footprint** | Exactly **9 `.cs` files** in `src/` reference `ProtectedContent`, carried in only two domain records (`InteractionPermit.Request`, `AutomaticInteractionFact.Output`). `ProtectedContentReference` already exists. | [InteractionPermit.cs](../../../src/Hexalith.Agents.Contracts/ConversationAgentState/InteractionPermit.cs), [AutomaticInteractionFact.cs](../../../src/Hexalith.Agents.Contracts/AgentInteraction/AutomaticInteractionFact.cs), [ProtectedContentReference.cs](../../../src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs) |
| **Agents decision catalog footprint** | **0 `.cs` files** in `src/` implement `ArchitectureDecisionCatalog` or `OD-RELEASE-RECORDER-SCOPE-1` yet (Story 5.5 unstarted). | Live codebase inspection |
| **Provider adapter (`EXT-PROVIDER-1`)** | 16 `.cs` files implementing `InferenceBureauHttpAdapter` plus `eng/ext-provider-1/verify.py` already exist in tree. | [InferenceBureauHttpAdapter.cs](../../../src/Hexalith.Agents.Server/Ports/InferenceBureau/InferenceBureauHttpAdapter.cs) |
| **Parties live Human gate** | `PartyIdentityQueryService.ResolveAsync` gates live Human resolution on `IIdentityHistoryCustody` in one ~20-line block (`L115–134`), separate from historical `ResolveAtAsync` (`L173–335`). | [PartyIdentityQueryService.cs](../../../../parties/src/Hexalith.Parties/Queries/PartyIdentityQueryService.cs) |
| **EventStore protection surface** | `InteractionPayloadProtectionService` requires 12 provider methods across `IInteractionOccurrenceKeyProvider` (4) and `IInteractionProtectionBindingProvider` (8), plus Platform's 234-case `EXT-SECRETS-1` cohort (`0 of 234` drivers built) and 41-case Phase 0 plan (`0` run). | [InteractionPayloadProtectionService.cs](../../../../eventstore/src/Hexalith.EventStore.PayloadProtection/InteractionPayloadProtectionService.cs), [live dependency review](../reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md) |

### Binding invariants preserved

- **Infrastructure neutrality (`AD-1`, `AD-16`, Hexalith policy):** Domain modules stay free of direct database, ORM, cloud, or LLM provider SDK dependencies; all storage/vault/secret plumbing lives behind Platform-composed Dapr boundaries (`Dapr.Workflow` in `Hexalith.Agents.Server` remains the sole direct Dapr SDK reference).
- **Zero silent security weakening:** Every deferred `RQ-R2` capability (Legal Hold, Audit Export, bulk deletion, post-erasure Parties history, `DualControlV1`) remains strictly fail-closed in code until its own contract is committed and qualified.
- **Immutable FR-24 audit trace & deterministic replay (`AD-2`, `AD-3`, `AD-29`, `AD-30`):** Pure aggregates, tenant isolation, two-stage safety (`AD-20`), cost/rate/capacity caps (`AD-21`, `AD-24`), and trusted-envelope replay (`AD-30`) remain unchanged.
- **Non-goals for this design:** No tools, MCP/CLI exposure, A2A agents, long-term memory (`AD-19`), AWS dependencies, dedicated HSM procurement, or retroactive modification of historical December 8/25 evidence logs.

## Options considered

| Option | Strengths | Costs and risks | Constraint fit |
| --- | --- | --- | --- |
| **Frozen Baseline (Dec 25 Option A/C)** | Zero spec/code churn; preserves original FR-34 and AD-16–28 verbatim. | Indefinitely unshippable; zero revenue/user feedback; local tests accumulate behind permanent HTTP 503 refusals. | Fails shippable V1 goal. |
| **Option 1: Per-Interaction DEK Store + WORM Quarantine *(+ Opt 4)*** | Keeps `hexalith-pdenc-v2` and FR-34 intact; eliminates HSM epoch rewrapping; boring ACID Postgres + Scaleway Object Lock (~€30–€80/mo); fixes Parties 31-day backup math. | Still requires cross-repo EventStore (12-method interface) + Platform Dapr custody component + new protection test suite (~4–7 weeks); `< 7d` backup window is not adversarial-root-proof. | Runner-up if in-stream EventStore encryption is mandatory. |
| **Option 2: Zero-Backup 3-AZ DEK Quorum *(+ Opt 4)*** | Eliminates backup-revival window completely without HSMs (~€60–€150/mo). | Zero backup net means one solo-operator error or 3-AZ loss permanently wipes all active encrypted payloads; high 3-AZ ops toil; still fails FIPS 140-3 HSM audits. | Rejected for solo-maintainer operational risk. |
| **Option 3a: Ephemeral Automatic-Only *(+ Opt 4)*** | Fastest live pilot (~1–2 weeks); €0 extra infra; zero retained sensitive content. | Drops Confirmation mode (human approval/edit/regenerate) and Agents-side retention of unposted drafts. | Useful as an optional internal Milestone 1 checkpoint inside 3b. |
| **Option 3b + Option 4 *(Chosen)*** | Smallest blast radius (9 Agents `.cs` files); solves append-only vs. GDPR erasure cleanly; supports Automatic + Confirmation V1; ~€15–€50/mo; leaves EventStore `PayloadProtection` intact for future modules. | Requires formal PRD amendment (FR-34, §9, §11); introduces two-store content-first write + orphan GC + HMAC integrity checks; bounded `B <= 7d` vault backup horizon; `SoloOperatorV1` is SaaS/SMB posture, not dual-control notary compliance. | **Best overall fit** for solo maintainer, budget, and clean event sourcing. |

## Proposed solution

### Target component topology

```mermaid
flowchart TD
    UI["FrontComposer UI / Public API"] --> Filter["Operation-Family Availability Filter"]
    Filter --> Server["Hexalith.Agents.Server (Orchestrators + Dapr Workflow)"]
    Server --> ES["Hexalith.EventStore (100% Content-Free Streams + HMAC Digests)"]
    Server --> Dapr["Platform Dapr Boundary (EXT-HOST-BASE-1)"]
    Dapr --> Vault["Dapr Content Vault Binding (EXT-CONTENT-VAULT-1)"]
    Vault --> VaultDB["Tenant-Encrypted Mutable Content Vault (B <= 7d Backups)"]
    Dapr --> Secrets["Operational OpenBao 2.6.2 (EXT-SECRETS-BASE-1: HMAC, DigestKey, Provider Secrets)"]
    Dapr --> Parties["Hexalith.Parties (EXT-PARTIES-IDENTITY-1: Live Branch B + Current Human)"]
    Dapr --> Conv["Hexalith.Conversations (EXT-CONV-AI-1: Seams 1-6)"]
    Dapr --> Prov["Inference Bureau Adapter (EXT-PROVIDER-1) + Safety + Tokenizer"]
    Dapr --> Spool["Durable Content-Free Security Audit Spool"]
```

### 1. Claim-Check Content Vault Architecture (`Option 3b`)

- **Core invariant (`INV-CV-1 — Content-Free EventStore`):** Agents EventStore events, snapshots, broker messages, and Dapr Workflow history never contain raw or encrypted Conversation prompts, Context snapshots, generated outputs, or edited proposal text.
- **Reference contract:** Evolve [ProtectedContentReference.cs](../../../src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs) (or introduce sibling `ContentBlobReference`) carrying:
  - `TenantId`
  - `AgentInteractionId`
  - `ContentBlobId` (deterministic ULID / AD-29 hash derived from `(TenantId, AgentInteractionId, Purpose, VersionOrdinal)`)
  - `Purpose` (`CallerPrompt`, `ContextSnapshot`, `GeneratedOutput`, `EditedProposalVersion`, `GenerationFailureBody`)
  - `ContentDigest` (HMAC-SHA-256 over canonical content bytes using the tenant's operational `DigestKey`)
  - `DigestKeyVersion` (retained indefinitely in `EXT-SECRETS-BASE-1` per AD-22 so historical digest verification survives key rotation)
- **Agents code scope (exact 9 files currently referencing `ProtectedContent`):**
  1. `src/Hexalith.Agents.Contracts/ConversationAgentState/InteractionPermit.cs` — replace `ProtectedContent Request` with `ContentBlobReference RequestRef`.
  2. `src/Hexalith.Agents.Contracts/AgentInteraction/AutomaticInteractionFact.cs` — replace `ProtectedContent? Output` with `ContentBlobReference? OutputRef`.
  3. `src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs` — align fields with `ContentBlobId`, `Purpose`, `ContentDigest`, `DigestKeyVersion`.
  4. `src/Hexalith.Agents.Contracts/AgentInteraction/AutomaticInteractionRejectionReason.cs` — add/align `ContentReferenceRequired` (keeping wire-compatible enum ordinals per FR-23!).
  5. `src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.Automatic.cs` — validate `OutputRef` tenant/interaction/digest invariants purely without handling raw bytes.
  6. `src/Hexalith.Agents.Server/Ports/AutomaticInteractionIntakeRequest.cs` & `AutomaticInteractionEffectResult.cs` — carry transient plaintext only inside the Server orchestrator boundary; emit `ContentBlobReference` to aggregates.
  7. `src/Hexalith.Agents.Server/Application/Workflows/WorkflowExecutionState.cs` & `InteractionOutboxRecoveryOrchestrator.cs` — propagate `ContentBlobReference` (already reference-only under AD-27).
- **Platform Content Vault Port (`EXT-CONTENT-VAULT-1`):**
  - Agents Server defines a provider-neutral port `IAgentContentVault` implemented in `EXT-HOST-BASE-1` over a Dapr binding/state component (`bindings.hexalithcontentvault/v1` or Dapr State Store with tenant-keyed envelope encryption at rest):
    - `PutStagingAsync(TenantId, InteractionId, ContentBlobId, Ciphertext/Bytes, Digest, StagingTtl, ct)` — idempotent by `(TenantId, ContentBlobId, Digest)`; conflicting digest at same ID rejects.
    - `CommitAsync(TenantId, InteractionId, ContentBlobId, RetentionPolicy, ct)` — transitions blob from short staging TTL (e.g. 1 hour) to interaction retention lifetime (e.g. proposal lifetime or configured retention days).
    - `ReadAsync(TenantId, InteractionId, ContentBlobId, ct)` — returns `Readable(Bytes)`, `Erased(TombstoneMetadata)`, `Expired`, `NotFound`, or `Unavailable`. Server **always** recomputes `HMAC(DigestKey[version], Bytes)` and fails closed (`ContentIntegrityMismatch`) if it does not equal the EventStore `ContentDigest`.
    - `EraseByInteractionAsync(TenantId, InteractionIds[], DeletionRequestId, ct)` — single ACID `DELETE` of matching content rows + `INSERT` of content-free erasure receipt (`TenantId`, `InteractionId`, `DeletedAt`, `DeletionRequestId`), returning deterministic per-interaction receipts.
    - `EraseByConversationAsync(TenantId, ConversationId, DeletionSignalId, ct)` — resolves interaction IDs from Agents' content-free directory and calls `EraseByInteractionAsync`.
    - `AttestHealthAsync(ct)` — startup and periodic liveness check (write canary blob, verify encrypted-at-rest + round-trip digest equality, delete canary, verify `Erased` outcome) replacing the no-op-vulnerable EventStore hook check for `RQ-R1`.

### 2. Cross-Repository Contract Diffs (`Option 4`)

| Repository | Exact contract change | Existing assets preserved |
| --- | --- | --- |
| **`Hexalith.Agents`** | 1. Amend `FR-34`, `AD-14`, `AD-22`, and §9 via PRD/Spine update to define the Content Vault boundary for `RQ-R1` while preserving `EXT-PROTECTION-1` for `RQ-R2` if ever required.<br>2. Replace global 4-record check in [AgentDependencyAvailabilityFilter.cs](../../../src/Hexalith.Agents.Server/Api/AgentDependencyAvailabilityFilter.cs) with per-operation-family seam checks aligned to `OperationGateMatrix`.<br>3. Add `AssuranceProfile` (`SoloOperatorV1` \| `DualControlV1`) to readiness & decision contracts.<br>4. Refactor the 9 `ProtectedContent` files to `ContentBlobReference` + `IAgentContentVault`.<br>5. Complete `NC-5.3-PLATFORM-CATALOG-SCOPE` migration and finalize `EXT-PROVIDER-1` (`InferenceBureauHttpAdapter`) live manifest.<br>6. Replace unconditional `PayloadProtectionUnavailable` in [AgentLaunchReadinessPolicy.cs](../../../src/Hexalith.Agents/Agent/AgentLaunchReadinessPolicy.cs) with a verified `IAgentContentVault` attestation input **only after** the PRD FR-34 amendment lands. | All 8,586 unit/domain/UI tests, pure aggregates, trusted-envelope HMAC/replay, content-free denial spool contracts, and `RQ-R2` fail-closed guards. |
| **`Hexalith.Parties`** | Split `EXT-PARTIES-1` into:<br>• **`EXT-PARTIES-IDENTITY-1`:** Branch B Organization `hexa` Party + live `Human` classification/liveness + active `PartyId -> AuthenticatedHumanActorId` binding. In [PartyIdentityQueryService.cs](../../../../parties/src/Hexalith.Parties/Queries/PartyIdentityQueryService.cs#L115-L134), decouple live `ResolveAsync` from `IIdentityHistoryCustody` when `RequireHistoryCustodyForLiveResolution = false` (or under `EXT-PARTIES-IDENTITY-1` contract).<br>• **`EXT-PARTIES-HISTORY-CUSTODY-1`:** Keep `ResolveAtAsync` (`L173–335`) strictly fail-closed until `RQ-R2`. | Branch B immutable ID verification, create-only provisioning, tenant isolation, `ResolveAtAsync` strict fail-closed custody guard, and all 3,694 local tests. |
| **`Hexalith.Platform`** | 1. Split `EXT-SECRETS-1` into **`EXT-SECRETS-BASE-1`** (existing OpenBao 2.6.2 Provider credentials, `DigestKey`, HMAC profile, replay trust) and **`EXT-SECRETS-CUSTODY-1`** (v21/v23 deletion signing, export-key delivery; deferred to `RQ-R2`).<br>2. Split `EXT-HOST-1` into **`EXT-HOST-BASE-1`** (Agents DomainService + UI composition, EventStore, Dapr Workflow, replay admission, durable denial spool, and Dapr Content Vault binding) and **`EXT-HOST-GOVERNANCE-1`** (v21/v23 `GovernanceScopeGuard` / compromise registrar; deferred to `RQ-R2`).<br>3. Provision dedicated PostgreSQL Content Vault table with encryption at rest and `<= 7d` backup cap + optional off-node EventStore/Vault backup target on Scaleway. | Existing OpenBao 2.6.2 installation, HMAC/inventory services, 2,184 local tests, and Platform MVP scope. |
| **`Hexalith.Conversations`** | Qualify `EXT-CONV-AI-1` Seams 1–5 + Seam 6 (approved-deletion outbox) against `EXT-HOST-BASE-1` and a Content-Vault-backed deletion receiver. Deliver `EXT-CONV-UI-1` (or allow API/Admin-first `RQ-R1` pilot before UI slot contribution). | All six seams and 3,191 local tests. |
| **`Hexalith.EventStore`** | No Agents `RQ-R0`/`RQ-R1` blocker. Retain `Hexalith.EventStore.PayloadProtection` intact as an optional platform capability for future modules or `RQ-R2`; no Phase 0 run required for Agents `RQ-R1`. | Existing `hexalith-pdenc-v2` engine, verifier, and 41-case plan remain intact and untouched. |

### 3. Explicit `AssuranceProfile` and Staged Release Profiles

| Release Profile | Required `EXT-*` Seams | Required `OD-*` Decisions | Active Assurance Profile | Explicitly Disabled (Fail-Closed) |
| --- | --- | --- | --- | --- |
| **`RQ-R0`** *(Operational Control Plane)* | `EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1` | `OD-RELEASE-RECORDER-SCOPE-1`, `OD-DAPR-SECURITY-1` | `SoloOperatorV1` *(or `DualControlV1`)* | All content-bearing execution, `Call hexa`, proposals, holds, exports |
| **`RQ-R1`** *(Shippable Conversational V1 — `SingleNodePilot`)* | `RQ-R0` + `EXT-CONV-AI-1`, `EXT-PROVIDER-1` (`retry budget = 0`), `EXT-TOKEN-1`, `EXT-SAFETY-1`, `EXT-TOPOLOGY-1` + `EXT-CONTENT-VAULT-1` *(for `RQ-R1b`; omitted in optional ephemeral `RQ-R1a`; `EXT-CONV-UI-1` gates Conversation UI trigger)* | `RQ-R0` + `OD-CONVERSATION-APPEND-FINALITY-1` *(Product choices for `OD-RATE-CONCURRENCY-CONSUMPTION-1`, `OD-INITIAL-OUTPUT-SAFETY-STATUS-1`, `OD-PRD-OQ18`, `OD-PRD-OQ23`, `OD-PRD-OQ31`, and `RQ-R1b` `OD-RETENTION-EXPIRY-AUTHORITY-1` resolved 2026-12-26)* | `SoloOperatorV1` *(audited release manifest verified at startup)* | `LegalHold`, `AuditExport` (`EXT-EXPORT-STORE-1`), `ClassUtcRange` / bulk human deletion, `EXT-PARTIES-HISTORY-CUSTODY-1`, `EXT-PROTECTION-1`, `DualControlV1`, Provider retries (`budget = 0`) |
| **`RQ-R2`** *(Regulated Enterprise Governance)* | `RQ-R1` + `EXT-EXPORT-STORE-1`, `EXT-PARTIES-HISTORY-CUSTODY-1`, `EXT-HOST-GOVERNANCE-1`, `EXT-SECRETS-CUSTODY-1` *(+ `EXT-PROTECTION-1` if in-stream encryption required)* | Remaining ~13 hold/export/bulk-deletion `OD-*` records | `DualControlV1` *(mandatory distinct human actors)* | None |

## Integration and data flows

### Flow 1: Content-first write, HMAC verification, and crash-safe proposal / reply flow

```mermaid
sequenceDiagram
    participant Caller as Caller / Approver
    participant Server as Agents.Server (Orchestrator)
    participant Secrets as OpenBao (EXT-SECRETS-BASE-1)
    participant Vault as Content Vault (EXT-CONTENT-VAULT-1)
    participant ES as EventStore (Content-Free)
    participant Prov as Safety + Inference Bureau

    Caller->>Server: Call hexa / Edit proposal (authenticated, tenant-scoped)
    Server->>Secrets: Resolve current Tenant DigestKey version
    Server->>Vault: PutStagingAsync(TenantId, InteractionId, BlobId, bytes, HMAC, TTL=1h)
    Vault-->>Server: Stored(BlobId, Digest)
    Server->>ES: Append command carrying ContentBlobRef(BlobId, Digest, KeyVer) only
    ES-->>Server: Committed(Revision)
    Server->>Vault: CommitAsync(TenantId, InteractionId, BlobId, RetentionTtl)
    Note over Server,Vault: Crash before ES append -> 1h StagingTtl sweeps orphan blob.<br/>Crash after ES append -> Recovery promotes BlobId idempotently.
    Server->>Vault: ReadAsync(TenantId, InteractionId, BlobId)
    Vault-->>Server: Readable(bytes)
    Server->>Server: Recompute HMAC(DigestKey[KeyVer], bytes) == ES.ContentDigest
    Note over Server: Any digest mismatch fails closed (ContentIntegrityMismatch)
    Server->>Prov: Pre-Provider Safety -> Tokenizer -> Inference Bureau -> Output Safety
    Server->>Vault: PutStagingAsync(OutputBlobId, outputBytes, OutputDigest)
    Server->>ES: Append ProposalVersionCreated / ReadyToPost with OutputBlobRef only
```

### Flow 2: Conversation-approved deletion and typed `Erased` replay

```mermaid
sequenceDiagram
    participant Conv as Conversations (Seam 6 Outbox)
    participant Server as Agents.Server Deletion Handler
    participant ES as EventStore (Content-Free)
    participant Vault as Content Vault (EXT-CONTENT-VAULT-1)
    participant Proj as Content-Bearing Projections

    Conv->>Server: ConversationApprovedDeletion(SignalId, TenantId, ConversationId)
    Server->>ES: Resolve affected InteractionIds + record DeletionAccepted
    Server->>Vault: EraseByInteractionAsync(TenantId, InteractionIds[], SignalId)
    Vault-->>Server: Per-Interaction ErasureReceipt[] (ACID DELETE + Tombstone)
    Server->>Proj: Purge content-bearing projection rows (proposal-detail, proposal-version-history, etc.)
    Proj-->>Server: PurgeConfirmed
    Server->>ES: Append DeletionCompleted(SignalId, Receipts)
    Server->>Conv: DeletionSignalAccepted(SignalId, SourceRevision, ProtectedDeletionRevision)
    Note over ES,Vault: EventStore replays 100% cleanly without decryption.<br/>Any future Vault ReadAsync(BlobId) returns typed Erased.
```

### Flow 3: `SoloOperatorV1` decision recording (`OD-RELEASE-RECORDER-SCOPE-1` — simplified 2026-12-26)

- Per the landed [2026-12-26 Staged V1 Scope Amendment](../scope-amendment-2026-12-26-staged-v1-claim-check.md), under `AssuranceProfile = SoloOperatorV1` (`RQ-R0` and `RQ-R1`), versioned product/architecture decisions and readiness observations are recorded directly via a simple audited release manifest / config record verified at startup (avoiding building the multi-stream `ArchitectureDecisionCatalog` quorum state machine, hardware-key bootstrap protocol, and external WORM bucket for one operator).
- Every resulting decision and `LaunchReadinessRecord` permanently stamps `AssuranceProfile = SoloOperatorV1`. When an environment later upgrades to `DualControlV1` (`RQ-R2`), the full multi-signer `ArchitectureDecisionCatalog` + `ArchitectureDecision:BootstrapRecorderScope` protocol applies, requiring `recorder.AuthenticatedHumanActorId != every approver actor` and automatically rejecting `SoloOperatorV1`-only approvals for `R2` gates.

## Operational and security posture

- **Tenant isolation & authorization:** Every Content Vault key is strictly prefixed and partitioned by `TenantId`; queries verify embedded `TenantId` and `InteractionId` before returning bytes (never trusting caller-supplied blob keys). All FR-33 roles, fresh tenant-access grants, and trusted-envelope HMAC replay checks remain unchanged.
- **Data classification & tamper resistance:** Sensitive text is encrypted at rest inside the Content Vault (AES-256-GCM with tenant KEK or database/volume encryption + per-tenant key wrapping) and **never** enters EventStore events, snapshots, Dapr Workflow history, logs, telemetry, or HTTP error bodies. Every read recomputes the keyed HMAC digest against the immutable EventStore event so a corrupted or tampered vault row fails closed.
- **Deterministic vs. probabilistic AI boundary:** All authorization, tenant isolation, context-budget measurement (`EXT-TOKEN-1`), cost reservation (`AD-21`), capacity admission (`AD-24`), and safety verdicts (`EXT-SAFETY-1`, `AD-20`) remain deterministic, fail-closed gates surrounding the probabilistic `InferenceBureauHttpAdapter` call. Conversation context stays untrusted data (`FR-31`); no tool invocation or autonomous side effects exist (`AD-19`).
- **Backup & erasure disclosure (honest bounds):**
  - Active deletion removes sensitive text from the Content Vault and projections immediately (`Erased` on all subsequent reads).
  - Content Vault backups are strictly capped at **`B <= 7 days`** (physical expiry well inside GDPR's 30-day window). Restoring a vault backup is quarantined against the EventStore `DeletionCompleted` tombstone log so deleted interaction blobs are purged before opening traffic.
  - **Explicitly outside `RQ-R1` threat model:** Instant physical zeroization against an adversarial root administrator extracting raw `< 7d` vault backups offline, and FIPS 140-3 Level 3 hardware-enclave custody. Those remain `RQ-R2` capabilities.
- **NFR-11 recovery posture on `192.168.1.30`:** To meet NFR-11 (RPO 0, 15-minute recovery) honestly, pair `192.168.1.30` with an off-node Scaleway Managed PostgreSQL / Object Storage backup target for EventStore and the Content Vault — OR explicitly tag `RQ-R1` as `SingleNodePilot` with documented host-loss RPO/RTO rather than claiming multi-site resilience on one node.

## Rollout and risks

### Phased rollout

1. **Stage 0 — Governance & Contract Landing (Week 1):** Land PRD amendment (`bmad-agent-pm` for FR-34/§9/§11), re-slice backlog (`bmad-agent-po`), record owner commitments for unbundled seams (`EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1`, `EXT-CONTENT-VAULT-1`), and settle the 5 core `RQ-R1` open decisions.
2. **Stage 1 — `RQ-R0` Live Operational Control Plane (Weeks 2–3):** Land Parties ~20-line live-identity split, per-family `AgentDependencyAvailabilityFilter`, `NC-5.3` platform catalog migration, and qualify `EXT-HOST-BASE-1` + `EXT-SECRETS-BASE-1` + `EXT-PARTIES-IDENTITY-1` live. Content execution stays disabled.
3. **Stage 2 — Content Vault & V1 Seams (Weeks 4–6):** Build Dapr Content Vault binding in Platform; refactor the 9 Agents `ProtectedContent` files to `ContentBlobReference` + `IAgentContentVault` + startup/periodic attestation; commit and qualify `EXT-PROVIDER-1` (Inference Bureau), `EXT-TOKEN-1`, `EXT-SAFETY-1`, and `EXT-CONV-AI-1` (optionally verifying `3a` Automatic-only checkpoint first).
4. **Stage 3 — `RQ-R1` Conversational V1 Launch (Weeks 7–8):** Run focused Level 4/5 qualification (Automatic reply, Confirmation edit/regenerate/approve/post, safety refusal, cost/rate caps, Conversation deletion -> `Erased`, EventStore content sweep proving zero sensitive text in streams, and NFR-11 restore drill). Flip `RQ-R1 = READY` for authorized pilot/SaaS tenants.
5. **Stage 4 — `RQ-R2` Regulated Enterprise (Deferred until funded & staffed):** Add Legal Hold, Audit Export (`EXT-EXPORT-STORE-1`), post-erasure Parties history, `DualControlV1`, and multi-site HA/HSM only when customer contracts justify the spend and second-person staffing.

**Rollback trigger & mechanism:** Because existing fail-closed guards (`AgentLaunchReadinessPolicy`, `AgentDependencyAvailabilityFilter`) stay active until Stage 3 qualification passes, any defect in Stage 1–2 reverts cleanly via standard tenant kill switch (`TenantKillSwitch:PullContainment`) or reverting `IAgentContentVault` availability (immediately returning `PayloadProtectionUnavailable` / HTTP 503 with zero plaintext leakage).

### Top risks and mitigations

| Risk | Severity | Mitigation |
| --- | --- | --- |
| **Orphaned blobs in Content Vault on crash before EventStore append** | Medium | Mandatory short `StagingTtl` (1 hour) on `PutStagingAsync`; only EventStore-committed `BlobId`s are promoted via idempotent `CommitAsync`. |
| **Accidental sensitive text serialized into EventStore or Workflow state** | High | Automated CI + Level 4 **EventStore Content Sweep** test asserting every persisted event, snapshot, and workflow history entry contains zero canary plaintext or inline protected payload envelopes. |
| **Vault restore reviving erased drafts within the `<= 7d` backup window** | Medium | Mandatory restore script replays EventStore `DeletionCompleted` tombstones against the restored Content Vault before opening traffic, plus hard `B <= 7d` backup retention cap. |
| **Commercial over-claiming (`SoloOperatorV1` misread as regulated dual-control)** | High | Machine-readable `AssuranceProfile = SoloOperatorV1` rendered visibly on FR-30 readiness UI and exported readiness manifests; `RQ-R2` gates remain visibly `Disabled / Deferred`. |
| **Remaining uncommitted non-custody seams (`EXT-TOKEN-1`, `EXT-SAFETY-1`, `EXT-CONV-UI-1`) stall `RQ-R1`** | Medium | Start `EXT-PROVIDER-1` pin + `EXT-TOKEN-1` + `EXT-SAFETY-1` in parallel during Stage 1; allow API/Admin-first `RQ-R1` launch if `EXT-CONV-UI-1` lags behind backend seams. |

### Sign-off ownership

| Approver | Area | Status |
| --- | --- | --- |
| **Project Owner** | Target architecture direction (`Option 3b + Option 4`), budget, `SoloOperatorV1` posture | **Approved** (2026-12-25 `apply recommended`) |
| **Product (`bmad-agent-pm`)** | Formal PRD amendment to FR-34, §9, §11, and §13 (`RQ-R0`/`R1`/`R2`) | **Landed** (2026-12-26 — [scope-amendment-2026-12-26-staged-v1-claim-check.md](../scope-amendment-2026-12-26-staged-v1-claim-check.md)) |
| **Product Owner (`bmad-agent-po`)** | Ticket tree re-slicing into `RQ-R0` and `RQ-R1` stories | Pending (after PRD update) |
| **Module Maintainers (Platform, Parties, Conversations, Agents)** | Complete 9-field owner commitments for unbundled seams (`EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1`, `EXT-CONTENT-VAULT-1`, `EXT-PROVIDER-1`, `EXT-TOKEN-1`, `EXT-SAFETY-1`) | Pending (Stage 0–2) |

## Cost and effort

- **Ongoing infrastructure cost (non-AWS EU / Scaleway):**
  - `RQ-R0` and optional `RQ-R1a` (Ephemeral Automatic-only, `SingleNodePilot`): **€0 incremental** (reuses existing node `192.168.1.30` and OpenBao 2.6.2; no Content Vault or external WORM bucket required under simplified `SoloOperatorV1`).
  - `RQ-R1b` (Option 3b Claim-Check Content Vault): **€0 incremental** on `SingleNodePilot` (encrypted local PostgreSQL table on `192.168.1.30` with `B <= 7d` backups), or **`[ASSUMPTION: ~€15–€50/month]`** when upgraded to `OffNodeResilient` (managed Scaleway PostgreSQL + off-node backups for host-loss SLA).
  - Variable LLM spend (`EXT-PROVIDER-1` Inference Bureau) remains hard-capped per tenant and per call under existing `FR-32` / `AD-21` budgets and rate limits.
- **Estimated engineering effort (solo maintainer):**
  - Stage 0 (PRD/Spine/Register amendments + 5 `OD-*` resolutions): `[ASSUMPTION: ~1 week]`.
  - Stage 1 (`RQ-R0` Parties split, filter unbundling, `NC-5.3`, live Base Host/Secrets qualification): `[ASSUMPTION: ~1.5–2 weeks]`.
  - Stage 2 (Dapr Content Vault + 9-file Agents refactor + `EXT-PROVIDER-1` / `EXT-TOKEN-1` / `EXT-SAFETY-1` / `EXT-CONV-AI-1`): `[ASSUMPTION: ~2.5–3 weeks]`.
  - Stage 3 (`RQ-R1` Level 4/5 qualification + NFR-11 restore drill): `[ASSUMPTION: ~1–2 weeks]`.
  - **Total to shippable `RQ-R1`:** `[ASSUMPTION: ~6–8 weeks]` — compared to an unbounded timeline and tens of thousands of EUR/year under the frozen HSM custody design.

## Open questions

| # | Question / Blocking Item | Owner | Status / Needed by |
| --- | --- | --- | --- |
| **OQ-SD-1** | Core `RQ-R1` open decisions (`OD-RELEASE-RECORDER-SCOPE-1`, `OD-DAPR-SECURITY-1`, `OD-RATE-CONCURRENCY-CONSUMPTION-1`, `OD-INITIAL-OUTPUT-SAFETY-STATUS-1`, `OD-CONVERSATION-APPEND-FINALITY-1`, `OD-PRD-OQ18`, `OD-PRD-OQ23`, `OD-PRD-OQ31`). | Project Owner / Product + Architecture | **Product decisions resolved 2026-12-26** (`SoloOperatorV1` audited release manifest, concurrency before rate with no rate consumption, `SafetyFailed`, whole-history fail-closed, OQ-23 Option b, non-protected Agent Instructions, `retry budget = 0`). Still open for engineering: `OD-DAPR-SECURITY-1` (current Builds/Dapr `1.19.x`) and `OD-CONVERSATION-APPEND-FINALITY-1` (`OQ-36`). |
| **OQ-SD-2** | NFR-11 topology posture for `RQ-R1`. | Project Owner / Platform Maintainer | **Resolved 2026-12-26:** `RQ-R1` explicitly declares **`SingleNodePilot`** on `192.168.1.30` (upgradeable to off-node EU managed Postgres / `OffNodeResilient` without contract changes). |
| **OQ-SD-3** | Content Vault retention duration for `RQ-R1b` proposals. | Product (`bmad-agent-pm`) | **Resolved 2026-12-26:** **30-day** post-terminal Content Vault retention with deterministic TTL purge + tombstone receipt (resolving `OQ-35` for `RQ-R1b`), while keeping content-free EventStore FR-24 audit for **365+ days**. |
| **OQ-SD-4** | `RQ-R1` launch sequence (`3a` vs. `3b`) and `EXT-CONV-UI-1` gating. | Product (`bmad-agent-pm`) + PO (`bmad-agent-po`) | **Resolved 2026-12-26:** Optional **`RQ-R1a` (Ephemeral Automatic-only)** checkpoint allowed before **`RQ-R1b` (Confirmation + Automatic with Content Vault)**; API/Admin-first `RQ-R1` qualification permitted before `EXT-CONV-UI-1`. |
| **OQ-SD-5** | Select concrete implementations and owners for the remaining uncommitted `RQ-R1` seams: `EXT-TOKEN-1` (tokenizer library/service matching Inference Bureau's selected model) and `EXT-SAFETY-1` (versioned content-safety classifier/policy service). | Agents Runtime Maintainer + Security | **Open** — needed by Stage 2 |
