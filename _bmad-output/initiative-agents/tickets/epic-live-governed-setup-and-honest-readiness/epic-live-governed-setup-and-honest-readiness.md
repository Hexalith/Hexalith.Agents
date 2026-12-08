---
type: "epic"
title: "Live Governed Setup And Honest Readiness"
parent: "initiative-agents"
covers: ["R1", "R2", "R3", "R4", "R5", "R6", "R7", "R19", "R20", "R21", "R22", "R23", "R24", "R25", "R28", "R29", "R30", "R32", "R33", "R34"]
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md"]
after: []
status: "in-progress"
---

# Live Governed Setup And Honest Readiness

## Description

Agent Administrators can configure **hexa** through live public operations and receive an authoritative tenant-scoped explanation of lifecycle, setup validity, Provider state, and callability.

## Outcome

Authorized tenant setup is usable over live operations, with authoritative readiness and current provider state, trusted identity, fail-closed protection and host gates, and reproducible qualification evidence.

## Requirements

R1 (parent R1, FR-1): Configure `hexa`. The Platform Operator provisions `hexa` once per tenant at tenant enablement, as a create-only operation that establishes the stable Agent identity and tenant scope (FR-33, OQ-28). Provisioning also creates `hexa`'s Party identity in Hexalith.Parties — the provisioned Agent Party identity: owned by the Agents Service Principal, its id derived from the Agent id, and verified everywhere by that immutable id. The committed Parties contract selects an Organization-typed Party for `hexa` (Branch B) [ASSUMPTION A-27]. Live use requires `EXT-PARTIES-1` to be `Available` under §8. The provisioned identity is immutable for the life of the tenant and is never replaced merely because another Party type later becomes available. Tenant Agent Administrators then configure and activate it: display name, description, Agent Instructions, lifecycle state, and the selections and policies FR-5 through FR-7 define. No tenant role can create a second Agent, delete `hexa`, or change its Party identity in V1.

R2 (parent R2, FR-2): Link Agent To Party Identity. Tenant Agent Administrators can inspect, but not change, the Agent's Party identity, which FR-1 provisioning created so that `hexa` appears as a known AI participant when it posts to a Conversation.

R3 (parent R3, FR-3): Manage Agent Lifecycle. Tenant Agent Administrators can activate, disable, and inspect `hexa` lifecycle state. The public lifecycle states are `Draft` (provisioned, not yet valid for activation), `Active`, and `Disabled`; `Unknown` is the FR-23 sentinel. The per-tenant kill switch (FR-28) does not change the lifecycle state: while it is pulled, FR-25 reports the tenant as `Suspended`, an additive status value under FR-23, so an operator can tell a suspended tenant from a disabled Agent.

R4 (parent R4, FR-4): Manage Global Providers Aggregate. The Platform Operator can configure the Global Providers Aggregate with Provider records, model options, enabled/disabled state, versioned pricing metadata, capability limits, and Provider capability metadata needed for Agent selection.

R5 (parent R5, FR-5): Select Provider And Model Per Agent. Agent Administrators can select a Provider and model for `hexa` from the Global Providers Aggregate.

R6 (parent R6, FR-6): Configure Response Mode. Agent Administrators can configure `hexa` for Automatic Response Mode or Confirmation Response Mode.

R7 (parent R7, FR-7): Configure Approver Policy. Agent Administrators can define all Approvers through the Agent's Approver Policy, using the policy sources — Conversation Facilitator, predefined Parties, and tenant roles. The caller source is retired: `ApproverPolicySourceKind.Caller` is on the FR-23 deprecate-and-reject register, because the Eligible Approver predicate excludes the caller of every proposal the source could apply to. V1 resolves the Conversation Facilitator normatively from `ParticipantRole.Facilitator` (A-3).

R8 (parent R19, FR-19): Enforce Tenant Isolation. The system enforces tenant isolation across Agent configuration, Provider selection, Agent Calls, Conversation Context, Proposed Agent Replies, Conversation posting, and Audit Evidence.

