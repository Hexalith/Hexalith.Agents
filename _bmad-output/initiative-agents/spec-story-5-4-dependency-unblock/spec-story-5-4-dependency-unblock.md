---
id: SPEC-story-5-4-dependency-unblock
status: superseded
identity_branch_for_implementation: B
created: 2026-09-27
companions:
  - parties-identity-contract.md
  - owner-implementation-plan.md
  - evidence-and-acceptance.md
  - ../tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-prove-trusted-principal-tenant-party-and-approver-readiness-plan.md
  - ../external-dependency-register.md
  - ../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
sources:
  - ../tickets/epic-live-governed-setup-and-honest-readiness/evidence-v6/story-5-4-dependency-recheck.md
type: "spec"
title: "Story 5.4 dependency implementation contract"
---

# Story 5.4 dependency implementation contract

## Active delivery disposition

Decision: 2026-12-17 — Apply the project owner's [December 8 scope approval](../advanced-custody-withdrawal-2026-12-08.md) to this historical owner proposal. The capability IDs and companion packets preserve the original Live contract. Active scheduling follows the retained identity and operational-security milestone and requires independent authorization and a settled contract for each local slice.

| Original capability | December 8 disposition |
| --- | --- |
| CAP-1 and CAP-2 — Agent Party identity and current reads | Retain independently authorized Branch B contract and local work. Preserve the existing Organization-typed Party's immutable ID. Bind current evidence to the exact tenant and Party ID and fail closed on uncertainty. |
| CAP-3 — Human attribution and approvers | Retain independent current-identity and tenant-authority checks. Custody-dependent current or historical Human attribution and approver operations stay unavailable. |
| CAP-4 — Conversations | Keep the six-seam contract for original Live acceptance. Withdraw dependent Live invocation, content, posting and proposal delivery from active scheduling. Partial evidence leaves `EXT-CONV-AI-1` unqualified. |
| CAP-5 — Platform secrets | Retain independently authorized revocation, HMAC, replay protection and ordinary backup/recovery. Withdraw advanced custody work for protected export, migration and destruction. Preserve existing controls and data obligations. |
| CAP-6 — Platform host | Retain independent work on restricted data and metadata access, durable content-free denials and ordinary backup/recovery. Full Live host acceptance stays off the active schedule. Platform owns the installed spool, worker, credentials and recovery evidence. |
| CAP-7 — Original Live 5.4 acceptance | The October 10 commitments supported historical contract entry. Live acceptance stays incomplete and undated. Story 5.5 remains unstarted and gated by 5.4. Any separate contract-only story needs Product approval of its own prerequisites and output. |

The [dependency register](../external-dependency-register.md) records `EXT-PARTIES-1`, `EXT-CONV-AI-1`, `EXT-SECRETS-1` and `EXT-HOST-1` as `Committed`. Original Live 5.4 still requires all four to be `Available` with passing evidence for the exact installed targets and full Agents acceptance. `EXT-PROTECTION-1` remains `Uncommitted`, so Phase 0 and the `OQ-5.4-1` owner cohort remain blocked. Keep FR-34 and `PayloadProtectionUnavailable`, existing retention and legal holds, and all current safety and isolation checks. [RQ-1 remains NOT READY](../launch-readiness-register.md). Story 5.12 supplies local fold evidence only.

Platform's historical-write preservation decision remains separate from ordinary backup/recovery. It requires authenticated coverage of the original Secret writes through retirement for the same UID and separate Memories and Agents owner dispositions, or an explicit disposition of the unresolved gap. See the [Platform preservation handoff](platform-preservation-owner-draft-2026-12-05.md).

## Why

The original Story 5.4 acceptance requires proof of current principal, tenant, Party and approver authority, signed ingress, replay admission and durable denial recovery. On 2026-10-10 the four commitments met the contract entry gate. The owner work packages below capture the proposed full delivery sequence at that point. The adopted register and architecture govern the current targets, extensions and operation gates.

## Capabilities

- **CAP-1**
  - **intent:** Provision exactly one immutable Party identity for each tenant's `hexa`.
  - **success:** Only the Agents Service Principal can provision it; exact retries preserve identity, divergent requests conflict, tenant roles cannot create or replace it, and results contain no Party PII.
