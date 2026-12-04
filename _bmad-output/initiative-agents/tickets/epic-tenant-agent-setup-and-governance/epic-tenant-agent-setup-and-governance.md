---
type: "epic"
title: "Tenant Agent Setup And Governance"
parent: "initiative-agents"
covers: ["R1", "R2", "R3", "R4", "R5", "R6", "R7", "R26"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: []
status: "done"
---

# Tenant Agent Setup And Governance

## Description

Agent Administrators can configure `hexa` for a tenant with Party identity, provider/model selection, response mode, approver policy, lifecycle, and active content safety policy.

## Outcome

Tenant admins can configure and inspect lifecycle, Party linkage, provider/model, response mode, approver policy, and active safety under the historical acceptance set.

## Requirements

R1 (parent R1, FR-1): Configure `hexa`. The Platform Operator provisions `hexa` once per tenant at tenant enablement, as a create-only operation that establishes the stable Agent identity and tenant scope (FR-33, OQ-28). Provisioning also creates `hexa`'s Party identity in Hexalith.Parties — the provisioned Agent Party identity: owned by the Agents Service Principal, its id derived from the Agent id, and verified everywhere by that immutable id. The committed Parties contract selects an Organization-typed Party for `hexa` (Branch B) [ASSUMPTION A-27]. Live use requires `EXT-PARTIES-1` to be `Available` under §8. The provisioned identity is immutable for the life of the tenant and is never replaced merely because another Party type later becomes available. Tenant Agent Administrators then configure and activate it: display name, description, Agent Instructions, lifecycle state, and the selections and policies FR-5 through FR-7 define. No tenant role can create a second Agent, delete `hexa`, or change its Party identity in V1.

R2 (parent R2, FR-2): Link Agent To Party Identity. Tenant Agent Administrators can inspect, but not change, the Agent's Party identity, which FR-1 provisioning created so that `hexa` appears as a known AI participant when it posts to a Conversation.

R3 (parent R3, FR-3): Manage Agent Lifecycle. Tenant Agent Administrators can activate, disable, and inspect `hexa` lifecycle state. The public lifecycle states are `Draft` (provisioned, not yet valid for activation), `Active`, and `Disabled`; `Unknown` is the FR-23 sentinel. The per-tenant kill switch (FR-28) does not change the lifecycle state: while it is pulled, FR-25 reports the tenant as `Suspended`, an additive status value under FR-23, so an operator can tell a suspended tenant from a disabled Agent.

R4 (parent R4, FR-4): Manage Global Providers Aggregate. The Platform Operator can configure the Global Providers Aggregate with Provider records, model options, enabled/disabled state, versioned pricing metadata, capability limits, and Provider capability metadata needed for Agent selection.

R5 (parent R5, FR-5): Select Provider And Model Per Agent. Agent Administrators can select a Provider and model for `hexa` from the Global Providers Aggregate.

R6 (parent R6, FR-6): Configure Response Mode. Agent Administrators can configure `hexa` for Automatic Response Mode or Confirmation Response Mode.

R7 (parent R7, FR-7): Configure Approver Policy. Agent Administrators can define all Approvers through the Agent's Approver Policy, using the policy sources — Conversation Facilitator, predefined Parties, and tenant roles. The caller source is retired: `ApproverPolicySourceKind.Caller` is on the FR-23 deprecate-and-reject register, because the Eligible Approver predicate excludes the caller of every proposal the source could apply to. V1 resolves the Conversation Facilitator normatively from `ParticipantRole.Facilitator` (A-3).

R8 (parent R26, FR-26): Configure Content Safety And Prompt Policy. The Platform Operator, with the recorded approval of the Security owner named in the launch readiness register (FR-33), defines the active Content Safety Policy for `hexa`; a Tenant Agent Administrator may only add restrictions through a stricter mode-specific policy.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- Tenant admins can configure and inspect lifecycle, Party linkage, provider/model, response mode, approver policy, and active safety under the historical acceptance set.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
- retrospective — _bmad-output/initiative-agents/tickets/epic-tenant-agent-setup-and-governance/epic-tenant-agent-setup-and-governance-retrospective.md

## Notes

Decision: Historical completion only, not current live conformance. Do not implement conflicting historical criteria.

Retrospective: _bmad-output/initiative-agents/tickets/epic-tenant-agent-setup-and-governance/epic-tenant-agent-setup-and-governance-retrospective.md
