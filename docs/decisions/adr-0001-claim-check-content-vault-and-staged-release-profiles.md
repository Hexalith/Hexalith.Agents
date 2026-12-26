---
title: "ADR-0001: Claim-Check Content Vault, Seam Unbundling, SoloOperatorV1 Assurance, and Staged Release Profiles"
template: decision-record
version: 1.4.0
category: decisions
status: final
created: "2026-12-25"
updated: "2026-12-26"
decision_id: ADR-0001
approval_source: "Project Owner instruction: apply recommended (Option 3b + Option 4)"
sources:
  - ../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md
  - ../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-evidence-2026-12-25.md
  - ../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md
  - ../../_bmad-output/initiative-agents/external-dependency-register.md
  - ../../_bmad-output/initiative-agents/launch-readiness-register.md
---

# ADR-0001: Claim-Check Content Vault, Seam Unbundling, SoloOperatorV1 Assurance, and Staged Release Profiles

## Status

**Accepted** — Project Owner (`apply recommended`), 2026-12-25.

This decision sets the approved target architecture for unblocking a shippable Hexalith Agents V1 release path. It does **not** weaken existing runtime fail-closed guards, alter current `AcceptedStatus` pins, or mark `RQ-1` ready; runtime changes require the follow-on PRD amendment, owner commitments, and live verification defined in the [Solution Design](../../_bmad-output/initiative-agents/solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md).

## Context

The December 25 custody feasibility and dependency reviews ([feasibility](../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md), [evidence](../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-evidence-2026-12-25.md), [dependency review](../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md)) established four structural deadlocks under the project's actual constraints (one accountable human maintainer, one Kubernetes node `192.168.1.30`, AWS excluded, enterprise HSM spend rejected):

1. **Physical custody paradox:** `EXT-PROTECTION-1` and Platform AD-17 through AD-24 simultaneously require zero revival across all historical snapshots, survivor recovery across node or appliance loss, atomic 1,000-target epoch cuts without cloning source epoch keys, and no AWS or dedicated HSM spend. Snapshot-backed OpenBao recorded `ObservedRevival`; `DurabilityPolicy.None` loses survivors.
2. **Total-authority-loss refusal:** Platform AD-18 prohibits authority replacement or incarnation rollover and requires permanent refusal on total authority loss, which any single-node failure triggers on `192.168.1.30`.
3. **Hard-coded multi-human separation of duties:** Custody recovery roles, FR-30 governance, and `OD-RELEASE-RECORDER-SCOPE-1` require distinct human `AuthenticatedHumanActorId` values across recorder, approvers, custodians, and deputies, preventing a solo owner from bootstrapping `ArchitectureDecisionCatalog`.
4. **Monolithic seam and gate coupling:** `Hexalith.Parties` couples live current Human resolution to 365-day post-erasure cryptographic history custody; [AgentDependencyAvailabilityFilter.cs](../../src/Hexalith.Agents.Server/Api/AgentDependencyAvailabilityFilter.cs) gates every route on all four monolithic records; `OQ-5.4-1` welds Phase 0 protection (41 cases), Secrets (234 cases, zero drivers built), and full v21/v23 Host governance into one cohort; and `RQ-1` requires all 18 gates, 12 `EXT-*` records, and ~20 open `OD-*` decisions before any tenant can execute.

Live-code inspection confirms that only **9 `.cs` files** in `Hexalith.Agents/src/` reference `ProtectedContent`, [ProtectedContentReference.cs](../../src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs) already exists, zero lines of `ArchitectureDecisionCatalog` code exist yet, and `InferenceBureauHttpAdapter` (16 `.cs` files) is already in tree.

## Decision drivers

