---
type: "initiative"
title: "Hexalith Agents"
status: "in-progress"
sources: ["_bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md"]
companions: ["_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md", "_bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md", "_bmad-output/initiative-agents/ux-agents-2026-06-23/EXPERIENCE.md", "_bmad-output/initiative-agents/external-dependency-register.md", "_bmad-output/initiative-agents/launch-readiness-register.md", "_bmad-output/initiative-agents/spec-agents/spec-agents.md", "docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md", "_bmad-output/initiative-agents/solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md", "_bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md"]
---

# Hexalith Agents

## Active staged V1 delivery scope — 2026-12-26

Active delivery follows the Project Owner's landed [2026-12-26 Staged V1 Scope Amendment](scope-amendment-2026-12-26-staged-v1-claim-check.md), updated [PRD](prd-agents-2026-06-23/prd-agents-2026-06-23.md), [ADR-0001](../../docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md) (**Option 3b + Option 4**), and [Solution Design](solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md), superseding the [December 8 advanced-custody withdrawal](advanced-custody-withdrawal-2026-12-08.md) for active scheduling:

- **`RQ-R0` (Live Operational Control Plane — first):** Live tenant `hexa` setup, `NC-5.3` platform Provider catalog & enablement closure, live EventStore/Dapr host, OpenBao HMAC/secrets, trusted-envelope replay admission, durable content-free denial spool, unbundled live Branch B + current Human binding (`EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1`), per-family `AgentDependencyAvailabilityFilter`, and simplified `SoloOperatorV1` audited release-manifest readiness recording. Content-bearing execution stays disabled.
- **`RQ-R1a` (Optional Ephemeral Automatic-Only Checkpoint — €0 extra storage):** Optional fast validation step in Epic 6 where `hexa` posts Automatic replies and discards transient text from memory immediately with zero persisted sensitive text in Agents (`EXT-CONTENT-VAULT-1` not required).
- **`RQ-R1b` (Shippable Conversational V1 — Automatic + Confirmation):** Full core V1 Automatic and Confirmation workflows (Story 5.8, Epics 6 and 7, and active Epic 8) backed by the **Claim-Check Content Vault** (`EXT-CONTENT-VAULT-1`, 100% content-free EventStore/Workflow, 30-day post-terminal vault TTL + tombstone receipt, `B <= 7 days` vault backups + restore quarantine, 365+ day content-free FR-24 audit), `SingleNodePilot` on `192.168.1.30`, Provider `retry budget = 0`, `AgentInteractionStatus.SafetyFailed`, concurrency-before-rate (no rate consumption), and Conversation-approved deletion (`EXT-CONV-AI-1` seam 6). Backend/API + Admin UI qualification may complete before Conversation UI trigger integration (`EXT-CONV-UI-1` / Story 6.7).
- **`RQ-R2` (Regulated Enterprise Governance — parked and fail-closed):** Legal Hold (`8.1`), encrypted Audit Export (`8.2` / `EXT-EXPORT-STORE-1`), `ClassUtcRange` & human-origin bulk deletion (`8.3`), monolithic 4-record + 365-day post-erasure Parties history custody (`5.4` / `EXT-PARTIES-HISTORY-CUSTODY-1`), advanced host/secrets deletion signing (`EXT-HOST-GOVERNANCE-1`, `EXT-SECRETS-CUSTODY-1`), in-stream EventStore payload protection (`EXT-PROTECTION-1`), multi-signer `ArchitectureDecisionCatalog` (`DualControlV1`), non-zero Provider retries (`OQ-37`), and two-party Compliance Inspector post-hoc/wide case governance.

Existing fail-closed runtime guards (`AgentLaunchReadinessPolicy`, `AgentDependencyAvailabilityFilter`), `EXT-*` `AcceptedStatus` pins, and `RQ-1` / `RQ-R0` / `RQ-R1a` / `RQ-R1b` = **NOT READY** remain enforced until Architecture Spine body alignment (`AD-14`, `AD-17`, `AD-22`, `AD-27`, `OperationGateMatrix`), replacement 9-field owner commitments, implementation, and live Level 4/5 qualification pass. Historical December 8 withdrawal and December 25 reviews ([dependency review](reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md), [custody feasibility](reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md), [custody evidence](reviews-2026-12-25/story-5-4-custody-evidence-2026-12-25.md)) are preserved as provenance.

## Description

Hexalith Agents brings named, governed AI participants into tenant-scoped Hexalith conversations. The V1 participant, hexa, answers only explicit calls through the Conversation-owned entry point.

