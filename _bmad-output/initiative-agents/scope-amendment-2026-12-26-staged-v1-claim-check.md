---
title: 'Staged V1 scope amendment — Claim-Check Content Vault, SoloOperatorV1, and RQ-R0 / RQ-R1 / RQ-R2'
type: 'scope-decision'
status: 'approved-applied'
created: '2026-12-26'
updated: '2026-12-26'
supersedes:
  - advanced-custody-withdrawal-2026-12-08.md
sources:
  - advanced-custody-withdrawal-2026-12-08.md
  - reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md
  - reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md
  - launch-readiness-register.md
  - external-dependency-register.md
  - ../../docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md
  - solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md
  - prd-agents-2026-06-23/prd-agents-2026-06-23.md
---

# Staged V1 scope amendment — Claim-Check Content Vault, SoloOperatorV1, and RQ-R0 / RQ-R1 / RQ-R2

**Approved and applied 2026-12-26** (`apply recommended` by the Project Owner). This scope decision supersedes [advanced-custody-withdrawal-2026-12-08.md](advanced-custody-withdrawal-2026-12-08.md) for active Hexalith Agents delivery and lands the corresponding normative PRD update in [prd-agents-2026-06-23.md](prd-agents-2026-06-23/prd-agents-2026-06-23.md). It replaces the indefinitely stalled monolithic `RQ-1` launch posture with three honest, independently qualifiable release profiles while keeping every regulated enterprise capability strictly fail-closed until funded and staffed.

## 1. Strategic decision and four pragmatic cuts

The December 25 dependency and custody reviews confirmed that the original monolithic `RQ-1` contract is structurally unreachable under the project's actual constraints (one human maintainer, one Kubernetes node `192.168.1.30`, AWS excluded, €0 HSM budget). Adopting [ADR-0001](../../docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md) (**Option 3b + Option 4**) with four anti-over-engineering cuts establishes a solo-operable path to shippable conversational `hexa`:

1. **Staged release profiles (`RQ-R0` → `RQ-R1` [`RQ-R1a` / `RQ-R1b`] → `RQ-R2`):**
   - **`RQ-R0` (Live Operational Control Plane):** Live tenant `hexa` provisioning and setup, platform Provider catalog and tenant enablement (`NC-5.3`), live EventStore/Dapr host, OpenBao HMAC/secrets, trusted-envelope replay admission, durable content-free denial spool, and live Branch B `hexa` Party identity (`EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1`). All content-bearing execution remains disabled.
   - **`RQ-R1a` (Optional Ephemeral Automatic-Only Checkpoint — €0 extra storage):** Optional fast validation step inside `RQ-R1`. `hexa` answers in Automatic mode and immediately discards prompt, context, and generated output bytes from memory after posting to Conversations. Zero sensitive content enters EventStore, Dapr Workflow history, or any Agents store (`EXT-CONTENT-VAULT-1` not required for `RQ-R1a`).
   - **`RQ-R1b` (Shippable Conversational V1 — Automatic + Confirmation):** Full core V1 experience — Automatic and Confirmation replies (proposal creation, editing, regeneration, approval, rejection, abandonment, expiry, and posting), two-stage Content Safety Policy, tokenizer measurement, Inference Bureau provider (`EXT-PROVIDER-1`), hard cost/rate/concurrency caps, and Conversation-approved deletion cleanup — backed by the **Claim-Check Content Vault** (`EXT-CONTENT-VAULT-1`). EventStore streams and Dapr Workflow history stay **100% content-free** (`ContentBlobReference` + keyed HMAC `ContentDigest` + `DigestKeyVersion`). Backend/API + Admin UI qualification may complete before Conversation UI trigger integration (`EXT-CONV-UI-1`), which gates the Conversation-surface **Call hexa** button.
   - **`RQ-R2` (Regulated Enterprise Governance — parked and fail-closed):** Legal Hold, encrypted Audit Export (`EXT-EXPORT-STORE-1`), `ClassUtcRange` and human-origin `ExactConversation` bulk deletion, 365-day post-erasure Parties history custody (`EXT-PARTIES-HISTORY-CUSTODY-1`), advanced host/secrets deletion signing (`EXT-HOST-GOVERNANCE-1`, `EXT-SECRETS-CUSTODY-1`), in-stream EventStore payload protection (`EXT-PROTECTION-1`, if ever required), and mandatory `DualControlV1`. Remains disabled, fail-closed, and unscheduled until customer demand funds dedicated infrastructure and a second human operator.
