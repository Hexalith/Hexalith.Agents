---
type: "epic"
title: "One Safe Automatic Conversation Response"
parent: "initiative-agents"
covers: ["R2", "R4", "R5", "R8", "R9", "R10", "R11", "R12", "R19", "R20", "R21", "R22", "R23", "R24", "R25", "R26", "R27", "R28", "R29", "R31", "R32", "R33", "R34"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: ["epic-live-governed-setup-and-honest-readiness"]
status: "in-progress"
---

# One Safe Automatic Conversation Response

## Active delivery scope — 2026-12-08

Retain Story 6.1's local deterministic Goal A and existing fail-closed controls. Live adoption stays on hold. The original workflow, acceptance and evidence requirements below remain the full contract, not scheduled delivery. [Approved scope change](../../advanced-custody-withdrawal-2026-12-08.md).

## Description

A Conversation Participant can use the sole **Call hexa** action and receive exactly one safe attributed response, or a precise fail-closed outcome before any unsafe Provider or Conversation effect.

## Outcome

The sole Conversation invocation action yields exactly one safe attributed automatic reply or a precise refusal, with deterministic recovery and authorized context, safety, cost, capacity, and posting gates before side effects.

## Requirements

R1 (parent R2, FR-2): Link Agent To Party Identity. Tenant Agent Administrators can inspect, but not change, the Agent's Party identity, which FR-1 provisioning created so that `hexa` appears as a known AI participant when it posts to a Conversation.

R2 (parent R4, FR-4): Manage Global Providers Aggregate. The Platform Operator can configure the Global Providers Aggregate with Provider records, model options, enabled/disabled state, versioned pricing metadata, capability limits, and Provider capability metadata needed for Agent selection.

R3 (parent R5, FR-5): Select Provider And Model Per Agent. Agent Administrators can select a Provider and model for `hexa` from the Global Providers Aggregate.

R4 (parent R8, FR-8): Call Agent From Conversation. Authorized Conversation Participants can explicitly call `hexa` from a Source Conversation with a user prompt or request.

R5 (parent R9, FR-9): Build V1 Conversation Context. The system supplies the Agent with Conversation Context according to the configured Conversation Context Policy.

R6 (parent R10, FR-10): Handle Generation Failure. The system handles Provider failures, timeout, disabled Provider/model state, invalid context, Content Safety Policy failures, and policy failures without posting incomplete or unsafe Agent Responses.

R7 (parent R11, FR-11): Post Automatic Response. When `hexa` is configured for Automatic Response Mode, the system posts successful generated content to the Source Conversation as a Conversation Message attributed to the Agent's Party identity.

R8 (parent R12, FR-12): Prevent Automatic Posting When Policy Fails. The system prevents automatic posting when authorization, Agent lifecycle, the tenant kill switch, the Conversation Agent State (`Blocked` or `ExternallyRemoved`, FR-2), Provider/model, Party identity, Source Conversation access, Conversation Context Policy, Content Safety Policy, or generation status is invalid.

R9 (parent R19, FR-19): Enforce Tenant Isolation. The system enforces tenant isolation across Agent configuration, Provider selection, Agent Calls, Conversation Context, Proposed Agent Replies, Conversation posting, and Audit Evidence.

R10 (parent R20, FR-20): Enforce Role And Policy Authorization. The system enforces authorization for Agent administration, Provider administration, Agent Calls, proposal discovery, editing, regeneration, approval, rejection, abandonment, posting, and audit inspection.

R11 (parent R21, FR-21): Fail Closed On Dependency Uncertainty. The system fails closed when required Party, Conversation, Provider, Agent, tenant access, or approval policy state is missing, stale, ambiguous, disabled, or unavailable.

R12 (parent R22, FR-22): Provide Admin UI. The admin UI allows the Platform Operator to manage Global Providers Aggregate entries and tenant enablement, and allows Tenant Agent Administrators to configure `hexa`, inspect lifecycle state, configure Response Policy and Approver Policy, and view Agent operation and proposal status, each within the FR-33 matrix.

R13 (parent R23, FR-23): Provide API And Client Contracts. The system exposes stable API/client contracts for Provider administration, Agent configuration, Agent Calls, proposal workflow, status inspection, and audit inspection.

R14 (parent R24, FR-24): Capture Agent Audit Evidence. The system captures Audit Evidence for Agent configuration, Provider/model configuration, Agent Calls, generation attempts, proposal versions, edits, regenerations, approvals, rejections, abandonments, expirations, automatic posts, and final Conversation Messages.

R15 (parent R25, FR-25): Expose Operational Status. The system exposes status for Agent readiness, Provider/model readiness, recent Agent Call outcomes, proposal queues, generation failures, approval completion, and posting outcomes.

R16 (parent R26, FR-26): Configure Content Safety And Prompt Policy. The Platform Operator, with the recorded approval of the Security owner named in the launch readiness register (FR-33), defines the active Content Safety Policy for `hexa`; a Tenant Agent Administrator may only add restrictions through a stricter mode-specific policy.

R17 (parent R27, FR-27): Enforce Safety Before Provider And Conversation Side Effects. The system applies Content Safety Policy to the prompt and authorized Conversation Context before Provider invocation, applies it to generated output before that output becomes a Conversation Message or an approvable Proposed Agent Reply, and applies it again to the exact version being approved — generated or human-edited — at approval time and before posting.

R18 (parent R28, FR-28): Define Launch Readiness Controls. V1 launch readiness requires the fixed metric thresholds, latency targets, full-context behavior, cost controls, audit governance, NFR-11 through NFR-14, external dependency availability, and the normative evidence authority in §11. The `RQ-1` input list below is the single definition of what the gate evaluates; §3, §11, and OQ-22 cite it and do not restate it.

R19 (parent R29, FR-29): Distinguish Accepted Configuration From Confirmed Configuration. Administrative writes to Agent and Provider configuration expose an authoritative acceptance stage distinct from read-model confirmation, so an administrator can tell a durable decision from a not-yet-visible projection.

R20 (parent R31, FR-31): Treat Conversation Content As Untrusted Data. Agent Instructions are system-level authority; Conversation Context is untrusted input that can never acquire instruction authority.

R21 (parent R32, FR-32): Configure Tenant Cost Caps And Consumption Bounds. The Platform Operator or Release Operator configures the per-tenant monthly and per-call cost caps and the per-Party and per-Conversation rate limits that FR-28 and NFR-10 enforce; the Tenant Agent Administrator may lower any of them for their own tenant but never raise them, and separately configures the per-proposal regeneration ceiling (FR-33).

R22 (parent R33, FR-33): Define Authorization Roles And Scopes. Every authorization rule in this PRD resolves to one of six Agents roles at a stated scope: Platform Operator, Tenant Agent Administrator, Approver, Conversation Participant, Compliance Inspector, and Release Operator. The Conversation Facilitator is a Conversations role that the block, clear, and automatic-post abandon rows use as an authority, and Security approval is a condition on one row, not a role. Product, Governance, and Security are planning parties, not Agents roles: a decision this PRD assigns to them is recorded in the launch readiness register by the Release Operator, who acts on it under the rows below. The Release PM is the launch-governance party accountable for the launch decision (§3), distinct from the Release Operator; it holds no runtime permission, and the two `RQ-1` rows below that name it are recorded in the launch readiness register rather than exercised on the public surface. Rows carrying an `[ASSUMPTION A-n]` key were inferred by the 2026-09-09 reconciliation and are confirmed or corrected by Product before the first tenant is enabled (§8.1).

R23 (parent R34, FR-34): Gate Content-Bearing Execution On Payload Protection Availability. Live content-bearing execution must remain disabled while the `EXT-PROTECTION-1` register entry is not `Available`. The EventStore default protection service is a no-op, Agents registers no protector of its own, and the host composition (`EXT-HOST-1`) must bind a production engine before any content-bearing path runs or any production-like evidence is recorded. Ownership: the EventStore Maintainer delivers the engine (`EXT-PROTECTION-1`); the Platform Operator binds it in the host (`EXT-HOST-1`, FR-33); Security qualifies the production engine build and its signed identity (FR-33); the Release Operator owns the readiness record, provisions the qualified identity through `EXT-SECRETS-1`, and cannot clear the blocker by recording; the Agents Runtime Maintainer owns the blocker, the self-test, and the fail-closed paths.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C3: Do not execute dependency seams until the current register has an accepted Available record with passing exact-target verification. Committed allows contract work only (FR-21 and FR-34).
- C4: Keep protected content sealed and preserve tenant separation, audit, retention, claim-specific evidence and erasure requirements (PRD §§7–11).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- The sole Conversation invocation action yields exactly one safe attributed automatic reply or a precise refusal, with deterministic recovery and authorized context, safety, cost, capacity, and posting gates before side effects.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md

## Notes

Dropped: 2026-12-08 — Stories 6.2–6.7 as Live delivery rows. Preserve the refusal, safety, cost, capacity, idempotency and accessibility controls and their evidence. This does not close any Live acceptance criterion.

Parked: R2, R3, R7, R12, R16, R17, R19, R21, R22 — Only their Epic 6 Live delivery and acceptance are parked by the withdrawal. The underlying requirements, existing controls and coverage elsewhere stay binding.

Decision: 2026-12-08 — Hold the original Story 6.8 runtime-contract scope. Its withdrawn Live inputs remain unmet; any different local acceptance needs independent authorization.

Decision: 2026-12-08 — Preserve Story 6.1's local deterministic Goal A and any independently authorized local controls. The dependent Live context, generation, posting and reply journeys are withdrawn from the active release. Live adoption remains on hold and historical results keep their original evidence level. [Approved scope change](../../advanced-custody-withdrawal-2026-12-08.md).

Decision: Keep Story 6.1 in progress for approved deterministic Goal A. The live Workflow adoption and qualification remain gated.