## Outcome

Participants receive an attributable governed automatic response or a confirmed reply that is posted only after an eligible approver approves its selected version.

## Requirements

R1 (FR-1): Configure `hexa`. The Platform Operator provisions `hexa` once per tenant at tenant enablement, as a create-only operation that establishes the stable Agent identity and tenant scope (FR-33, OQ-28). Provisioning also creates `hexa`'s Party identity in Hexalith.Parties — the provisioned Agent Party identity: owned by the Agents Service Principal, its id derived from the Agent id, and verified everywhere by that immutable id. The committed Parties contract selects an Organization-typed Party for `hexa` (Branch B) [ASSUMPTION A-27]. Live use requires `EXT-PARTIES-1` to be `Available` under §8. The provisioned identity is immutable for the life of the tenant and is never replaced merely because another Party type later becomes available. Tenant Agent Administrators then configure and activate it: display name, description, Agent Instructions, lifecycle state, and the selections and policies FR-5 through FR-7 define. No tenant role can create a second Agent, delete `hexa`, or change its Party identity in V1.

R2 (FR-2): Link Agent To Party Identity. Tenant Agent Administrators can inspect, but not change, the Agent's Party identity, which FR-1 provisioning created so that `hexa` appears as a known AI participant when it posts to a Conversation.

R3 (FR-3): Manage Agent Lifecycle. Tenant Agent Administrators can activate, disable, and inspect `hexa` lifecycle state. The public lifecycle states are `Draft` (provisioned, not yet valid for activation), `Active`, and `Disabled`; `Unknown` is the FR-23 sentinel. The per-tenant kill switch (FR-28) does not change the lifecycle state: while it is pulled, FR-25 reports the tenant as `Suspended`, an additive status value under FR-23, so an operator can tell a suspended tenant from a disabled Agent.

R4 (FR-4): Manage Global Providers Aggregate. The Platform Operator can configure the Global Providers Aggregate with Provider records, model options, enabled/disabled state, versioned pricing metadata, capability limits, and Provider capability metadata needed for Agent selection.

R5 (FR-5): Select Provider And Model Per Agent. Agent Administrators can select a Provider and model for `hexa` from the Global Providers Aggregate.

R6 (FR-6): Configure Response Mode. Agent Administrators can configure `hexa` for Automatic Response Mode or Confirmation Response Mode.

R7 (FR-7): Configure Approver Policy. Agent Administrators can define all Approvers through the Agent's Approver Policy, using the policy sources — Conversation Facilitator, predefined Parties, and tenant roles. The caller source is retired: `ApproverPolicySourceKind.Caller` is on the FR-23 deprecate-and-reject register, because the Eligible Approver predicate excludes the caller of every proposal the source could apply to. V1 resolves the Conversation Facilitator normatively from `ParticipantRole.Facilitator` (A-3).

R8 (FR-8): Call Agent From Conversation. Authorized Conversation Participants can explicitly call `hexa` from a Source Conversation with a user prompt or request.

R9 (FR-9): Build V1 Conversation Context. The system supplies the Agent with Conversation Context according to the configured Conversation Context Policy.

R10 (FR-10): Handle Generation Failure. The system handles Provider failures, timeout, disabled Provider/model state, invalid context, Content Safety Policy failures, and policy failures without posting incomplete or unsafe Agent Responses.

R11 (FR-11): Post Automatic Response. When `hexa` is configured for Automatic Response Mode, the system posts successful generated content to the Source Conversation as a Conversation Message attributed to the Agent's Party identity.

R12 (FR-12): Prevent Automatic Posting When Policy Fails. The system prevents automatic posting when authorization, Agent lifecycle, the tenant kill switch, the Conversation Agent State (`Blocked` or `ExternallyRemoved`, FR-2), Provider/model, Party identity, Source Conversation access, Conversation Context Policy, Content Safety Policy, or generation status is invalid.

R13 (FR-13): Create Proposed Agent Reply. When `hexa` is configured for Confirmation Response Mode, successful generation creates a Proposed Agent Reply linked to the Source Conversation and Agent Call.

R14 (FR-14): Preserve All Proposal Versions. The system preserves every generated, edited, and regenerated content version for each Proposed Agent Reply.

R15 (FR-15): Edit Proposed Reply. Authorized Approvers can edit Proposed Agent Reply content before approval.

R16 (FR-16): Regenerate Proposed Reply. Authorized Approvers can request regeneration of a Proposed Agent Reply before approval.