2. **Simplified `SoloOperatorV1` decision recording (no premature `ArchitectureDecisionCatalog` ceremony):**
   - Every readiness and decision record stamps an explicit `AssuranceProfile` (`SoloOperatorV1` | `DualControlV1`), displayed visibly on FR-30 readiness surfaces.
   - Under `SoloOperatorV1` (permitted for `RQ-R0` and `RQ-R1`), versioned product/architecture decisions and readiness records are recorded through a simple audited release manifest / configuration record verified at startup rather than building the multi-stream `ArchitectureDecisionCatalog` cryptographic quorum state machine, `PendingCatalog` union logic, hardware-key bootstrap protocol, or external WORM bucket for one operator.
   - Full multi-signer `ArchitectureDecisionCatalog` and distinct-human separation of duties apply strictly under `DualControlV1` (`RQ-R2`). `SoloOperatorV1` approvals are automatically rejected if an environment upgrades to `DualControlV1`.
3. **Provider retry budget fixed to `0` in `RQ-R1`:**
   - Every `RQ-R1` Provider invocation is strictly at-most-once (`retry budget = 0`). Confirmed transient failures return `GenerationFailed`, and callers or Approvers retry manually. This removes the distributed allocator-fencing retry protocol (`OD-CAPACITY-RETRY-AUTHORITY-1` / `OQ-37`) from the `RQ-R1` critical path while retaining it for `RQ-R2` or future opt-in retry enablement.
4. **30-day Content Vault retention + honest `SingleNodePilot` topology posture:**
   - In `RQ-R1b`, mutable sensitive text in the Content Vault is retained for **30 days** after the terminal proposal, posting-record, or call commit and automatically purged on expiry via deterministic vault TTL + content-free tombstone receipt (resolving `OQ-35` for `RQ-R1b` vault content). Active deletion removes vault rows and content-bearing projections immediately; vault backups are hard-capped at **`B <= 7 days`** with mandatory tombstone-replay restore quarantine before reopening traffic. Content-free EventStore FR-24 audit traces remain retained for **365+ days** (configuration audit for tenant lifetime + 365 days).
   - `RQ-R1` explicitly declares **`SingleNodePilot`** topology on `192.168.1.30`: EventStore RPO 0 and 15-minute recovery apply across process, container, and Dapr restarts, while full-host loss carries documented pilot RPO/RTO until upgraded to an off-node EU managed database/backup target (`OffNodeResilient`).

## 2. Settled Product decisions and confirmed defaults (2026-12-26)

To prevent downstream implementation stalls, the Project Owner settled the following `RQ-R1` open decisions and overdue PRD §8.1 (`A-26`) provisional defaults in the same PRD update:

| Item | Settled `RQ-R0` / `RQ-R1` Product Decision | Effect on `RQ-R2` |
| --- | --- | --- |
| `OD-RELEASE-RECORDER-SCOPE-1` (`OQ-33`) | Resolved for `RQ-R0`/`RQ-R1` under `SoloOperatorV1`: simple audited release manifest / versioned config record verified at startup; no second human fabricated. | Multi-signer `ArchitectureDecisionCatalog` + distinct-human recorder/approver separation remains mandatory for `DualControlV1` (`RQ-R2`). |
| `OD-INITIAL-OUTPUT-SAFETY-STATUS-1` (`OQ-39`) | Resolved: initial generated output denied or unavailable at output safety terminates with **`AgentInteractionStatus.SafetyFailed`** (distinct from `GenerationFailed`), discards transient bytes, creates no proposal/message/failure-content record, and releases the caller's open slot. | Applies uniformly across `RQ-R1` and `RQ-R2`. |
| `OD-RATE-CONCURRENCY-CONSUMPTION-1` (`OQ-32`) | Resolved: evaluate the per-Party open-interaction concurrency lease **before** rolling rate windows; a concurrency rejection does **not** consume per-Party or per-Conversation rolling rate windows. | Applies uniformly across `RQ-R1` and `RQ-R2`. |
| `OD-PRD-OQ18-HISTORICAL-SAFETY-1` (`OQ-18`) | Resolved for `RQ-R1`: retain the fail-closed whole-history safety rule; no Agents-side per-message redaction or exclusion (participants edit/delete in Conversations). | Per-category redaction may be revisited post-V1 if needed. |
| `OD-PRD-OQ23-AUTOMATIC-RETRACTION-1` (`OQ-23`) | Resolved for `RQ-R1`: **Option (b)** — ship Automatic Response Mode monitored by SM-C4 and the posting-failure rate without blocking on `EXT-CONV-RETRACTION-1` (retiring `A-28` as a blocker for `RQ-R1`). | Optional `EXT-CONV-RETRACTION-1` may be added later without breaking V1 contracts. |
| `OD-PRD-OQ31-INSTRUCTION-PROTECTION-1` (`OQ-31`) | Resolved for `RQ-R1`: keep Agent Instructions and configuration audit as non-protected configuration, erased on tenant offboarding or approved Agent deletion. | Agent-level key wrapping remains optional for `RQ-R2`. |
| `OD-RETENTION-EXPIRY-AUTHORITY-1` (`OQ-35`) | Resolved for `RQ-R1b`: deterministic 30-day Content Vault TTL + content-free tombstone receipt authorizes automatic expiry purge (no Legal Hold exists in `RQ-R1`). | Hold-suspended 365-day protected expiry authorization remains deferred to `RQ-R2`. |
| `OD-CAPACITY-RETRY-AUTHORITY-1` (`OQ-37`) | Deferred out of `RQ-R1` by fixing Provider retry budget to `0`. | Required before enabling non-zero Provider retries in `RQ-R2` or later. |
| PRD §8.1 provisional defaults (`A-26`) | Confirmed by Product: `A-5` (10% budget margin, 5–25%), `A-6` (3 regenerations, 1–10), `A-9` (block/clear roles), `A-10` (platform enablement + tenant `DataHandlingVersion` acceptance + 30-day tightening grace), `A-11` (all Participants call unless restricted), `A-13` (SM-3 80%/24h, SM-7 10–60%), `A-17` (kill-switch thresholds & minimum samples), `A-25` (25%/7d cost-cap override). | `A-12`, `A-19`, `A-23` remain scoped to `RQ-R2` operator-deletion / compliance-inspection features. FR-28 readiness observations still record each retirement when live qualification runs. |

### Remaining `OD-*` decisions by release profile