1. **Deliverable V1 path:** Ship governed Automatic and Confirmation `hexa` responses in Conversations without waiting for unaffordable dedicated HSM clusters or multi-person staffing.
2. **Architectural honesty:** Never bypass FR-34 with no-op encryption, never fabricate two-person custody with one human, and never claim zero-window physical non-revival over standard snapshots.
3. **Solo-maintainer operability:** Minimize stateful infrastructure, cross-repository protocol coupling, and catastrophic operator-error blast radius.
4. **Clean GDPR erasure & tamper-evident audit:** Preserve immutable EventStore FR-24 audit traces and keyed HMAC digests while making sensitive content cleanly erasable.
5. **Non-AWS EU sovereignty & bounded cost:** Operate on existing infrastructure plus affordable non-AWS EU managed storage/database services (target ~€15–€50/month).

## Options considered

| Option | Core mechanism | Main strengths | Main costs and disqualifiers |
| --- | --- | --- | --- |
| **Status quo (Dec 25 Option A/C)** | Retain December 8 withdrawal; local contract work only. | Zero immediate engineering or scope churn. | Leaves Agents indefinitely unshippable (`RQ-1` permanently `NOT READY`). |
| **Option 1: Per-interaction DEK Store + WORM Quarantine** | Keep EventStore `hexalith-pdenc-v2`; replace HSM epoch rewrap with HA PostgreSQL DEK rows (`B <= 7d` backups) + Scaleway Object Lock WORM restore-quarantine. | Preserves FR-34 and EventStore-native encryption; ~€30–€80/month; fixes Parties 31-day backup math. | Still requires cross-repo EventStore (12-method provider surface) + Platform Dapr custody component + new protection qualification suite (~4–7 weeks); `< 7d` window is not adversarial-root-proof. |
| **Option 2: Zero-Backup 3-AZ DEK Quorum** | Same DEK rows on 3-AZ synchronous Raft/Patroni cluster with zero offline DEK backups. | Eliminates backup-revival window completely without HSMs (~€60–€150/month). | Catastrophic 3-AZ loss or solo-operator mistake permanently destroys all active encrypted payloads; high 3-AZ ops toil; still fails FIPS 140-3 HSM audits. |
| **Option 3a: Ephemeral Automatic-Only** | Store zero sensitive text in EventStore; discard transient text immediately after posting to Conversations. | Fastest live pilot (~1–2 weeks); €0 extra infra. | Excludes Confirmation mode (edit/regenerate/approve) and Agents-side unposted text retention. |
| **Option 3b: Claim-Check Externalized Content Vault *(Chosen)*** | Keep EventStore 100% content-free (`ContentBlobRef` + keyed HMAC `ContentDigest`); persist mutable sensitive text in a tenant-encrypted Dapr Content Vault with real `DELETE` and `B <= 7d` backups. | Smallest blast radius (9 Agents `.cs` files); solves append-only vs. GDPR erasure at the root; supports Automatic + Confirmation V1; ~€15–€50/month; preserves `Hexalith.EventStore.PayloadProtection` on the shelf for future modules. | Requires formal PRD/Architecture amendment to FR-34, AD-14, AD-22, and §9; requires content-first write + orphan GC + HMAC integrity check; vault backups carry bounded `B <= 7d` physical expiry horizon. |
| **Option 4: Seam Unbundling + `SoloOperatorV1` + Staged `RQ-R0`/`R1`/`R2` *(Chosen companion)*** | Split Parties live identity from 365-day history custody; split Base Host/Secrets from Governance Custody; add explicit `SoloOperatorV1` assurance profile; split `RQ-1` into `R0`/`R1`/`R2`. | Unblocks live Human callers/Approvers (~20-line Parties change), unblocks solo-owner decision bootstrap honestly, cuts V1 open decisions from ~20 to 5–7, keeps `R2` features strictly fail-closed. | Requires coordinated register/PRD/backlog amendments; `RQ-R1` under `SoloOperatorV1` is a SaaS/pilot/SMB posture, not a dual-control regulated-notary compliance package. |

## Decision

We will adopt **Option 3b (Claim-Check Externalized Content Vault)** combined with **Option 4 (Seam Unbundling, `SoloOperatorV1` Assurance Profile, and Staged Release Profiles `RQ-R0`, `RQ-R1`, and `RQ-R2`)** as the target architecture for shipping Hexalith Agents V1, with **Option 3a** permitted as an optional Automatic-only internal checkpoint before Confirmation workflows activate.