- **CAP-2**
  - **intent:** Resolve a Party by its exact tenant and ID with authoritative current evidence.
  - **success:** Classification, liveness, evidence position and observed instant are mandatory; missing, ambiguous, stale, denied and unavailable evidence fail closed without disclosing another tenant.
- **CAP-3**
  - **intent:** Attribute human actions to the same stable actor both now and historically.
  - **success:** Versioned bindings reproduce the identity at an action, reject overlaps and mismatches, preserve identity across role changes, and prevent non-human Parties from becoming Approvers.
- **CAP-4**
  - **intent:** Supply the complete Conversations membership, posting, authority, denominator, content and deletion-delivery contract.
  - **success:** All six EXT-CONV-AI-1 seams pass the accepted exact-target compatibility command; a read-only subset cannot establish availability.
- **CAP-5**
  - **intent:** Supply complete platform secret custody and verification authority.
  - **success:** Every EXT-SECRETS-1 custody, replay, export, decision-trust, migration and destruction-signing obligation, including v23, has passing required evidence with no secret leakage.
- **CAP-6**
  - **intent:** Run Agents through the complete Platform-owned composition.
  - **success:** EXT-HOST-1 proves replicated durable denial capture, restricted capabilities, production protection attestation, migration and governance/destruction protocols, including v21/v23 and persisted recovery outcomes.
- **CAP-7**
  - **intent:** Enter and complete the full Story 5.4 on accepted dependencies.
  - **success:** All four complete records meet the register's readiness gate before ready-for-dev; every consuming seam execution additionally requires Available and passing evidence for the exact installed target.

## Constraints

- **Branch B is the accepted implementation path.** Use the existing Organization-typed provisioned Party and verify its immutable ID. The register's 2026-10-10 commitment accepts the complete Branch B contract; availability and live launch evidence remain separate gates.
- Every provisioned Party is verified by immutable ID. AI type is an additional check only under accepted Branch A; Organization type alone never establishes Agent identity under Branch B.
- Preserve existing Party IDs, source history, the original Story 5.4 acceptance contract, Story 5.3 catalog/enablement/outcome behavior, and the approved frozen story intent. The original contract requires the existing Party, a single Agent and full exact-target Live acceptance.
- Domain state uses EventStore; shared persistence/authorization plumbing belongs in the technical platform. Platform owns hosting, custody and the operational spool. Agents owns its pure replay/security aggregates.
- Current authority is distinct from historical attribution. JWT roles, unsigned flags, nullable freshness, projection timestamps alone, in-memory bindings and mocks confer no live authority.
- The owner-accepted immutable targets, integration dates and executable commands are pinned in the 2026-10-10 register rows. Proposed APIs and work packages below remain implementation proposals; they do not establish availability.
- Committed permits contract/package work. Only that record owner's accepted exact-target compatibility command may execute its Committed seam to establish Available. No consuming runtime/test/qualification path gains an exception.
- Missing availability returns `DependencyNotAvailable` naming the record. Changed contract/target invalidates acceptance; failed compatibility blocks use. Required Levels 4 and 5 remain unchanged.

## Non-goals

- Implement or deploy production code in this planning run; execute unavailable seams; post owner messages; select Product outcomes; declare dependencies or Story 5.4 complete.
- Add the optional Conversations retraction or UI contracts to the six core seams, or grant Approver eligibility to the Agent's Party.

## Success signal

The work packages and Parties acceptance matrix document what the original owners would have to prove for full Live acceptance. The register owns availability and the December 8 decision governs current delivery.

## Assumptions

- Branch B uses the existing Organization-typed provisioned Party and immutable identity-by-id verification. The register records the project owner's accepted Parties/Product commitment; availability still requires live exact-target proof.
- The companion's proposed API names, half-open history intervals and dedicated provisioning command remain design guidance where the accepted register and owner target do not settle an implementation detail.

## Open Questions

- Original Live qualification requires each record owner's passing exact-target compatibility evidence before a consuming seam executes. The December 8 scope decision holds that work, including the owner cohort.
- The applicable Product, Governance and Security owners retain their decision authority for any future qualification. Current local slices require independent authorization under the approved scope.
