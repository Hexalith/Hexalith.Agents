---
type: "epic"
title: "Proposal Review And Approval Workflow"
parent: "initiative-agents"
covers: ["R13", "R14", "R15", "R16", "R17", "R18"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: []
status: "done"
---

# Proposal Review And Approval Workflow

## Description

Approvers can discover, edit, regenerate, approve, reject, abandon, or let Proposed Agent Replies expire, while all versions remain preserved and only an approved selected version can be posted.

## Outcome

Approvers can discover, change, approve, reject, or expire proposals with versions preserved and only the selected approved version posted under the historical acceptance set.

## Requirements

R1 (parent R13, FR-13): Create Proposed Agent Reply. When `hexa` is configured for Confirmation Response Mode, successful generation creates a Proposed Agent Reply linked to the Source Conversation and Agent Call.

R2 (parent R14, FR-14): Preserve All Proposal Versions. The system preserves every generated, edited, and regenerated content version for each Proposed Agent Reply.

R3 (parent R15, FR-15): Edit Proposed Reply. Authorized Approvers can edit Proposed Agent Reply content before approval.

R4 (parent R16, FR-16): Regenerate Proposed Reply. Authorized Approvers can request regeneration of a Proposed Agent Reply before approval.

R5 (parent R17, FR-17): Approve Proposed Reply. Authorized Approvers can approve a selected proposal version, causing it to be posted to the Source Conversation as `hexa`.

R6 (parent R18, FR-18): Resolve Proposed Reply Through Its Lifecycle States. A Proposed Agent Reply occupies exactly one of the states of the public `ProposedAgentReplyState` contract. Three states denote a proposal awaiting an Approver decision and differ only in what the latest version is: `Pending` (only generated versions exist), `Edited` (the latest version is human-edited), and `Regenerated` (the latest version was regenerated). Three states follow a decision to post: `Approved` (a version is approved and posting has not started), `PostingPending` (posting is in progress), and `PostingFailed` (posting failed; bounded retry available). Four states are terminal: `Posted` (the approved version is confirmed in the Conversation), `Rejected` (an Approver declined the proposal), `Abandoned` (an Approver or system policy withdrew it), and `Expired` (its `ExpiresAt` passed while awaiting a decision). `Unknown` is the FR-23 sentinel and is never a recorded state. A proposal is moved between states by authorized Approvers or by system policy, and every surface uses this one terminal set.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- Approvers can discover, change, approve, reject, or expire proposals with versions preserved and only the selected approved version posted under the historical acceptance set.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
- retrospective — _bmad-output/initiative-agents/tickets/epic-proposal-review-and-approval-workflow/epic-proposal-review-and-approval-workflow-retrospective.md

## Notes

Decision: Historical completion only, not current live conformance. Do not implement conflicting historical criteria.

Retrospective: _bmad-output/initiative-agents/tickets/epic-proposal-review-and-approval-workflow/epic-proposal-review-and-approval-workflow-retrospective.md
