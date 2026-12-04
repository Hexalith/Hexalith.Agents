---
type: "epic"
title: "Operational Visibility, Audit, Integration, And Launch Readiness"
parent: "initiative-agents"
covers: ["R22", "R23", "R24", "R25", "R28"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: []
status: "done"
---

# Operational Visibility, Audit, Integration, And Launch Readiness

## Description

Administrators, operators, and integration developers can manage Agents through UI/API contracts, inspect status and audit evidence, and enforce launch-readiness gates for metrics, latency, context, and cost posture.

## Outcome

The historical API/UI parity, evidence inspection, launch controls, and module integration completion are evidenced without claiming live qualification.

## Requirements

R1 (parent R22, FR-22): Provide Admin UI. The admin UI allows the Platform Operator to manage Global Providers Aggregate entries and tenant enablement, and allows Tenant Agent Administrators to configure `hexa`, inspect lifecycle state, configure Response Policy and Approver Policy, and view Agent operation and proposal status, each within the FR-33 matrix.

R2 (parent R23, FR-23): Provide API And Client Contracts. The system exposes stable API/client contracts for Provider administration, Agent configuration, Agent Calls, proposal workflow, status inspection, and audit inspection.

R3 (parent R24, FR-24): Capture Agent Audit Evidence. The system captures Audit Evidence for Agent configuration, Provider/model configuration, Agent Calls, generation attempts, proposal versions, edits, regenerations, approvals, rejections, abandonments, expirations, automatic posts, and final Conversation Messages.

R4 (parent R25, FR-25): Expose Operational Status. The system exposes status for Agent readiness, Provider/model readiness, recent Agent Call outcomes, proposal queues, generation failures, approval completion, and posting outcomes.

R5 (parent R28, FR-28): Define Launch Readiness Controls. V1 launch readiness requires the fixed metric thresholds, latency targets, full-context behavior, cost controls, audit governance, NFR-11 through NFR-14, external dependency availability, and the normative evidence authority in §11. The `RQ-1` input list below is the single definition of what the gate evaluates; §3, §11, and OQ-22 cite it and do not restate it.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- The historical API/UI parity, evidence inspection, launch controls, and module integration completion are evidenced without claiming live qualification.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
- retrospective — _bmad-output/initiative-agents/tickets/epic-operational-visibility-audit-integration-and-launch-readiness/epic-operational-visibility-audit-integration-and-launch-readiness-retrospective.md
- retained conformance report — _bmad-output/implementation-artifacts/4-5-governance-conformance-report.md

## Notes

Decision: Historical completion only, not current live conformance. Do not implement conflicting historical criteria.

Retrospective: _bmad-output/initiative-agents/tickets/epic-operational-visibility-audit-integration-and-launch-readiness/epic-operational-visibility-audit-integration-and-launch-readiness-retrospective.md