R17 (FR-17): Approve Proposed Reply. Authorized Approvers can approve a selected proposal version, causing it to be posted to the Source Conversation as `hexa`.

R18 (FR-18): Resolve Proposed Reply Through Its Lifecycle States. A Proposed Agent Reply occupies exactly one of the states of the public `ProposedAgentReplyState` contract. Three states denote a proposal awaiting an Approver decision and differ only in what the latest version is: `Pending` (only generated versions exist), `Edited` (the latest version is human-edited), and `Regenerated` (the latest version was regenerated). Three states follow a decision to post: `Approved` (a version is approved and posting has not started), `PostingPending` (posting is in progress), and `PostingFailed` (posting failed; bounded retry available). Four states are terminal: `Posted` (the approved version is confirmed in the Conversation), `Rejected` (an Approver declined the proposal), `Abandoned` (an Approver or system policy withdrew it), and `Expired` (its `ExpiresAt` passed while awaiting a decision). `Unknown` is the FR-23 sentinel and is never a recorded state. A proposal is moved between states by authorized Approvers or by system policy, and every surface uses this one terminal set.

R19 (FR-19): Enforce Tenant Isolation. The system enforces tenant isolation across Agent configuration, Provider selection, Agent Calls, Conversation Context, Proposed Agent Replies, Conversation posting, and Audit Evidence.

R20 (FR-20): Enforce Role And Policy Authorization. The system enforces authorization for Agent administration, Provider administration, Agent Calls, proposal discovery, editing, regeneration, approval, rejection, abandonment, posting, and audit inspection.

R21 (FR-21): Fail Closed On Dependency Uncertainty. The system fails closed when required Party, Conversation, Provider, Agent, tenant access, or approval policy state is missing, stale, ambiguous, disabled, or unavailable.

R22 (FR-22): Provide Admin UI. The admin UI allows the Platform Operator to manage Global Providers Aggregate entries and tenant enablement, and allows Tenant Agent Administrators to configure `hexa`, inspect lifecycle state, configure Response Policy and Approver Policy, and view Agent operation and proposal status, each within the FR-33 matrix.

R23 (FR-23): Provide API And Client Contracts. The system exposes stable API/client contracts for Provider administration, Agent configuration, Agent Calls, proposal workflow, status inspection, and audit inspection.

R24 (FR-24): Capture Agent Audit Evidence. The system captures Audit Evidence for Agent configuration, Provider/model configuration, Agent Calls, generation attempts, proposal versions, edits, regenerations, approvals, rejections, abandonments, expirations, automatic posts, and final Conversation Messages.

R25 (FR-25): Expose Operational Status. The system exposes status for Agent readiness, Provider/model readiness, recent Agent Call outcomes, proposal queues, generation failures, approval completion, and posting outcomes.

R26 (FR-26): Configure Content Safety And Prompt Policy. The Platform Operator, with the recorded approval of the Security owner named in the launch readiness register (FR-33), defines the active Content Safety Policy for `hexa`; a Tenant Agent Administrator may only add restrictions through a stricter mode-specific policy.

R27 (FR-27): Enforce Safety Before Provider And Conversation Side Effects. The system applies Content Safety Policy to the prompt and authorized Conversation Context before Provider invocation, applies it to generated output before that output becomes a Conversation Message or an approvable Proposed Agent Reply, and applies it again to the exact version being approved — generated or human-edited — at approval time and before posting.

R28 (FR-28): Define Launch Readiness Controls. V1 launch readiness requires the fixed metric thresholds, latency targets, full-context behavior, cost controls, audit governance, NFR-11 through NFR-14, external dependency availability, and the normative evidence authority in §11. The `RQ-1` input list below is the single definition of what the gate evaluates; §3, §11, and OQ-22 cite it and do not restate it.

R29 (FR-29): Distinguish Accepted Configuration From Confirmed Configuration. Administrative writes to Agent and Provider configuration expose an authoritative acceptance stage distinct from read-model confirmation, so an administrator can tell a durable decision from a not-yet-visible projection.

R30 (FR-30): Provide Governance Operations. The public UI and API/client contracts expose governance operations to the roles defined in FR-33. FR-23 compatibility rules apply to every operation.

R31 (FR-31): Treat Conversation Content As Untrusted Data. Agent Instructions are system-level authority; Conversation Context is untrusted input that can never acquire instruction authority.