R9 (parent R20, FR-20): Enforce Role And Policy Authorization. The system enforces authorization for Agent administration, Provider administration, Agent Calls, proposal discovery, editing, regeneration, approval, rejection, abandonment, posting, and audit inspection.

R10 (parent R21, FR-21): Fail Closed On Dependency Uncertainty. The system fails closed when required Party, Conversation, Provider, Agent, tenant access, or approval policy state is missing, stale, ambiguous, disabled, or unavailable.

R11 (parent R22, FR-22): Provide Admin UI. The admin UI allows the Platform Operator to manage Global Providers Aggregate entries and tenant enablement, and allows Tenant Agent Administrators to configure `hexa`, inspect lifecycle state, configure Response Policy and Approver Policy, and view Agent operation and proposal status, each within the FR-33 matrix.

R12 (parent R23, FR-23): Provide API And Client Contracts. The system exposes stable API/client contracts for Provider administration, Agent configuration, Agent Calls, proposal workflow, status inspection, and audit inspection.

R13 (parent R24, FR-24): Capture Agent Audit Evidence. The system captures Audit Evidence for Agent configuration, Provider/model configuration, Agent Calls, generation attempts, proposal versions, edits, regenerations, approvals, rejections, abandonments, expirations, automatic posts, and final Conversation Messages.

R14 (parent R25, FR-25): Expose Operational Status. The system exposes status for Agent readiness, Provider/model readiness, recent Agent Call outcomes, proposal queues, generation failures, approval completion, and posting outcomes.

R15 (parent R28, FR-28): Define Launch Readiness Controls. V1 launch readiness requires the fixed metric thresholds, latency targets, full-context behavior, cost controls, audit governance, NFR-11 through NFR-14, external dependency availability, and the normative evidence authority in §11. The `RQ-1` input list below is the single definition of what the gate evaluates; §3, §11, and OQ-22 cite it and do not restate it.

R16 (parent R29, FR-29): Distinguish Accepted Configuration From Confirmed Configuration. Administrative writes to Agent and Provider configuration expose an authoritative acceptance stage distinct from read-model confirmation, so an administrator can tell a durable decision from a not-yet-visible projection.

R17 (parent R30, FR-30): Provide Governance Operations. The public UI and API/client contracts expose governance operations to the roles defined in FR-33. FR-23 compatibility rules apply to every operation.

R18 (parent R32, FR-32): Configure Tenant Cost Caps And Consumption Bounds. The Platform Operator or Release Operator configures the per-tenant monthly and per-call cost caps and the per-Party and per-Conversation rate limits that FR-28 and NFR-10 enforce; the Tenant Agent Administrator may lower any of them for their own tenant but never raise them, and separately configures the per-proposal regeneration ceiling (FR-33).

R19 (parent R33, FR-33): Define Authorization Roles And Scopes. Every authorization rule in this PRD resolves to one of six Agents roles at a stated scope: Platform Operator, Tenant Agent Administrator, Approver, Conversation Participant, Compliance Inspector, and Release Operator. The Conversation Facilitator is a Conversations role that the block, clear, and automatic-post abandon rows use as an authority, and Security approval is a condition on one row, not a role. Product, Governance, and Security are planning parties, not Agents roles: a decision this PRD assigns to them is recorded in the launch readiness register by the Release Operator, who acts on it under the rows below. The Release PM is the launch-governance party accountable for the launch decision (§3), distinct from the Release Operator; it holds no runtime permission, and the two `RQ-1` rows below that name it are recorded in the launch readiness register rather than exercised on the public surface. Rows carrying an `[ASSUMPTION A-n]` key were inferred by the 2026-09-09 reconciliation and are confirmed or corrected by Product before the first tenant is enabled (§8.1).