Specifically:

1. **Zero sensitive content in EventStore (`Option 3b`):** Agents EventStore streams will store only content-free workflow facts, governance decisions, provenance metadata, `ContentBlobRef` handles (evolving [ProtectedContentReference.cs](../../src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs)), and keyed HMAC `ContentDigest` + `DigestKeyVersion` values. Mutable sensitive text (prompts/context snapshots when retained, pending proposal draft versions) will live solely behind a Platform-composed Dapr Content Vault port (`EXT-CONTENT-VAULT-1`) using content-first writes, HMAC verification on every read, real `DELETE` on erasure/expiry, and bounded vault backup retention (`B <= 7 days`).
2. **Preserve `Hexalith.EventStore.PayloadProtection` off the V1 critical path:** EventStore's field-encryption library remains intact for future modules or `RQ-R2` needs, and `EXT-PROTECTION-1` is decoupled from Agents `RQ-R0` and `RQ-R1`.
3. **Unbundle monolithic seams (`Option 4`):**
   - Split `EXT-PARTIES-1` into **`EXT-PARTIES-IDENTITY-1`** (Branch B Agent identity + live Human classification/liveness/binding without history custody) and **`EXT-PARTIES-HISTORY-CUSTODY-1`** (deferred to `RQ-R2`).
   - Split `EXT-HOST-1` and `EXT-SECRETS-1` into **`EXT-HOST-BASE-1` / `EXT-SECRETS-BASE-1`** (reusing installed OpenBao 2.6.2 HMAC, secrets, replay admission, and content-free denial spool) and **`EXT-HOST-GOVERNANCE-1` / `EXT-SECRETS-CUSTODY-1`** (deferred to `RQ-R2`).
   - Scope [AgentDependencyAvailabilityFilter.cs](../../src/Hexalith.Agents.Server/Api/AgentDependencyAvailabilityFilter.cs) to the seams actually consumed by each operation family.
4. **Explicit `AssuranceProfile` (`SoloOperatorV1` | `DualControlV1`):** Stamp the active assurance profile onto readiness and decision records. Under `SoloOperatorV1` (refined by the 2026-12-26 PRD amendment to avoid premature catalog over-engineering), one accountable owner records versioned decisions and readiness observations via a simple audited release manifest verified at startup without building the multi-stream `ArchitectureDecisionCatalog` quorum ceremony or external WORM bucket for one operator. `DualControlV1` (full multi-signer `ArchitectureDecisionCatalog` + distinct human actors) remains mandatory whenever `>= 2` operators are configured (`RQ-R2`), and automatically rejects `SoloOperatorV1`-only approvals.
5. **Staged Release Profiles (`RQ-R0`, `RQ-R1` [`RQ-R1a` / `RQ-R1b`], `RQ-R2`):**
   - **`RQ-R0`** qualifies the live operational control plane (tenant `hexa` setup, platform Provider catalog/enablement, EventStore/Dapr host, HMAC/replay/spool, live Branch B Party identity) with content execution disabled.
   - **`RQ-R1`** qualifies shippable conversational `hexa` under `SoloOperatorV1` and explicit `SingleNodePilot` posture on `192.168.1.30`, permitting an optional **`RQ-R1a` (Ephemeral Automatic-Only)** zero-vault checkpoint ahead of **`RQ-R1b` (Automatic + Confirmation)** backed by `EXT-CONTENT-VAULT-1` (30-day mutable retention with deterministic TTL purge + tombstone receipt, `B <= 7 days` vault backups + restore quarantine, 365+ day content-free EventStore FR-24 audit, Provider retry budget = `0`, API/Admin-first qualification permitted before `EXT-CONV-UI-1`). Legal Hold, Audit Export (`EXT-EXPORT-STORE-1`), `ClassUtcRange`/human bulk deletion, post-erasure Parties history, `EXT-PROTECTION-1`, and `DualControlV1` remain disabled and fail-closed.
   - **`RQ-R2`** adds regulated enterprise governance (holds, encrypted exports, post-erasure Human history, `DualControlV1`, and multi-site HA/HSM) once customer demand, budget, and staffing exist.