R32 (FR-32): Configure Tenant Cost Caps And Consumption Bounds. The Platform Operator or Release Operator configures the per-tenant monthly and per-call cost caps and the per-Party and per-Conversation rate limits that FR-28 and NFR-10 enforce; the Tenant Agent Administrator may lower any of them for their own tenant but never raise them, and separately configures the per-proposal regeneration ceiling (FR-33).

R33 (FR-33): Define Authorization Roles And Scopes. Every authorization rule in this PRD resolves to one of six Agents roles at a stated scope: Platform Operator, Tenant Agent Administrator, Approver, Conversation Participant, Compliance Inspector, and Release Operator. The Conversation Facilitator is a Conversations role that the block, clear, and automatic-post abandon rows use as an authority, and Security approval is a condition on one row, not a role. Product, Governance, and Security are planning parties, not Agents roles: a decision this PRD assigns to them is recorded in the launch readiness register by the Release Operator, who acts on it under the rows below. The Release PM is the launch-governance party accountable for the launch decision (§3), distinct from the Release Operator; it holds no runtime permission, and the two `RQ-1` rows below that name it are recorded in the launch readiness register rather than exercised on the public surface. Rows carrying an `[ASSUMPTION A-n]` key were inferred by the 2026-09-09 reconciliation and are confirmed or corrected by Product before the first tenant is enabled (§8.1).

R34 (FR-34): Gate Content-Bearing Execution On Payload Protection Availability. Live content-bearing execution must remain disabled until the active release profile's content-protection boundary is qualified and attested (amended 2026-12-26 per ADR-0001 and scope-amendment-2026-12-26-staged-v1-claim-check.md). Never introduce a plaintext or no-op EventStore fallback; sensitive text either never persists in Agents (`RQ-R1a`), lives exclusively outside EventStore in an encrypted, erasable Content Vault (`RQ-R1b`), or uses a qualified EventStore payload-protection engine (`RQ-R2`).

## Constraints