R20 (parent R34, FR-34): Gate Content-Bearing Execution On Payload Protection Availability. Live content-bearing execution must remain disabled while the `EXT-PROTECTION-1` register entry is not `Available`. The EventStore default protection service is a no-op, Agents registers no protector of its own, and the host composition (`EXT-HOST-1`) must bind a production engine before any content-bearing path runs or any production-like evidence is recorded. Ownership: the EventStore Maintainer delivers the engine (`EXT-PROTECTION-1`); the Platform Operator binds it in the host (`EXT-HOST-1`, FR-33); Security qualifies the production engine build and its signed identity (FR-33); the Release Operator owns the readiness record, provisions the qualified identity through `EXT-SECRETS-1`, and cannot clear the blocker by recording; the Agents Runtime Maintainer owns the blocker, the self-test, and the fail-closed paths.

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C3: Do not execute dependency seams until the current register has an accepted Available record with passing exact-target verification. Committed allows contract work only (FR-21 and FR-34).
- C4: Keep protected content sealed and preserve tenant separation, audit, retention, claim-specific evidence and erasure requirements (PRD §§7–11).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- Authorized tenant setup is usable over live operations, with authoritative readiness and current provider state, trusted identity, fail-closed protection and host gates, and reproducible qualification evidence.

## References

- parent — _bmad-output/initiative-agents/initiative-agents.md#requirements
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
- Story 5.4 companion — _bmad-output/initiative-agents/spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md

## Notes

Decision: 2026-12-07 — EventStore owner decision recorded: `EXT-PROTECTION-1` is **not deliverable now** using existing evidence only (closing the [2026-12-07 handoff](../../spec-story-5-4-dependency-unblock/eventstore-protection-owner-draft-2026-12-05.md) as explicit non-delivery, without sending a reply email or running qualification). No accepted EventStore/Platform commit pair, installed engine binary SHA-256, or supportable integration date exists (withdrawn loop 1–7 candidates stay withdrawn; observed `origin/main` heads EventStore `65f49f196c3025fed383b595d991f1514e61b2b3` and Platform `3c3777f59df2154979777224bac5b659441dcb69` are unqualified observations only). The Phase 0 command is not register-ready: only the unchanged 41-case `plan.json` SHA-256 (`c1e7759a2687c122dd182aa48f1828e531166c0157a04b2ae0eba35e9ac4d10c`) is pinned, while `accepted-profile.json` (`ext-protection-1-profile/v3`), `ProtectionProfileSha256=`, `ProtectionPlatformTargetCommit=`, installed `engineBinary`, the three independent `.NET 11` role-installation/v2 closures (`executor`, `observer`, `enrollment`), disjoint role/capability P-256 anchors and inert credentials, `query-signing-availability` with its permission grant, and Platform's `protection-owner-return.json` are absent. Installed 41-case results (`P01`–`P41`) are **0 passed, 0 failed, 41 not run** (`liveExecuted: false`, `installed41CaseQualification: false`, `physicalCopyQualification: false`); retained offline, loop-10 `.NET 10` source, and earlier disposable OpenBao 2.6.2 tests are not installed Level 4 proof. Missing items remain classified as **Unsupported** on existing evidence under the unchanged contract (operational OpenBao/HMAC with `ObservedRevival`, unapplied A1 ERC/OpenBao 2.6.2 under `DurabilityPolicy.None` for physical-copy non-revival and survivor recovery, the deferred D2 Luna/PostgreSQL/GCS candidate across survivor migration, atomic cut/exact-original lookup, independent nonrollback currentness, total-appliance survivor recovery and adapter gaps, and excluded AWS) and **Pending** (qualified `.NET 11` commit pair/release/date, accepted v3 profile/command pins, installed roles/authorities/signing readiness/observer/cells/Host FR-34/cgroup v2 `NoSwap`/copy-policy/legacy 8 MiB allowances, fresh native plus `R11-BH-2`/`R7-BH-7` source verification, 28/28 null operational owner returns and scope/cost/operator/deputy decisions, and later authorized Phase 0 execution of `P01`–`P41`). All existing gates remain preserved unchanged: `EXT-PROTECTION-1` stays `Uncommitted` in the untouched dependency register, `OQ-5.4-1` Platform cohort qualification remains on hold, Story 5.4 remains in progress with Live proof blocked until all four consuming integrations are `Available` at exact installed targets, Story 5.5 stays unstarted and gated by 5.4, Story 6.1 stays on live hold, no fixture or source results are substituted, and the October 28 advanced-custody deferral (`DEC-5.4-MVP-CUSTODY-2026-10-28`) remains operative without reopening provisioning.