## Consequences

**Becomes easier:**
- Agents V1 gains a concrete, funded, solo-operable path to live production (~€15–€50/month non-AWS EU infrastructure; ~6–8 weeks build instead of indefinite stall).
- EventStore streams stay 100% plaintext-safe, content-free, and replayable forever without `Erased` decryption gymnastics or hardware epoch rewrapping.
- Live Human callers and Approvers unblock via a ~20-line separation in `Hexalith.Parties`.
- Open runtime decisions blocking V1 drop from ~20 to **5 core decisions** (`OD-RELEASE-RECORDER-SCOPE-1`, `OD-DAPR-SECURITY-1`, `OD-RATE-CONCURRENCY-CONSUMPTION-1`, `OD-INITIAL-OUTPUT-SAFETY-STATUS-1`, `OD-CONVERSATION-APPEND-FINALITY-1`, plus `OD-PRD-OQ18` and `OD-PRD-OQ23` for Automatic mode).

**Becomes harder / explicitly accepted trade-offs:**
- **Formal PRD & Spine amendment required:** Product (`bmad-agent-pm`) must amend PRD FR-34, §9, §11, and §13 under the PRD §0 landing rule before runtime guards change; backlog re-slicing (`bmad-agent-po`) must map stories to `RQ-R0` and `RQ-R1`.
- **Two-store consistency discipline:** Every content-bearing write must follow content-first persistence + orphan-blob GC + HMAC digest verification on read; vault unavailability fails content operations closed.
- **Bounded physical backup horizon:** Erased Content Vault entries vanish immediately from active queries (`Erased`) and expire physically from vault backups within `B <= 7 days`; this is GDPR-standard operational erasure, not adversarial-root physical zeroization at `T0`.
- **Transparent commercial posture:** `RQ-R1` under `SoloOperatorV1` must be presented honestly as a single-operator SaaS/pilot/SMB release, not a dual-control notary compliance release (`RQ-R2`).
- **Existing fail-closed posture stays active until delivered:** [AgentLaunchReadinessPolicy.cs](../../src/Hexalith.Agents/Agent/AgentLaunchReadinessPolicy.cs), [AgentDependencyAvailabilityFilter.cs](../../src/Hexalith.Agents.Server/Api/AgentDependencyAvailabilityFilter.cs), existing `EXT-*` `AcceptedStatus` values, and `RQ-1 = NOT READY` remain unchanged until each replacement contract is committed, implemented, and qualified.

## Confirmation

This decision holds when all of the following pass:
1. Product lands the PRD FR-34/§9/§11 amendment (**landed 2026-12-26** in [prd-agents-2026-06-23.md](../../_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md) and [scope-amendment-2026-12-26-staged-v1-claim-check.md](../../_bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md)) and backlog re-slicing completes for `RQ-R0` and `RQ-R1`.
2. Automated EventStore content-sweep tests prove **zero** raw or encrypted sensitive conversation/proposal text ever enters Agents EventStore streams or Dapr Workflow history.
3. Content Vault integration tests prove content-first write, HMAC tamper detection (fail-closed on mutated vault bytes), orphan GC, and typed `Erased` lookup after Conversation deletion.
4. `RQ-R0` and `RQ-R1` pass Level 4/5 qualification on live out-of-process dependencies with explicit `AssuranceProfile` stamping and verified `B <= 7d` vault backup retention.

## Links

- [Staged V1 Scope Amendment (2026-12-26)](../../_bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md)
- [Cross-repo Solution Design (2026-12-25)](../../_bmad-output/initiative-agents/solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md)
- [Story 5.4 custody feasibility review (2026-12-25)](../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md)
- [Story 5.4 custody evidence check (2026-12-25)](../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-evidence-2026-12-25.md)
- [Story 5.4 live dependency review (2026-12-25)](../../_bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md)
- [External Dependency Register](../../_bmad-output/initiative-agents/external-dependency-register.md)
- [Launch Readiness Register](../../_bmad-output/initiative-agents/launch-readiness-register.md)
