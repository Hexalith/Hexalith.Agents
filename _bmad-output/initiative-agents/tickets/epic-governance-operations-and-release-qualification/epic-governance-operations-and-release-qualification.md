---
type: "epic"
title: "Governance Operations And Release Qualification"
parent: "initiative-agents"
covers: ["R4", "R18", "R19", "R20", "R21", "R22", "R23", "R24", "R25", "R26", "R28", "R29", "R30", "R32", "R33", "R34"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md", "docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md", "_bmad-output/initiative-agents/solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md", "_bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md"]
after: []
---

# Governance Operations And Release Qualification

## Active staged V1 delivery scope — 2026-12-26

Re-sliced between active **`RQ-R1` (`RQ-R1b`)** and parked fail-closed **`RQ-R2`** per Section 3 of the [2026-12-26 Staged V1 Scope Amendment](../../scope-amendment-2026-12-26-staged-v1-claim-check.md), superseding the [December 8 withdrawal](../../advanced-custody-withdrawal-2026-12-08.md):

- **Active `RQ-R1` / `RQ-R1b` scope:** Story `8.9` (split from `8.3`: `EXT-CONV-AI-1` seam 6 Conversation-approved deletion -> Content Vault ACID `DELETE` + projection purge + tombstone receipt, deterministic 30-day Content Vault TTL expiry under resolved `OQ-35`, and `B <= 7d` backup tombstone-replay restore quarantine), Stories `8.4`–`8.7` (safety/cost/governance policies, deterministic & live runtime/product metrics, `SingleNodePilot` recovery/UI conformance/performance excluding `RQ-R2` routes, and staged `RQ-R0`/`RQ-R1`/`RQ-R2` evidence & blocker inspection surfacing `SoloOperatorV1` and `SingleNodePilot`), and re-scoped Story `8.8` (posted-provenance inspection, Eligible Approver inspection via Content Vault, and content-free FR-24 operational audit).
- **Parked fail-closed in `RQ-R2`:** Stories `8.1` (`LegalHold` and 365-day hold-suspended retention), `8.2` (encrypted `AuditExport` / `EXT-EXPORT-STORE-1`), `8.3` (operator/bulk `ClassUtcRange` and human `ExactConversation` deletion, hold/export overlap, all-copy HSM erasure), and the two-party Compliance Inspector post-hoc/wide case governance slice of `8.8` (`AuditInspection`). Release gates (`RQ-R0`, `RQ-R1a`, `RQ-R1b`, `RQ-R2`/`RQ-1`) remain separate operational qualification decisions and are not build tickets.

## Description

Authorized operators govern `RQ-R1` safety, cost, and tenant kill-switch policies, delete Conversation-derived content and enforce 30-day Content Vault TTL expiry (`RQ-R1b`), calculate runtime and product metrics under versioned contracts, qualify enabled UI surfaces, inspect posted provenance / Eligible Approver evidence / content-free operational audit, and inspect staged `RQ-R0`/`RQ-R1`/`RQ-R2` launch blockers without confusing deterministic fixtures with live release attainment.

## Outcome

Operators have live `RQ-R1` policy controls, Claim-Check Content Vault deletion and 30-day TTL cleanup with tombstone-replay restore quarantine, bounded metrics, UI conformance/performance evidence, posted-provenance/Approver/content-free audit inspection, and honest `SoloOperatorV1`/`SingleNodePilot` blocker inspection, while `RQ-R2` holds, encrypted exports, bulk deletion, and two-party compliance cases stay fail-closed and release gates remain separate decisions.

## Requirements

R1 (parent R4, FR-4): Manage Global Providers Aggregate. The Platform Operator can configure the Global Providers Aggregate with Provider records, model options, enabled/disabled state, versioned pricing metadata, capability limits, and Provider capability metadata needed for Agent selection.

R2 (parent R18, FR-18): Resolve Proposed Reply Through Its Lifecycle States. A Proposed Agent Reply occupies exactly one of the states of the public `ProposedAgentReplyState` contract. Three states denote a proposal awaiting an Approver decision and differ only in what the latest version is: `Pending` (only generated versions exist), `Edited` (the latest version is human-edited), and `Regenerated` (the latest version was regenerated). Three states follow a decision to post: `Approved` (a version is approved and posting has not started), `PostingPending` (posting is in progress), and `PostingFailed` (posting failed; bounded retry available). Four states are terminal: `Posted` (the approved version is confirmed in the Conversation), `Rejected` (an Approver declined the proposal), `Abandoned` (an Approver or system policy withdrew it), and `Expired` (its `ExpiresAt` passed while awaiting a decision). `Unknown` is the FR-23 sentinel and is never a recorded state. A proposal is moved between states by authorized Approvers or by system policy, and every surface uses this one terminal set.

R3 (parent R19, FR-19): Enforce Tenant Isolation. The system enforces tenant isolation across Agent configuration, Provider selection, Agent Calls, Conversation Context, Proposed Agent Replies, Conversation posting, and Audit Evidence.

R4 (parent R20, FR-20): Enforce Role And Policy Authorization. The system enforces authorization for Agent administration, Provider administration, Agent Calls, proposal discovery, editing, regeneration, approval, rejection, abandonment, posting, and audit inspection.

R5 (parent R21, FR-21): Fail Closed On Dependency Uncertainty. The system fails closed when required Party, Conversation, Provider, Agent, tenant access, or approval policy state is missing, stale, ambiguous, disabled, or unavailable.

R6 (parent R22, FR-22): Provide Admin UI. The admin UI allows the Platform Operator to manage Global Providers Aggregate entries and tenant enablement, and allows Tenant Agent Administrators to configure `hexa`, inspect lifecycle state, configure Response Policy and Approver Policy, and view Agent operation and proposal status, each within the FR-33 matrix.

R7 (parent R23, FR-23): Provide API And Client Contracts. The system exposes stable API/client contracts for Provider administration, Agent configuration, Agent Calls, proposal workflow, status inspection, and audit inspection.

R8 (parent R24, FR-24): Capture Agent Audit Evidence. The system captures Audit Evidence for Agent configuration, Provider/model configuration, Agent Calls, generation attempts, proposal versions, edits, regenerations, approvals, rejections, abandonments, expirations, automatic posts, and final Conversation Messages.

R9 (parent R25, FR-25): Expose Operational Status. The system exposes status for Agent readiness, Provider/model readiness, recent Agent Call outcomes, proposal queues, generation failures, approval completion, and posting outcomes.

R10 (parent R26, FR-26): Configure Content Safety And Prompt Policy. The Platform Operator, with the recorded approval of the Security owner named in the launch readiness register (FR-33), defines the active Content Safety Policy for `hexa`; a Tenant Agent Administrator may only add restrictions through a stricter mode-specific policy.

R11 (parent R28, FR-28): Define Launch Readiness Controls. V1 launch readiness requires the fixed metric thresholds, latency targets, full-context behavior, cost controls, audit governance, NFR-11 through NFR-14, external dependency availability, and the normative evidence authority in §11. The `RQ-1` input list below is the single definition of what the gate evaluates; §3, §11, and OQ-22 cite it and do not restate it.

R12 (parent R29, FR-29): Distinguish Accepted Configuration From Confirmed Configuration. Administrative writes to Agent and Provider configuration expose an authoritative acceptance stage distinct from read-model confirmation, so an administrator can tell a durable decision from a not-yet-visible projection.

R13 (parent R30, FR-30): Provide Governance Operations. The public UI and API/client contracts expose governance operations to the roles defined in FR-33. FR-23 compatibility rules apply to every operation.

R14 (parent R32, FR-32): Configure Tenant Cost Caps And Consumption Bounds. The Platform Operator or Release Operator configures the per-tenant monthly and per-call cost caps and the per-Party and per-Conversation rate limits that FR-28 and NFR-10 enforce; the Tenant Agent Administrator may lower any of them for their own tenant but never raise them, and separately configures the per-proposal regeneration ceiling (FR-33).

R15 (parent R33, FR-33): Define Authorization Roles And Scopes. Every authorization rule in this PRD resolves to one of six Agents roles at a stated scope: Platform Operator, Tenant Agent Administrator, Approver, Conversation Participant, Compliance Inspector, and Release Operator. The Conversation Facilitator is a Conversations role that the block, clear, and automatic-post abandon rows use as an authority, and Security approval is a condition on one row, not a role. Product, Governance, and Security are planning parties, not Agents roles: a decision this PRD assigns to them is recorded in the launch readiness register by the Release Operator, who acts on it under the rows below. The Release PM is the launch-governance party accountable for the launch decision (§3), distinct from the Release Operator; it holds no runtime permission, and the two `RQ-1` rows below that name it are recorded in the launch readiness register rather than exercised on the public surface. Rows carrying an `[ASSUMPTION A-n]` key were inferred by the 2026-09-09 reconciliation and are confirmed or corrected by Product before the first tenant is enabled (§8.1).

R16 (parent R34, FR-34): Gate Content-Bearing Execution On Payload Protection Availability. Live content-bearing execution must remain disabled until the active release profile's content-protection boundary is qualified and attested (amended 2026-12-26 per ADR-0001 and scope-amendment-2026-12-26-staged-v1-claim-check.md). Never introduce a plaintext or no-op EventStore fallback; sensitive text either never persists in Agents (`RQ-R1a`), lives exclusively outside EventStore in an encrypted, erasable Content Vault (`RQ-R1b`), or uses a qualified EventStore payload-protection engine (`RQ-R2`).

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C3: Do not execute dependency seams until the current register has an accepted Available record with passing exact-target verification. Committed allows contract work only (FR-21 and FR-34).
- C4: Keep protected content sealed and preserve tenant separation, audit, retention, claim-specific evidence and erasure requirements (PRD §§7–11).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- Safety, cost, and tenant kill-switch governance (`8.4`), Conversation-approved deletion plus 30-day Content Vault TTL expiry and `<= 7d` restore quarantine (`8.9`), deterministic and live `RQ-R1` metrics (`8.5`), posted-provenance / Eligible Approver / content-free operational audit (`8.8`), enabled `RQ-R1` UI conformance and browser timing (`8.6`), and staged `RQ-R0`/`RQ-R1`/`RQ-R2` evidence & blocker inspection (`8.7`) pass with `SoloOperatorV1` and `SingleNodePilot` disclosed honestly.
- Parked `RQ-R2` operations (`LegalHold` `8.1`, `AuditExport` `8.2`, operator/bulk/HSM deletion `8.3`, and two-party Compliance Inspector case governance) remain disabled and fail-closed.
- `RQ-R0`, `RQ-R1a`, `RQ-R1b`, and `RQ-R2`/`RQ-1` remain separate release qualification gates, not build tickets.

## Boundaries

- Non-goal (`RQ-R2`, parked fail-closed): Legal Hold (`8.1`), encrypted Audit Export (`8.2` / `EXT-EXPORT-STORE-1`), `ClassUtcRange` and human-origin `ExactConversation` bulk deletion (`8.3`), hold/export overlap protocols, all-copy HSM erasure, and two-party Compliance Inspector post-hoc/wide case `AuditInspection`.
- Non-goal: Issuing `RQ-R0`, `RQ-R1a`, `RQ-R1b`, or `RQ-R2`/`RQ-1` READY decisions from a build ticket or substituting deterministic fixtures for live Level 4/5 attainment.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- scope amendment — _bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md
- adr — docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md
- solution design — _bmad-output/initiative-agents/solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md

## Notes

Decision: 2026-12-26 — Re-sliced Epic 8 per Section 3 of the [2026-12-26 Staged V1 Scope Amendment](../../scope-amendment-2026-12-26-staged-v1-claim-check.md):
- Added Story `8.9` (`RQ-R1b`) splitting Conversation-approved deletion (`EXT-CONV-AI-1` seam 6 -> Content Vault ACID `DELETE` + projection purge + tombstone receipt), deterministic 30-day Content Vault TTL expiry (`OQ-35`), and `B <= 7d` backup tombstone-replay quarantine out of parked `8.3`.
- Reactivated `8.4`–`8.7` for `RQ-R1` (`SoloOperatorV1`, `SingleNodePilot`, excluding `RQ-R2` hold/export/history paths; backend/API + Admin UI qualification in `8.6` does not block on `6.7`/`EXT-CONV-UI-1`).
- Re-scoped unstarted `8.8` to `RQ-R1b` posted-provenance inspection, Eligible Approver inspection via Content Vault, and content-free FR-24 operational audit; parked two-party Compliance Inspector post-hoc and wide-case `AuditInspection` governance fail-closed for `RQ-R2`.

Dropped: 2026-12-26 — Kept Stories `8.1` (`LegalHold` and 365-day hold-suspended retention), `8.2` (`AuditExport` / `EXT-EXPORT-STORE-1`), and `8.3` (operator/bulk `ClassUtcRange`, human `ExactConversation`, hold/export-overlap, all-copy HSM erasure) dropped and parked fail-closed for `RQ-R2` until customer demand funds dedicated infrastructure and `DualControlV1` staffing.

Decision: Governance branches may proceed when the declared prerequisites for those branches are met. `RQ-R0`, `RQ-R1a`, `RQ-R1b`, and `RQ-R2`/`RQ-1` are release qualification gates, not build tickets.
