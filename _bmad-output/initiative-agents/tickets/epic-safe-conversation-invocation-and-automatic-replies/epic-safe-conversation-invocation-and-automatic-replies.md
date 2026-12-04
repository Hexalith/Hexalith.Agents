---
type: "epic"
title: "Safe Conversation Invocation And Automatic Replies"
parent: "initiative-agents"
covers: ["R8", "R9", "R10", "R11", "R12", "R19", "R20", "R21", "R27"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: []
status: "done"
---

# Safe Conversation Invocation And Automatic Replies

## Description

Conversation Participants can explicitly call `hexa` from a Conversation and receive a governed automatic reply, with authorization, context bounds, safety, dependency uncertainty, and failure handling enforced before side effects.

## Outcome

An explicit in-Conversation call yields one governed automatic reply or the recorded authorized failure before unsafe effects under the historical acceptance set.

## Requirements

R1 (parent R8, FR-8): Call Agent From Conversation. Authorized Conversation Participants can explicitly call `hexa` from a Source Conversation with a user prompt or request.

R2 (parent R9, FR-9): Build V1 Conversation Context. The system supplies the Agent with Conversation Context according to the configured Conversation Context Policy.

R3 (parent R10, FR-10): Handle Generation Failure. The system handles Provider failures, timeout, disabled Provider/model state, invalid context, Content Safety Policy failures, and policy failures without posting incomplete or unsafe Agent Responses.

R4 (parent R11, FR-11): Post Automatic Response. When `hexa` is configured for Automatic Response Mode, the system posts successful generated content to the Source Conversation as a Conversation Message attributed to the Agent's Party identity.

R5 (parent R12, FR-12): Prevent Automatic Posting When Policy Fails. The system prevents automatic posting when authorization, Agent lifecycle, the tenant kill switch, the Conversation Agent State (`Blocked` or `ExternallyRemoved`, FR-2), Provider/model, Party identity, Source Conversation access, Conversation Context Policy, Content Safety Policy, or generation status is invalid.

R6 (parent R19, FR-19): Enforce Tenant Isolation. The system enforces tenant isolation across Agent configuration, Provider selection, Agent Calls, Conversation Context, Proposed Agent Replies, Conversation posting, and Audit Evidence.

R7 (parent R20, FR-20): Enforce Role And Policy Authorization. The system enforces authorization for Agent administration, Provider administration, Agent Calls, proposal discovery, editing, regeneration, approval, rejection, abandonment, posting, and audit inspection.

R8 (parent R21, FR-21): Fail Closed On Dependency Uncertainty. The system fails closed when required Party, Conversation, Provider, Agent, tenant access, or approval policy state is missing, stale, ambiguous, disabled, or unavailable.

R9 (parent R27, FR-27): Enforce Safety Before Provider And Conversation Side Effects. The system applies Content Safety Policy to the prompt and authorized Conversation Context before Provider invocation, applies it to generated output before that output becomes a Conversation Message or an approvable Proposed Agent Reply, and applies it again to the exact version being approved — generated or human-edited — at approval time and before posting.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- An explicit in-Conversation call yields one governed automatic reply or the recorded authorized failure before unsafe effects under the historical acceptance set.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
- retrospective — _bmad-output/initiative-agents/tickets/epic-safe-conversation-invocation-and-automatic-replies/epic-safe-conversation-invocation-and-automatic-replies-retrospective.md

## Notes

Decision: Historical completion only, not current live conformance. Do not implement conflicting historical criteria.

Retrospective: _bmad-output/initiative-agents/tickets/epic-safe-conversation-invocation-and-automatic-replies/epic-safe-conversation-invocation-and-automatic-replies-retrospective.md