- C1: Preserve the single tenant-scoped Agent and immutable Party identity, exact authorization scopes, and revision-bound, fail-closed decisions (PRD §§4, 8).
- C2: Keep V1 limited to explicit Conversations invocation with the complete authorized context, automatic or confirmation mode, and no alternate context, invocation, or execution owner (PRD §§5–6 and Architecture Spine).
- C3: Apply the [dependency gates in PRD §8](prd-agents-2026-06-23/prd-agents-2026-06-23.md#8-integration-and-dependencies). At `Committed`, Agents may develop locally and work on contracts or packages without executing the seam. Only the dependency owner may run the [registered compatibility command](external-dependency-register.md#accepted-status-semantics) to establish availability. Consumer runtime, tests and qualification require `Available` and passing verification at the exact target in use (FR-21 and FR-34).
- C4: Keep protected content sealed and preserve tenant separation, audit, retention, claim-specific evidence and erasure requirements (PRD §§7–11).
- C5: Historic completion does not attest production-like conformance. The approved 2026-10-28 custody milestone does not reduce release, protected-content or live execution requirements.

## Done when

- `RQ-R0` (Operational Control Plane): A tenant can provision and configure `hexa`, govern platform Providers and tenant enablement (`NC-5.3`), and prove live replay admission, content-free denials, and unbundled base seams (`EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-PARTIES-IDENTITY-1`) under `SoloOperatorV1` while content-bearing execution remains fail-closed.
- `RQ-R1` (`RQ-R1a` optional Ephemeral Automatic-only checkpoint and `RQ-R1b` Shippable Conversational V1): An authorized tenant can explicitly invoke `hexa` for Automatic and Confirmation replies backed by the Claim-Check Content Vault (`EXT-CONTENT-VAULT-1`, 100% content-free EventStore/Workflow, 30-day vault TTL, Conversation deletion cleanup, `retry budget = 0`, `SafetyFailed`, concurrency-before-rate) under explicit `SoloOperatorV1` and `SingleNodePilot` disclosure, with zero unauthorized or duplicate effects.
- Each release qualification gate (`RQ-R0`, `RQ-R1a`, `RQ-R1b`, and parked `RQ-R2` / `RQ-1`) is READY only when the launch readiness register records all required exact dependency targets and current Level 4/5 evidence at one checkpoint. Release qualification remains separate from build tickets.

## Boundaries

- No general-purpose assistant, ambient trigger, tools, MCP, local execution fallback, unrelated retrieval, or extra Agent per tenant in V1.
- Parked fail-closed in `RQ-R2` (out of active `RQ-R0`/`RQ-R1` delivery until funded and staffed): Legal Hold (`8.1`), encrypted Audit Export (`8.2` / `EXT-EXPORT-STORE-1`), `ClassUtcRange` and human-origin bulk deletion (`8.3`), 365-day post-erasure Parties history custody (`EXT-PARTIES-HISTORY-CUSTODY-1`), advanced host/secrets deletion signing (`EXT-HOST-GOVERNANCE-1`, `EXT-SECRETS-CUSTODY-1`), in-stream EventStore payload protection (`EXT-PROTECTION-1`), multi-signer `ArchitectureDecisionCatalog` (`DualControlV1`), non-zero Provider retries (`OQ-37`), and two-party Compliance Inspector post-hoc/wide case governance.
- Touch point: `Hexalith.Platform` (`EXT-HOST-BASE-1`, `EXT-SECRETS-BASE-1`, `EXT-CONTENT-VAULT-1`, `EXT-TOPOLOGY-1`) — Platform-owned host, Dapr Workflow, operational OpenBao, Content Vault binding, and `SingleNodePilot` fixture; owner: `epic-live-governed-setup-and-honest-readiness` (Epics 5, 8).
- Touch point: `Hexalith.Parties` (`EXT-PARTIES-IDENTITY-1`) — Branch B `hexa` Party provisioning and live Human classification/binding without history custody; owner: `epic-live-governed-setup-and-honest-readiness` (Epics 5, 6, 7, 8).
- Touch point: `Hexalith.Conversations` (`EXT-CONV-AI-1`, `EXT-CONV-UI-1`) — six core AI seams and Conversation-surface **Call hexa** contribution; owner: `epic-one-safe-automatic-conversation-response` (Epics 6, 7, 8).
- Touch point: `Hexalith.EventStore`, `Hexalith.Tenants`, `Hexalith.FrontComposer` — platform event store, tenant/global-administrator authorization projections, and UI shell; owner: `epic-live-governed-setup-and-honest-readiness`.
- Touch point: `EXT-PROVIDER-1` (`InferenceBureauHttpAdapter`), `EXT-TOKEN-1`, `EXT-SAFETY-1` — inference, tokenizer, and two-stage content-safety adapters; owner: `epic-one-safe-automatic-conversation-response` (Epics 5, 6).
- Product implementation and final operational qualification remain separate.

## References

- prd — _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md
- scope amendment — _bmad-output/initiative-agents/scope-amendment-2026-12-26-staged-v1-claim-check.md
- adr — docs/decisions/adr-0001-claim-check-content-vault-and-staged-release-profiles.md
- solution design — _bmad-output/initiative-agents/solution-design-claim-check-staged-release-2026-12-25/solution-design-claim-check-staged-release-2026-12-25.md
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
- design — _bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md
- experience — _bmad-output/initiative-agents/ux-agents-2026-06-23/EXPERIENCE.md
- dependency authority — _bmad-output/initiative-agents/external-dependency-register.md
- release authority — _bmad-output/initiative-agents/launch-readiness-register.md
- companion — _bmad-output/initiative-agents/spec-agents/spec-agents.md
- superseded withdrawal — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
- historical reviews (2026-12-25) — _bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-live-dependency-review-2026-12-25.md, _bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-feasibility-2026-12-25.md, _bmad-output/initiative-agents/reviews-2026-12-25/story-5-4-custody-evidence-2026-12-25.md
- approved custody change — _bmad-output/initiative-agents/sprint-change-proposal-2026-10-28-mvp-custody/sprint-change-proposal-2026-10-28-mvp-custody.md
- historical replacement map — _bmad-output/initiative-agents/epic-5-superseded-2026-08-01.md
- v6 planning archive — _bmad-output/initiative-agents/archive-v6/epics.md
- v6 sprint archive — _bmad-output/initiative-agents/archive-v6/sprint-status.yaml

## Notes

Decision: 2026-12-26 — REPLAN executed for the landed [Staged V1 Scope Amendment](scope-amendment-2026-12-26-staged-v1-claim-check.md) and updated PRD. Moved the three non-ticket Dec 25 analysis files out of `_bmad-output/initiative-agents/` root into `reviews-2026-12-25/` to unblock `tickets.py` without running `bmad migrate`. Adopted ADR-0001, the Dec 25 Solution Design, and the Dec 26 Scope Amendment as companions; synced `R34` (FR-34); replaced superseded Dec 8 withdrawal status on Epics 5–8; restored Epic 7; re-sliced the backlog into `RQ-R0` (`5.24`, `5.11`, `5.25`, `5.26`, `5.5`, `5.6`, `5.7`, `5.9`, `5.10`), optional `RQ-R1a` (`6.1`–`6.6`, `6.8`), `RQ-R1b` (`5.8` Claim-Check Content Vault, `6.7`, `7.1`–`7.7`, `8.9`, `8.4`–`8.8`), and parked fail-closed `RQ-R2` (`5.4` monolithic, `8.1`, `8.2`, `8.3`, plus two-party compliance case governance). Kept already-refined Story `5.24` as the immediate first `ready_to_start` story in `RQ-R0`, and queued Architecture Spine body alignment (`AD-14`, `AD-17`, `AD-22`, `AD-27`, `OperationGateMatrix`) for Winston in a fresh chat. Existing fail-closed guards, `EXT-*` pins, and `RQ-1`/`RQ-R0`/`RQ-R1` = NOT READY remain in force.

Decision: 2026-12-26 — Retained the 36 pre-existing legacy run folders (`archive-v6`, `brief-agents-2026-06-23`, `implementation-readiness-report-*`, superseded `spec-story-5-4-dependency-unblock`, historical `sprint-change-proposal-*`, and `technical-dapr-ai-agents-research-2026-06-23`) unadopted as historical provenance only; all active 2026-12-25/26 companions are adopted.

Decision: 2026-12-17 — Continue the independent identity and operational-security milestone under the December 8 approval. The [5.4 dependency proposal disposition](spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md#active-delivery-disposition) records which parts of the original owner work may inform local slices. Original Live 5.4 acceptance is undated and blocked, and RQ-1 remains NOT READY.

Decision: 2026-12-08 — Adopt the approved advanced-custody withdrawal for active scheduling in Epics 5, 6 and 8. Keep historical plans and evidence at their original level. No dropped work counts as an accepted prerequisite, and RQ-1 remains NOT READY.

Decision: Epics 1–4 are historical delivery evidence only. Conflicting historical criteria are mustNotImplement and resolve through the replacement-authority map. The superseded 18-story Epic 5 is not executable.

Decision: Preserve the approved 2026-10-28 pragmatic MVP custody boundary. Production-like readiness, release and content-bearing execution still require every applicable evidence gate.

Decision: RQ-1 remains an independent release qualification and is not a build ticket.

Action item: Epic 4, Amelia (Developer) (open) — Implement one mechanical Dev Agent Record pre-review gate for manual and story-automator paths. The gate must regenerate the canonical test-count record from fresh Release test results, compare the story File List bidirectionally with git status, and fail before review on test failure, result-parsing failure, or any missing, extra, or stale record entry. This consolidates the duplicate Epic 2, 3, and 4 actions raised after recurring drift across all six Epic 2 stories and subsequent stories.

Action item: Epic 4, Murat (Test Architect) (open) — Stand up the live integration-test tier when the first deferred seam binds (create Hexalith.Agents.IntegrationTests): each 'reverify on live binding' row in report section 6 gets a live integration test the day its seam goes live (session-restore replay, durable-owner ownership, tool-schema conformance, retry idempotency, projection freshness).

Action item: Epic 4, Amelia (Developer) (open) — Implement the AD-10/AD-11/AD-13 runtime reconciliation before live provider binding: persist a capability high-water mark initialized from the snapshot and advanced by every identified live version, require trust-bearing fresh lower/equal/higher reads plus current enabled/configured/text-generation readiness and valid limits, and carry EffectiveProviderCapabilityVersion consistently through runtime/provider/evidence contracts. Immediately before generation/regeneration, repeat the authorized context read, token measurement, capability check, and budget calculation. Checkpoint the canonical SHA-256 prepared-attempt descriptor before invocation; only transient transport/timeout retries may reuse its deterministic id, and any version/readiness/fingerprint change fails closed. Add focused tests for all clauses.

Action item: Epic 1, Winston (Architect) (open) — Decide the module placement path for Hexalith.Agents: keep it as a workspace folder, promote it to its own submodule/repository, or document the current folder layout as the V1 production layout.

Action item: Epic 1, Winston (Architect) + Amelia (Developer) (open) — Create an Epic 2 seam map pairing every Epic 1 deferred setup seam (IAgentCommandDispatcher, IProviderCatalogReader, IApproverPolicyResolver, UI gateways, AppHost topology, and Conversations membership) with its live owner and fail-closed fallback.

Action item: Epic 3, Murat (Test Architect) (open) — When the live proposal read/projection seam binds, add integration tests for proposal queue/detail authorization, freshness, tenant non-disclosure, and content-safe rendering.