- **Still open for `RQ-R0` (1 runtime + 1 tracker):** `OD-DAPR-SECURITY-1` (Security + Builds sign-off updated from Builds `a74e783b` / Dapr `1.18.7` to current Builds/Dapr `1.19.x`, plus Workflow compatibility at Story 6.1) and non-`RQ-1` tracker reconciliation `OD-SPRINT-5.1-5.2-1`.
- **Still open for `RQ-R1` (1):** `OD-CONVERSATION-APPEND-FINALITY-1` (`OQ-36` — Conversations Maintainer + Architecture proof of append closure for negative settlement/retry/abandonment after uncertain append in Stories 6.6 and 7.4). *(Note: `OD-LEGACY-PLAINTEXT-DISPOSITION-1` is non-blocking on a greenfield/empty deployment inventory.)*
- **Deferred cleanly to `RQ-R2` (9):** `OD-HOLD-DELETION-PRECEDENCE-1`, `OD-HOLD-PREPARE-CANCELLATION-1`, `OD-OPERATOR-DELETION-CANCELLATION-1`, `OD-OPERATOR-DELETION-NONTERMINAL-DISPOSITION-1`, `OD-GOVERNANCE-CLASS-RANGE-SCOPE-1`, `OD-HUMAN-EXACT-CONVERSATION-SCOPE-1`, `OD-EXPORT-LIFECYCLE-1`, `OD-EXPORT-FIRST-DELIVERY-ORDER-1`, `OD-CAPACITY-RETRY-AUTHORITY-1` (plus `OQ-35` hold-suspended 365-day expiry).

## 3. Backlog disposition (superseding the December 8 table)

Product Owner (`bmad-agent-po`) uses this table to re-slice the initiative ticket tree into `RQ-R0`, `RQ-R1`, and deferred `RQ-R2` work.