Decision: 2026-12-07 — Keep Story 5.4 (trusted identity and approver readiness) in progress and first on the critical path. Keep Story 5.5 (authoritative readiness and provider-state contracts) unstarted and gated by 5.4. The December 6 fixes are done as local slices only. The [migration verification](evidence-v6/story-5-4-migration-target-scope-evidence.md) records 7,651 passing Release/package tests, a full Debug/source Local gate still blocked at FrontComposer, and a Live refusal for Parties, Conversations, Platform secrets and Platform host, with zero external calls. EventStore payload protection is the separate Phase 0 prerequisite, not a fifth refusal. Unchanged requirements, existing build plans and downstream holds still apply.

1. The [reviewed handoff](../../spec-story-5-4-dependency-unblock/eventstore-protection-owner-draft-2026-12-05.md) was sent directly to the EventStore Maintainer on 2026-12-07 after authorization. It asks for an exact paired target and supported date, a reproducible Phase 0 command with pinned installed inputs, and exact-target installed evidence or explicit non-delivery. The owner decision above closes this request as non-delivery. Reconcile a replacement only if the owner later supplies a complete commitment.
2. If the owner supplies a complete commitment, reconcile and obtain acceptance of the exact target and installed inputs before any cohort attempt. Follow the [bounded owner-qualification sequence](../../external-dependency-register.md#oq-54-1--bounded-owner-qualification-cohort) and retain original evidence. If the response is incomplete or confirms non-delivery, record the missing items or disposition, keep protection uncommitted and Platform qualification on hold, and bring the blocked schedule back to the project owner. Do not substitute fixture results, move Story 5.5 forward, or reopen advanced custody.
3. Resume Story 5.4 Live proof only when all four consuming integrations are Available at their exact installed targets. The Agents Runtime Maintainer still owes the full Story 5.4 acceptance evidence, including persisted signed replay, denial recovery, tenant isolation, and safe API/UI approver parity. Only completion of 5.4 clears its gate on 5.5.

Decision: 2026-12-05 — Keep Story 5.4 in progress and prioritize the approved identity and operational-security milestone. Continue contract, package, and local fail-closed work without executing unavailable seams or reopening advanced custody provisioning. The first live blocker is `EXT-PROTECTION-1`, EventStore payload protection. The EventStore Maintainer handoff requests an immutable target, a supportable integration date, a reproducible Phase 0 command, and complete installed Level 4 evidence or explicit non-delivery. Keep the handoff unsent pending separate authorization. After complete replacement commitments and installed inputs are accepted, follow [the bounded owner-qualification cohort](../../external-dependency-register.md#oq-541--bounded-owner-qualification-cohort) for Platform protection, secrets, host refusal, and mutual cases. Coordinate Parties custody and Human binding with Platform, then require Conversations' independent receiver and six-seam evidence before full Story 5.4 live proof. Existing commitments and acceptance criteria are unchanged. Keep [Story 6.1 automatic interaction recovery](../epic-one-safe-automatic-conversation-response/tickets/story-start-and-recover-an-automatic-interaction-plan.md) on live hold until its own gates pass.

Decision: 2026-12-05 — Replan only the approved Story 5.4 operational-security milestone. The [Platform owner record](../../../../references/Hexalith.Platform/docs/implementation/story-5-4-coupled-delivery-2026-10-25/owner-decisions.json) reports under `historicalWriteArchiveDiscovery` that no archive was located in the inspected sources and availability remains unknown. Keep preservation blocked and its acceptance fields unset. Draft an unsent Platform owner request for authenticated Secret write coverage from the original revision through retirement, separate Memories PostgreSQL/TLS and Agents register owner dispositions, or an explicit disposition of the still-unresolved gap. If no archive is delivered, recommend independent profile evidence preparation, separate data and metadata access-scope evidence, and ordinary backup-policy evidence through the existing owner record. This does not authorize credential changes, recovery, maintenance, or Live qualification. Historical restore is not all-copy erasure. No ticket, dependency availability, acceptance criteria, advanced custody deferral, or Live ordering changes.
