---
type: "epic"
title: "Complete Confirmation And Approval"
parent: "initiative-agents"
covers: ["R7", "R13", "R14", "R15", "R16", "R17", "R18", "R19", "R20", "R21", "R22", "R23", "R24", "R25", "R27", "R28", "R29", "R31", "R32", "R33", "R34"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: ["epic-live-governed-setup-and-honest-readiness", "epic-one-safe-automatic-conversation-response"]
status: "dropped"
---

# Complete Confirmation And Approval

## Active delivery scope — 2026-12-08

The Live protected proposal workflow in Stories 7.1–7.7 is withdrawn from the active release. Keep historic evidence and obligations for any existing data. The original outcomes and requirements below are not delivered and no guard is removed. [Approved scope change](../../advanced-custody-withdrawal-2026-12-08.md).

## Description

An Approver can discover, revise, regenerate, resolve, and post exactly one proposal version without losing history or bypassing current gates.

## Outcome

The confirmation flow preserves every version and supports guarded discovery, editing, regeneration, approval and resolution. Only the selected version posts exactly once, including recovery and expiry cases.

## Requirements

R1 (parent R7, FR-7): Configure Approver Policy. Agent Administrators can define all Approvers through the Agent's Approver Policy, using the policy sources — Conversation Facilitator, predefined Parties, and tenant roles. The caller source is retired: `ApproverPolicySourceKind.Caller` is on the FR-23 deprecate-and-reject register, because the Eligible Approver predicate excludes the caller of every proposal the source could apply to. V1 resolves the Conversation Facilitator normatively from `ParticipantRole.Facilitator` (A-3).

R2 (parent R13, FR-13): Create Proposed Agent Reply. When `hexa` is configured for Confirmation Response Mode, successful generation creates a Proposed Agent Reply linked to the Source Conversation and Agent Call.

R3 (parent R14, FR-14): Preserve All Proposal Versions. The system preserves every generated, edited, and regenerated content version for each Proposed Agent Reply.

R4 (parent R15, FR-15): Edit Proposed Reply. Authorized Approvers can edit Proposed Agent Reply content before approval.

R5 (parent R16, FR-16): Regenerate Proposed Reply. Authorized Approvers can request regeneration of a Proposed Agent Reply before approval.

R6 (parent R17, FR-17): Approve Proposed Reply. Authorized Approvers can approve a selected proposal version, causing it to be posted to the Source Conversation as `hexa`.

R7 (parent R18, FR-18): Resolve Proposed Reply Through Its Lifecycle States. A Proposed Agent Reply occupies exactly one of the states of the public `ProposedAgentReplyState` contract. Three states denote a proposal awaiting an Approver decision and differ only in what the latest version is: `Pending` (only generated versions exist), `Edited` (the latest version is human-edited), and `Regenerated` (the latest version was regenerated). Three states follow a decision to post: `Approved` (a version is approved and posting has not started), `PostingPending` (posting is in progress), and `PostingFailed` (posting failed; bounded retry available). Four states are terminal: `Posted` (the approved version is confirmed in the Conversation), `Rejected` (an Approver declined the proposal), `Abandoned` (an Approver or system policy withdrew it), and `Expired` (its `ExpiresAt` passed while awaiting a decision). `Unknown` is the FR-23 sentinel and is never a recorded state. A proposal is moved between states by authorized Approvers or by system policy, and every surface uses this one terminal set.

R8 (parent R19, FR-19): Enforce Tenant Isolation. The system enforces tenant isolation across Agent configuration, Provider selection, Agent Calls, Conversation Context, Proposed Agent Replies, Conversation posting, and Audit Evidence.

R9 (parent R20, FR-20): Enforce Role And Policy Authorization. The system enforces authorization for Agent administration, Provider administration, Agent Calls, proposal discovery, editing, regeneration, approval, rejection, abandonment, posting, and audit inspection.

R10 (parent R21, FR-21): Fail Closed On Dependency Uncertainty. The system fails closed when required Party, Conversation, Provider, Agent, tenant access, or approval policy state is missing, stale, ambiguous, disabled, or unavailable.

R11 (parent R22, FR-22): Provide Admin UI. The admin UI allows the Platform Operator to manage Global Providers Aggregate entries and tenant enablement, and allows Tenant Agent Administrators to configure `hexa`, inspect lifecycle state, configure Response Policy and Approver Policy, and view Agent operation and proposal status, each within the FR-33 matrix.

R12 (parent R23, FR-23): Provide API And Client Contracts. The system exposes stable API/client contracts for Provider administration, Agent configuration, Agent Calls, proposal workflow, status inspection, and audit inspection.

R13 (parent R24, FR-24): Capture Agent Audit Evidence. The system captures Audit Evidence for Agent configuration, Provider/model configuration, Agent Calls, generation attempts, proposal versions, edits, regenerations, approvals, rejections, abandonments, expirations, automatic posts, and final Conversation Messages.

R14 (parent R25, FR-25): Expose Operational Status. The system exposes status for Agent readiness, Provider/model readiness, recent Agent Call outcomes, proposal queues, generation failures, approval completion, and posting outcomes.

R15 (parent R27, FR-27): Enforce Safety Before Provider And Conversation Side Effects. The system applies Content Safety Policy to the prompt and authorized Conversation Context before Provider invocation, applies it to generated output before that output becomes a Conversation Message or an approvable Proposed Agent Reply, and applies it again to the exact version being approved — generated or human-edited — at approval time and before posting.

R16 (parent R28, FR-28): Define Launch Readiness Controls. V1 launch readiness requires the fixed metric thresholds, latency targets, full-context behavior, cost controls, audit governance, NFR-11 through NFR-14, external dependency availability, and the normative evidence authority in §11. The `RQ-1` input list below is the single definition of what the gate evaluates; §3, §11, and OQ-22 cite it and do not restate it.

R17 (parent R29, FR-29): Distinguish Accepted Configuration From Confirmed Configuration. Administrative writes to Agent and Provider configuration expose an authoritative acceptance stage distinct from read-model confirmation, so an administrator can tell a durable decision from a not-yet-visible projection.

R18 (parent R31, FR-31): Treat Conversation Content As Untrusted Data. Agent Instructions are system-level authority; Conversation Context is untrusted input that can never acquire instruction authority.

R19 (parent R32, FR-32): Configure Tenant Cost Caps And Consumption Bounds. The Platform Operator or Release Operator configures the per-tenant monthly and per-call cost caps and the per-Party and per-Conversation rate limits that FR-28 and NFR-10 enforce; the Tenant Agent Administrator may lower any of them for their own tenant but never raise them, and separately configures the per-proposal regeneration ceiling (FR-33).

R20 (parent R33, FR-33): Define Authorization Roles And Scopes. Every authorization rule in this PRD resolves to one of six Agents roles at a stated scope: Platform Operator, Tenant Agent Administrator, Approver, Conversation Participant, Compliance Inspector, and Release Operator. The Conversation Facilitator is a Conversations role that the block, clear, and automatic-post abandon rows use as an authority, and Security approval is a condition on one row, not a role. Product, Governance, and Security are planning parties, not Agents roles: a decision this PRD assigns to them is recorded in the launch readiness register by the Release Operator, who acts on it under the rows below. The Release PM is the launch-governance party accountable for the launch decision (§3), distinct from the Release Operator; it holds no runtime permission, and the two `RQ-1` rows below that name it are recorded in the launch readiness register rather than exercised on the public surface. Rows carrying an `[ASSUMPTION A-n]` key were inferred by the 2026-09-09 reconciliation and are confirmed or corrected by Product before the first tenant is enabled (§8.1).

R21 (parent R34, FR-34): Gate Content-Bearing Execution On Payload Protection Availability. Live content-bearing execution must remain disabled while the `EXT-PROTECTION-1` register entry is not `Available`. The EventStore default protection service is a no-op, Agents registers no protector of its own, and the host composition (`EXT-HOST-1`) must bind a production engine before any content-bearing path runs or any production-like evidence is recorded. Ownership: the EventStore Maintainer delivers the engine (`EXT-PROTECTION-1`); the Platform Operator binds it in the host (`EXT-HOST-1`, FR-33); Security qualifies the production engine build and its signed identity (FR-33); the Release Operator owns the readiness record, provisions the qualified identity through `EXT-SECRETS-1`, and cannot clear the blocker by recording; the Agents Runtime Maintainer owns the blocker, the self-test, and the fail-closed paths.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C3: Do not execute dependency seams until the current register has an accepted Available record with passing exact-target verification. Committed allows contract work only (FR-21 and FR-34).
- C4: Keep protected content sealed and preserve tenant separation, audit, retention, claim-specific evidence and erasure requirements (PRD §§7–11).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- The confirmation flow preserves every version and supports guarded discovery, editing, regeneration, approval and resolution. Only the selected version posts exactly once, including recovery and expiry cases.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