| Backlog scope | Active disposition (2026-12-26) | Target profile |
| --- | --- | --- |
| **5.3 (reopened `NC-5.3`)** | Complete platform `system` Provider catalog + `TenantProviderEnablement` migration and live tests. | `RQ-R0` |
| **5.4** | Re-slice onto unbundled `EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, and `EXT-PARTIES-IDENTITY-1` (live Branch B + current Human resolution without history custody), plus per-family `AgentDependencyAvailabilityFilter`. Original monolithic 4-record + history-custody qualification moves to `RQ-R2`. | `RQ-R0` |
| **5.5** | Re-scope for `SoloOperatorV1`: implement audited release-manifest decision/readiness recording and `EXT-PROVIDER-1` (`InferenceBureauHttpAdapter`) readiness wiring. Defer multi-signer `ArchitectureDecisionCatalog` stream state machine to `RQ-R2`. | `RQ-R0` / `RQ-R1` |
| **5.6 and 5.7** | Qualify live Platform host composition (`EXT-HOST-BASE-1`), `SingleNodePilot` fixture (`EXT-TOPOLOGY-1`), and operational activation for `RQ-R0` (control plane) and `RQ-R1` (conversational). | `RQ-R0` → `RQ-R1` |
| **5.8** | Replace in-stream `EXT-PROTECTION-1` delivery with **Claim-Check Content Vault** integration (`EXT-CONTENT-VAULT-1`, 9-file Agents `ContentBlobReference` refactor, HMAC digest check, startup/periodic canary attestation, EventStore content-sweep test). Retain `EXT-PROTECTION-1` untouched for `RQ-R2`. | `RQ-R1b` |
| **5.9–5.11** | No change to existing CI, package, and reproducible build obligations. | `RQ-R0` |
| **6.1–6.6, 6.8** | Reactivate for `RQ-R1` (optionally verifying `RQ-R1a` Ephemeral Automatic-only first) using `EXT-CONV-AI-1`, `EXT-PROVIDER-1`, `EXT-TOKEN-1`, `EXT-SAFETY-1`, `retry budget = 0`, `SafetyFailed`, and no rate consumption on concurrency rejection. Keep fail-closed contracts intact. | `RQ-R1a` / `RQ-R1b` |
| **6.7** | Reactivate for Conversation-surface **Call hexa** action (`EXT-CONV-UI-1`). Backend/API + Admin UI `RQ-R1` qualification need not block on `EXT-CONV-UI-1` if UI contribution lags. | `RQ-R1b` (UI) |
| **7.1–7.7** | Reactivate Confirmation proposal workflow (discovery, versioned edit, regeneration, approval/posting, rejection, abandonment, expiry, recovery) backed by Claim-Check Content Vault (`EXT-CONTENT-VAULT-1`) with 30-day post-terminal vault retention. | `RQ-R1b` |
| **8.1 and 8.2** | Keep **deferred and fail-closed** (`LegalHold`, `AuditExport` / `EXT-EXPORT-STORE-1`). | `RQ-R2` |
| **8.3** | Split: deliver **Conversation-approved deletion** (`EXT-CONV-AI-1` seam 6 -> Content Vault ACID `DELETE` + projection purge + tombstone receipt) and **30-day deterministic vault TTL expiry** in `RQ-R1b`. Keep operator/bulk (`ClassUtcRange`, human `ExactConversation`), hold-overlap, export-overlap, and all-copy HSM erasure deferred and fail-closed in `RQ-R2`. | `RQ-R1b` (Conv-del + TTL) / `RQ-R2` (rest) |
| **8.4–8.7** | Reactivate for `RQ-R1` operational readiness, `SingleNodePilot` recovery drill, capacity/fairness, UI conformance, latency, and `product-metrics` qualification (excluding `RQ-R2` hold/export/history paths). | `RQ-R1` |
| **8.8** | Split: retain posted-provenance inspection, Eligible Approver inspection, and content-free operational audit in `RQ-R1b`; defer two-party Compliance Inspector post-hoc/wide case governance to `RQ-R2`. | `RQ-R1b` / `RQ-R2` |

## 4. Binding release and security guardrails (unchanged)

- **No immediate runtime weakening:** Existing fail-closed runtime code (`AgentLaunchReadinessPolicy`, `AgentDependencyAvailabilityFilter`), all current `EXT-*` `AcceptedStatus` pins in [external-dependency-register.md](external-dependency-register.md), and `RQ-1 = NOT READY` / `RQ-R0 = NOT READY` / `RQ-R1 = NOT READY` in [launch-readiness-register.md](launch-readiness-register.md) remain unchanged until replacement 9-field owner commitments, implementation, and live Level 4/5 evidence pass.
- **No plaintext in EventStore:** Automated CI and Level 4 EventStore/Workflow Content Sweep tests must prove zero sensitive Conversation or proposal text ever persists inside Agents EventStore streams or Dapr Workflow history.
- **No silent compliance over-claiming:** `RQ-R1` under `SoloOperatorV1` and `SingleNodePilot` must be surfaced honestly on FR-30 readiness views and manifests as a single-operator pilot/SaaS posture with `<= 7d` vault backup expiry — never as a dual-control regulated compliance release (`RQ-R2`).
- **Historical evidence preserved:** The December 8 withdrawal, December 25 dependency and custody feasibility reviews, and all archived refusal journals remain intact and unedited as historical provenance.

## 5. Handoffs

- **Product (`bmad-agent-pm`):** Landed in [prd-agents-2026-06-23.md](prd-agents-2026-06-23/prd-agents-2026-06-23.md) (2026-12-26).
- **Product Owner (`bmad-agent-po`):** Re-slice the initiative ticket tree against Section 3 (`RQ-R0` first, then `RQ-R1a`/`RQ-R1b`, parking `RQ-R2`).
- **Architecture (`bmad-agent-architect`):** Align Spine `AD-14`, `AD-17`, `AD-22`, `AD-27`, and `OperationGateMatrix` with the landed PRD amendment (including `SoloOperatorV1` simplified manifest, `retry budget = 0`, 30-day vault TTL, `SafetyFailed`, and concurrency-before-rate order).
- **Module Maintainers (Platform, Parties, Conversations, Agents):** Issue complete 9-field replacement owner commitments for `EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1`, `EXT-CONTENT-VAULT-1`, `EXT-PROVIDER-1`, `EXT-TOKEN-1`, `EXT-SAFETY-1`, `EXT-TOPOLOGY-1`, and `EXT-CONV-AI-1` (plus `OQ-36` append finality).
