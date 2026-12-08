---
title: '6.1 Start And Recover An Automatic Interaction'
type: "feature"
created: '2026-10-19'
status: "in-progress"
baseline_commit: '72d7b65bba7ccdb534d5e1c5f0be37573bcc848a'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/initiative-agents/archive-v6/epic-6-context.md'
  - '{project-root}/_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md'
ticket: 1
baseline_revision: "72d7b65bba7ccdb534d5e1c5f0be37573bcc848a"
---

## Active delivery scope — 2026-12-08

The local deterministic Goal A slice and its evidence remain in scope. This is not a Live adoption path. The original Live hold and fail-closed controls remain in effect. [Approved scope change](../../../advanced-custody-withdrawal-2026-12-08.md).

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** An accepted Agent Call has no durable owner. Interactions are created directly and carry plaintext prompts, and nothing serializes acceptance against Conversation deletion. No workflow survives a restart without duplicating commands, versions or posts.

**Approach:** Add the content-free `ConversationAgentState` interaction directory (permit, outboxes, effect leases, Closing barrier) and a permit-created `AgentInteraction` path. Add one Dapr Workflow per interaction (instance id `AgentInteractionId`) that runs the AD-13 step 5–10 sequence and the Provider branch through deterministic activities, and resumes from EventStore state. Prove all of it at Level 2.

## Boundaries & Constraints

**Always:**
- Decided 2026-10-19: this run is goal A only. Goal B (legacy `InteractionDirectoryMigration`, write fence, repair fence, epoch bridge) is deferred. The permit therefore stays fail-closed (`DirectoryNotReady`) unless a directory-readiness port supplies an epoch, which only test fixtures do.
- Decided 2026-10-19: proceed ahead of Stories 5.5–5.8. Every live seam stays closed and reports its exact `DependencyNotAvailable(record)`, and no evidence is labelled Level 4/5.
- EventStore is the truth. Each activity re-reads state, dispatches at most one trusted command, and returns the recorded outcome on replay.
- A lease reservation authorizes nothing. Only the same-owner commit revision authorizes its phase, and Closing races that commit at the same expected revision.
- Workflow inputs, outputs, custom status, timers and activity contracts hold only ids, revisions, digests, safe enums and `ProtectedContentReference`s.
- Request content exists only as EventStore `ProtectedContent` (`ProtectionTarget` with an explicit alias). Live intake rejects with `PayloadProtectionUnavailable` until `EXT-PROTECTION-1` is available.
- Ids come from AD-29 formulas through `AgentsSecurityIdentity.Derive`.
- New shapes are additive. Existing events, the `agent-interaction` domain and replay stay unchanged.

**Never:**
- Microsoft Agent Framework orchestration, DurableAgent, MCP, A2A, hosted services, in-memory workers, or any second durable owner.
- Registering the Dapr Workflow runtime in the default host while `OD-DAPR-SECURITY-1` is Open.
- A local output-safety status mapping (`OD-INITIAL-OUTPUT-SAFETY-STATUS-1`), or a local rate/concurrency policy (`OD-RATE-CONCURRENCY-CONSUMPTION-1`).
- Retaining failed or incomplete output, or a `GenerationFailureRecord`.
- The User proposal action-intent outbox (deferred 2026-10-20 to Epic 7).
- Modelling the FR-2 membership states (Story 6.6), deletion Effective or purge (Story 8.3), or real context, safety, Budget, capacity, Provider or posting adapters (Stories 6.2–6.6).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Happy path | Gates pass; directory ready; deterministic all-allow activities | One permit, one interaction, one workflow. The lease chain settles, `AgentCallAccepted` is recorded, then `ProviderInvocationAuthorized`, the generated version, and the post | N/A |
| Restart | A fault before or after every command checkpoint | Re-running reaches the identical end state, with no duplicate interaction, command, timer, attempt, version or post | A lost acknowledgement is resolved by exact lookup |
| Pre-acceptance failure | Any of steps 5–9 blocks | A typed owner outcome is recorded, every preparation and lease is aborted or settled, and the permit is kept | The membership lease is never acquired |
| Output authority | Decision Open, missing, malformed or unavailable | `ProviderInvocationNotAuthorized` plus NotInvoked Budget and `CancelNoInvocation` capacity dispositions; the Provider lease settles | No Provider call |
| Closing races | Closing wins before a WorkflowStart, Membership, Provider-capacity or ProposalMutation commit | Reservations are cancelled; `StartSuppressedByDeletion`, `CancelNoInvocation`, or discarded output is recorded; committed work only settles | A stale worker's later acquire or commit is rejected |
| Retry or divergence | Same permit, outbox or lease, with the same or a changed payload | The same payload is a no-op; a changed payload is a conflict | A lagging projection never erases a permit |
| Unauthorized or cross-tenant | The caller fails pre-creation gates | Identical not-found before any permit, interaction or workflow | No tenant-revealing status, timing or dependency call |
| Plaintext in workflow state | Any non-id string in a workflow or activity contract | Rejected before persistence | Typed validation failure |

</frozen-after-approval>

## Code Map

Architecture references: `ARCHITECTURE-SPINE.md`, at the following lines:
- AD-2 directory and leases: L235
- AD-5 Closing: L314
- AD-7 permit and FR-8 order: L332–336
- AD-13 sequence and Provider branch: L409–420
- AD-18: L476
- AD-27: L560
- AD-29 identity: L574
- AD-30 principals: L586–591
- Sequence diagram: L672–861
- `ConversationAgentState` class: L1132

Code:
- `src/Hexalith.Agents/TenantProviderEnablement/*`, `TrustedEnvelopeReplay/*` -- templates for a new aggregate: `[EventStoreDomain]`, `ExpectedRevision` rejecting `StaleRevision`, exact retry as `NoOp`, divergent retry rejected, `[JsonInclude] private set` state.
- `src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.cs` and `AgentInteractionState.cs` -- add Handle/Apply only. Keep `InteractionRequested` (which carries a plaintext prompt), `SafetyFailed` and the `attempt-{id}` ids as legacy debt.
- `src/Hexalith.Agents.Contracts/AgentInteraction/{Commands,Events}` -- positional records implementing `IEventPayload` / `IRejectionEvent`. Enums use `JsonStringEnumConverter` with `Unknown = 0`. There are no polymorphic attributes. `AgentInteractionSnapshot` already freezes `ResponseMode`.
- `src/Hexalith.Agents.Contracts/Security/AgentsSecurityIdentity.cs` -- the canonical `Derive(purpose, …)` to reuse for every new id.
- `Hexalith.EventStore.Contracts.Security.ProtectedContent` / `ProtectionTarget` -- present in package 3.125.1. Do not re-implement the protection engine or the EventStore directory-epoch types.
- `src/Hexalith.Agents.Server/Application/AgentInteractions/*Orchestrator.cs` -- the intent, dispatch and strip-reserved-keys pattern. These classes have no runtime caller; do not rewire them.
- `src/Hexalith.Agents.Server/Ports/{IAgentCommandDispatcher,EventStoreAgentCommandDispatcher,IAgentDependencyAvailability,Deferred*}.cs` -- closed defaults. Live admission throws `EXT-HOST-1`.
- `src/Hexalith.Agents.EventStore/{AgentsEventStoreServiceCollectionExtensions,ProviderGovernanceIdempotencyIntentAdapter,AgentsTrustedCommandExtensionPolicy}.cs` -- each new command needs an idempotency adapter, and any reserved extension key needs a claim.
- `src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs` -- register closed defaults only.
- `references/Hexalith.Memories/src/Hexalith.Memories.Server/{Workflows,Hosting}` and `tests/.../Workflows` -- examples of Dapr Workflow structure, `AddDaprWorkflow`, and testing with an NSubstitute `WorkflowContext`.
- `references/Hexalith.Builds/Props/Directory.Packages.props` -- `Dapr.Workflow` 1.18.10 (not 1.18.7). Use a bare `PackageReference` in the Server csproj only.
- `test/Hexalith.Agents.Server.Tests/RuntimeOwnershipConformanceTests.cs`, `TraceabilityManifestTests.cs` and `Conformance/traceability-manifest.json` -- these currently forbid Dapr, `Application/Workflows/*.cs`, and Workflow-derived types.
- `eng/verify-story-5.4.ps1` -- template for the Local/Live verifier.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Agents.Contracts/ConversationAgentState/**`, plus `Security/ConversationAgentStateIdentity.cs` -- add the following, keyed by (TenantId, ConversationId) with domain `conversation-agent-state`:
  - `RegisterInteractionPermit` → `InteractionCreationPermitted`. The event carries the permit fields, `PermitHighWater`, `OutboxId`, the directory epoch, and `ProtectedContent` Request.
  - `AcknowledgeInteractionCreation`.
  - `AcquireConversationEffectLease`, `CommitConversationEffect`, `SettleConversationEffectLease` and `CancelConversationEffectLease`. Lease kinds: WorkflowStart, ApproverResolution, ContextRead, ConversationMembership, ProviderInvocation, ProposalMutation, ConversationPosting.
  - `EnterConversationDeletionClosing`.
  - Typed rejections.
  - Purpose-tagged ids `interaction-permit`, `interaction-creation-outbox`, `interaction-workflow-start-outbox`, `interaction-directory-ack-outbox` and `conversation-effect-lease`.
  -- the directory contract.
- [x] `src/Hexalith.Agents/ConversationAgentState/*` -- add the aggregate, its state, and an internal twin policy. A permit whose `ProtectionTarget` tenant or interaction differs from the permit rejects. Closing appends cancellations for every Reserved lease in the same decision, marks committed leases must-settle, and rejects any later permit, acquire or commit. -- serializes acceptance against deletion.
- [x] `src/Hexalith.Agents.Contracts/AgentInteraction/**`, `src/Hexalith.Agents/AgentInteraction/*` -- add:
  - `CreatePermittedAgentInteraction`, whose first event carries the WorkflowStart and directory-acknowledgement outbox ids and rejects a legacy stream or a changed fingerprint.
  - The phase events `RateAdmissionAuthorized`, `OpenInteractionLeaseAuthorized`, `BudgetReservationAuthorized`, `CapacityAdmissionAuthorized` / `CapacityAdmissionRecorded`, `AgentCallAccepted`, `ProviderInvocationAuthorized` / `ProviderInvocationNotAuthorized`, `BudgetDispositionDecided`, `PreProviderCapacityDispositionDecided`, `GenerationFailed`, `GeneratedVersionRecorded`, `StartSuppressedByDeletion`, and `InteractionPreAcceptanceFailed`.
  - Each lease-bound command carries its exact `LeaseId` and commit revision.
  - `AttemptId`, `ReservationId`, `AdmissionId`, `ProposalVersionId` and `MessageId` follow the AD-29 formulas.
  -- business truth for the sequence.
- [x] `src/Hexalith.Agents.Contracts/AgentInteraction/ProtectedContentReference.cs` -- add the (TenantId, AgentInteractionId, EventRevision, ContentDigest) reference. -- the only content handle allowed in workflow state.
- [x] `src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionIntakeOrchestrator.cs` and `InteractionOutboxRecoveryOrchestrator.cs`, plus Ports for `IInteractionDirectoryReadiness`, `IConversationAgentStateReader`, `IAgentInteractionStateReader` and `IInteractionWorkflowScheduler` with closed defaults:
  - The intake runs the gates, then permit → creation → acknowledgement → acquire/commit WorkflowStart → schedule the exact instance.
  - Recovery re-drives pending outboxes, leases and starts from EventStore state. It is callable by the platform host and is not a hosted service.
  -- the durable start.
- [x] `src/Hexalith.Agents.Server/Application/Workflows/AutomaticInteractionWorkflow.cs`, `Application/Activities/*`, `Application/Workflows/WorkflowExecutionState*.cs`, and `Composition/AgentInteractionWorkflowServiceCollectionExtensions.cs` (`AddAgentsInteractionWorkflow`, not called by default). Add `Dapr.Workflow` to the Server csproj.
  - Activities: settle WorkflowStart at the first checkpoint; steps 5–10 (step 6 only in Confirmation mode); acceptance; the Provider branch; ProposalMutation or GenerationFailed; and a posting lease in Automatic mode.
  - Confirmation mode ends after the version is recorded, because Epic 7 owns the rest.
  - Activities call deterministic step-effect ports, whose defaults map to the existing `Deferred*` ports.
  -- the single durable owner.
- [x] `src/Hexalith.Agents.EventStore/*` -- add idempotency adapters and extension-policy claims for the new commands. -- gateway dispatchability.
- [x] `test/Hexalith.Agents.Server.Tests/RuntimeOwnershipConformanceTests.cs`, `TraceabilityManifestTests.cs`, `Conformance/traceability-manifest.json`:
  - Allow `Dapr.Workflow` only in Server.
  - Allow exactly one `Workflow<,>` subtype, `AutomaticInteractionWorkflow`.
  - Keep the bans on hosted services, Agent Framework and `Tools`.
  - AD-18 stays a blocker, with its evidence text updated.
  -- deliberate guard revision.
- [x] `test/Hexalith.Agents.Tests/*` and `test/Hexalith.Agents.Server.Tests/*` -- add the epics TestOrArtifact and NegativeEvidence classes that are in scope, including the I/O matrix, the Closing races, and a Level-2 restart harness that replays dispatched envelopes through `Handle`/`Apply` with fault injection. -- proof.
- [x] `eng/verify-story-6.1.ps1` -- Local mode builds the five test projects with zero warnings, runs every test without skips, and requires the named story classes. Live mode fails closed, listing the unavailable EXT-*/OD-* records. -- one verification command.

**Acceptance Criteria:**
- Given the default host, when an Agent Call is submitted, then it fails closed with the named unavailable record before any permit, interaction or workflow exists.
- Given the full suite, when it runs in source and package modes, then all existing and new tests pass with no reduction in the minimum test counts.
- Given any workflow or activity contract type, when the AD-27 reflection sweep runs, then every member is an id, revision, digest, safe enum or `ProtectedContentReference`.

### Review Findings

Code review 2026-11-01 (round 2) of commit `0b7c2c1` against baseline `72d7b65`. Layers: Blind Hunter (BH), Edge Case Hunter (EC), Verification Gap (VG), Acceptance Auditor (AA). Findings were checked against HEAD; none of the cited source lines changed after `0b7c2c1`.

- [x] [Review][Patch] The generation effect runs on each of the three ProposalMutation checkpoints (AA; decision 2026-11-01: one activity does all three). Following AD-27, a single generation activity calls the effect once, seals the output, then acquires and commits the exact ProposalMutation lease and sends one `RecordAutomaticInteractionStep` with the committed lease. This is an explicit exception to the one-command-per-activity rule for this step only. If Closing wins the commit, discard the output and record `GenerationFailed(Discarded)` under the Provider lease. [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionStepOrchestrator.cs:113]
- [x] [Review][Patch] Intake conflict and recovery failures are thrown as untyped exceptions (BH, AA; decision 2026-11-01: add typed statuses). Add `Conflict` and `RecoveryRequired` to `AutomaticInteractionIntakeStatus` and return them instead of throwing `DivergentDuplicate` and `InteractionWorkflowRecoveryRequired` from intake and recovery. `AuthoritativeCheckpointNotObserved` maps to `RecoveryRequired`. [src/Hexalith.Agents.Server/Ports/AutomaticInteractionIntakeStatus.cs:24]
- [x] [Review][Patch] The step loop has no bound when a dispatched command is not yet visible or is permanently rejected. `RefreshAsync` returns `Running` with the same revision and the workflow calls the activity again at once, adding history every pass. Add bounded observation like recovery's C9 fix, then throw the safe retry exception so the retry policy governs. [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionStepOrchestrator.cs:186]
- [x] [Review][Patch] The activity retry policy leaves `backoffCoefficient` at 1.0: about 100 attempts at 1-second intervals, so an outage longer than about 100 seconds permanently fails the instance. Set an exponential coefficient so the 1-minute cap applies. [src/Hexalith.Agents.Server/Application/Workflows/AutomaticInteractionWorkflow.cs:14]
- [x] [Review][Patch] Intake accepts tenant and conversation ids that `WorkflowExecutionStateValidation` rejects (`[A-Za-z0-9_-]{1,128}`). The permit, creation and committed WorkflowStart lease persist, then scheduling always throws and the lease never settles. Apply the same shape check before the permit and return NotFound. [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionIntakeOrchestrator.cs:17]
- [x] [Review][Patch] Recovery never re-sends a `RegisterInteractionPermit` that was rejected as StaleRevision by concurrent writes to the same conversation. Intake then polls 64 times and throws. When the permit is absent and the directory revision has moved, re-send the exact permit at the current revision; return ConversationClosing if Closing is present. [src/Hexalith.Agents.Server/Application/AgentInteractions/InteractionOutboxRecoveryOrchestrator.cs:29]
- [x] [Review][Patch] Terminal `ProviderInvocationNotAuthorized` and `PreProviderCapacityDispositionDecided` leave the public status at `Requested`, so the interaction looks pending forever. Map both to `Blocked`, following the BH-9 precedent; this is not an output-safety status mapping. [src/Hexalith.Agents/AgentInteraction/AgentInteractionState.Automatic.cs:83]
- [x] [Review][Patch] The activity boundary drops every diagnostic. Before replacing the exception, log locally the exception type and the interaction id only, never the message or payload. [src/Hexalith.Agents.Server/Application/Activities/ExecuteAutomaticInteractionStepActivity.cs:15]
- [x] [Review][Patch] The AC1 default-host test asserts `Directory`/`Scheduled` on a fixture that is not wired to the host, so those assertions are always true. Substitute the host's dispatcher and scheduler and assert that neither receives a call. [test/Hexalith.Agents.Server.Tests/AutomaticInteractionIsolationTests.cs:32]
- [x] [Review][Patch] No test pins the claim that host `trust:*` metadata is newly accepted on the 9 interaction commands. Add `trust:deliveryNonce` Claims and Accepts rows for `conversation-agent-state` and `agent-interaction` (VG). [src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs:46]
- [x] [Review][Patch] No test covers a missing or foreign authority key on the directory and automatic handlers. Add a theory over all 9 commands: no key, and the other actor's key (VG). [src/Hexalith.Agents/ConversationAgentState/ConversationAgentStateAggregate.cs:22]
- [x] [Review][Patch] The phase-fact guards (`StaleRevision`, ordering, `LeaseCommitRequired`, `InvalidAuthority`, `ProtectedContentRequired`) never see an invalid fact. Add direct `Handle` cases, each rejected for its own reason (VG). [src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.Automatic.cs:63]
- [x] [Review][Patch] No test reaches the intake's fail-closed exits (`PayloadProtectionUnavailable`, the per-record `DependencyNotAvailable`, `DirectoryNotReady`, `ConversationClosing`). Every test uses an availability substitute that reports everything available (VG, AA). [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionIntakeOrchestrator.cs:23]
- [x] [Review][Patch] No test covers recovery's Closing-before-creation branch, which is the behavior BH-5's rejection relies on. Add: crash after the permit, Close, recover; assert StartSuppressedByDeletion with no creation or acknowledgement (VG). [src/Hexalith.Agents.Server/Application/AgentInteractions/InteractionOutboxRecoveryOrchestrator.cs:43]
- [x] [Review][Patch] The status mappings for `StartSuppressedByDeletion`→`Blocked` and non-safety `GenerationFailed`→`GenerationFailed` are not pinned. Use an authority whose `FailureStatus` is not `GenerationFailed`, so the two branches can be told apart (VG). [src/Hexalith.Agents/AgentInteraction/AgentInteractionState.Automatic.cs:86]
- [x] [Review][Patch] Runtime composition is checked only by source text. Add DI-graph tests: the default host resolves the Deferred scheduler and registers no Dapr workflow client or worker; the opt-in registers exactly one Dapr scheduler, the workflow and the activity (VG, EC). [src/Hexalith.Agents.Server/Composition/AgentInteractionWorkflowServiceCollectionExtensions.cs:18]
- [x] [Review][Patch] The workflow input and owner-binding checks are tested for only a few fields. Cover a mismatched `RequestReference` digest or revision (`InvalidAuthoritativeInteraction`), a plaintext `ConversationId`, a non-digest interaction id, and non-positive revisions (VG). [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionStepOrchestrator.cs:33]
- [x] [Review][Patch] The canonical-intent test never changes a business revision field. Assert that `CommitRevision`, `ResultRevision`, `PermitRevision`, `InteractionCreationRevision` and `Fact.LeaseCommitRevision` each change the intent (VG). [src/Hexalith.Agents.EventStore/AutomaticInteractionIdempotencyIntentAdapter.cs:30]
- [x] [Review][Patch] A directory state built only from persisted rejections (Revision 0, empty `TenantId`) makes recovery return NotFound while the permit lands later. Ignore the scope check at Revision 0, as the aggregate's `Scope` does. [src/Hexalith.Agents.Server/Application/AgentInteractions/InteractionOutboxRecoveryOrchestrator.cs:28]
- [x] [Review][Patch] An interaction stream holding only persisted rejections makes `CreatePermittedAgentInteraction` reject as `LegacyStream` permanently. Test `state is { IsRequested: true }` instead of `state is not null`. [src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.Automatic.cs:26]
- [x] [Review][Patch] The intent adapter deserializes with default, case-sensitive options. The other Agents adapters bind through `EventStorePayloadSerialization.Options`, which exists to stop casing drift from producing a default-constructed payload. [src/Hexalith.Agents.EventStore/AutomaticInteractionIdempotencyIntentAdapter.cs:28]
- [x] [Review][Patch] In the directory aggregate, the Closing guard comes before the committed-lease NoOp in Commit, contrary to the Design Notes ("committing a non-Reserved lease returns the recorded commit revision"). The Register/Acquire Closing guards are also duplicated as dead code. Delete Commit's first guard and the unreachable duplicates in Register and Acquire, keeping the intentional early guards. [src/Hexalith.Agents/ConversationAgentState/ConversationAgentStateAggregate.cs:83]
- [x] [Review][Defer] A Failed, Terminated or Canceled workflow instance has no path to resume or terminalize (AA, BH) — `DaprInteractionWorkflowScheduler.HasUsableOwner` throws `InteractionWorkflowRecoveryRequired`. After retries run out, nothing records a terminal fact or settles the committed leases. AD-18 requires recovery to resume or terminalize the existing instance. BH-6 only decided not to report Scheduled. Options: (a) terminalize with a typed fact and settle the leases; (b) purge and reschedule under AD-23 rules; (c) keep the explicit RecoveryRequired and assign an operator runbook to a later story. [src/Hexalith.Agents.Server/Ports/DaprInteractionWorkflowScheduler.cs:28] — deferred: keep the explicit RecoveryRequired from BH-6 and design terminal recovery under AD-23 once live Dapr (Level 4) is available (decision 2026-11-01).
- [x] [Review][Defer] Dispatch identity substitutes the aggregate id for the principal (AA, BH) — `InteractionCommandDispatch` passes `aggregateId` as `CorrelationId` and as `UserId` (documented as the "stable actor or machine identity"). Its `LogicalCommandId` places `aggregateId` in AD-29's PrincipalIdentity slot and `domain` in the TargetAggregateIdentity slot. Every directory command in a conversation shares one correlation id, audit records attribute writes to a digest instead of the Interaction Workflow principal, and host admission that recomputes AD-29 would not match. Choose the workflow principal identity (and whether to wait for EXT-HOST-1), and use the interaction id as the correlation id. [src/Hexalith.Agents.Server/Ports/InteractionCommandDispatch.cs:30] — deferred: fix UserId, the correlation id and the AD-29 slot order together once EXT-HOST-1 defines the Interaction Workflow principal (decision 2026-11-01).
- [x] [Review][Defer] Recovery cannot discover orphaned permits (AA) — `RecoverAsync` needs the exact interaction id. If the host crashes between the permit and creation and the client never retries, the permit stays unconsumed and nothing finds it. Options: add a per-conversation sweep over `Permits`, `Acknowledgements` and `Leases` (new public API, though a host still needs a cross-conversation index), or defer to the platform host (EXT-HOST-1). [src/Hexalith.Agents.Server/Application/AgentInteractions/InteractionOutboxRecoveryOrchestrator.cs:17] — deferred: a cross-conversation sweep needs an index that only the platform host can provide (EXT-HOST-1) (decision 2026-11-01).
- [x] [Review][Defer] Directory state grows without bound (BH) — `ConversationAgentStateState` keeps every permit, including its full protected `Request`, plus every acknowledgement and about ten leases per interaction. Nothing is pruned, and every directory command rehydrates all of it. Pruning `Request` after acknowledgement needs the exact-retry comparisons, which compare the whole permit, to become digest-based. No test covers two workflows contending on one directory. Options: prune now with digest-based comparison, or defer to the retention work in Story 8.3. [src/Hexalith.Agents/ConversationAgentState/ConversationAgentStateState.cs:23] — deferred: prune state with the Story 8.3 deletion and retention work; nothing is live yet (decision 2026-11-01).
- [x] [Review][Defer] An existing legacy stream at the same id makes permitted creation reject as `LegacyStream` permanently: recovery polls for about 12 seconds, throws, and leaves the permit orphaned (BH) [src/Hexalith.Agents.Server/Application/AgentInteractions/InteractionOutboxRecoveryOrchestrator.cs:44] — deferred: unverified (medium if true). It is settled by confirming whether the legacy `RequestAgentInteraction` id formula equals `ConversationAgentStateIdentity.Interaction`, and whether the goal-B inventory contains such streams. Goal B was deferred 2026-10-19.
- [x] [Review][Defer] `*Authorized` phases and acceptance are recorded against a directory read that may be stale, so Closing can land between the read and the record. Cleanup follows on the next checkpoint (AA) [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionStepOrchestrator.cs:77] — deferred: closing this cross-aggregate race needs the goal-B EventStore epoch write fence, which was deferred by decision 2026-10-19.
- [x] [Review][Defer] `ProviderInvocationNotAuthorized` records no typed AD-13 reason (Open/Missing/Malformed/Unavailable), and outside Closing `CancelNoInvocation` is emitted without the allocator lookup (AA) [src/Hexalith.Agents.Server/Application/AgentInteractions/AutomaticInteractionStepOrchestrator.cs:169] — deferred: Story 6.8 owns missing fail-closed runtime contract members; Story 6.5 owns the capacity allocator.

**Rejected (round 2):**
- BH "random-nonce sealing makes exact retries divergent": false. `ProtectedContent.Value` is plaintext in commands and is unsealed to plaintext on replay. What remains is snapshot or epoch drift between a call and its retry: rare, and the fix would mean defining semantic identity (low).
- EC "whole-permit retry compare after epoch or snapshot change": low, for the same reason. Epoch rotation is goal B.
- BH "state machine encoded in several places": low. The orchestrator's extra `IsTerminal` clause cannot be reached today because capacity denial is handled first; the fix is a refactor.
- BH "derived disposition facts keep the parent's OperationId, LeaseId and OutputAuthority": low. Nothing consumes them, `LeaseResult` special-cases Provider leases, and the fix needs ids threaded into the policy.
- BH "closed defaults cannot finish an opt-in run": false for the registrations, since the default composition registers the orchestrators, readers and effects. The throwing Deferred `SettleAsync` is reached only in an unsupported partial configuration (low).
- BH "verify-story-6.1.ps1 gaps": low. The user prefers not to expand verifier gates, CI performs clean builds, and the floors match `verify-story.ps1`.
- BH "spec/sprint status mismatch, `review_loop_iteration`, `/tmp` evidence": the fix edits the spec; sprint status is synced at the end of this review.
- AA "spec/sprint status disagree": as above.
- AA "no-duplicate attempt/post assertions cannot fail": false. Under the immutable-id effect contract the counts measure distinct business identities, and a fault before the record append already models a crash between the effect and the record.
- AA "Closing before creation records nothing": false. This repeats BH-5's refutation: Closing is the durable owner fact, and recovery deterministically returns StartSuppressedByDeletion. The missing test is a patch item above.
- AA "default step effects don't delegate to `Deferred*` ports": low. Both are closed defaults, with no behavioral difference.
- AA "one generic activity instead of one per phase": false. This is documented in the Implementation Notes, and each invocation is a deterministic activity.
- AA "activity output validated only after Dapr persists it": false. The output adds only a long and two enums to an input that was already validated.
- AA "the Dapr security guard isn't runtime-matched": low or unverified. Runtime matching belongs to the availability port's `Available` contract.
- AA "`WorkflowStartOutboxId` unused": low. The id is deterministic and nothing would consume it.
- AA "orchestrators don't return the policy's `Decide`": low. Statuses come from authoritative re-reads; the fix is a refactor.
- AA "AttemptId ordinal fixed at 1; RateAdmissionId missing": false for the ordinal (V1 makes one attempt; regeneration is Epic 7). RateAdmissionId belongs to Story 6.5 / OD-RATE-CONCURRENCY-CONSUMPTION-1.
- EC "intake returns ConversationClosing for an exact retry after Closing": low. Closing is an accurate answer, and the fix adds a branch.
- EC "deletion-caused terminals report the workflow as Failed": low. `WorkflowExecutionStatus` is consumed only by the loop exit.
- EC "`FailureStatus` could be a success status": low. It needs a malformed upstream Product decision, and it sits on the boundary owned by OD-INITIAL-OUTPUT-SAFETY-STATUS-1.

## Implementation Notes

- Added the `conversation-agent-state` owner with protected creation permits, reciprocal acknowledgements, deterministic leases, same-owner commit revisions, and atomic Closing cancellation/must-settle facts. Closing also works before the first permit. A separate admitted deletion assertion grants Closing without granting interaction effects.
- Added the permit-created interaction path and additive automatic phase facts. Legacy streams cannot be upgraded, and legacy handlers cannot advance a permit-created interaction. Request/output digests retain their DigestKey version; content stays under the explicit interaction protection target.
- Intake and platform-callable outbox recovery use authoritative owner reads. The default readiness, readers, effects and scheduler remain closed. `AddAgentsInteractionWorkflow` is an explicit opt-in guarded by `OD-DAPR-SECURITY-1`; the default host does not call it.
- The sole Dapr workflow uses one content-free checkpoint activity. Each checkpoint re-reads owner state and dispatches at most one trusted command. Provider authorization phase-pins the exact Product mapping; output-safety failures use that recorded mapping. Raw activity exceptions are replaced by a safe retry code before Dapr can persist failure details.
- Automatic mode records `ConversationPostingSuppressedByDeletion` when Closing wins the posting commit, including after a winning ProposalMutation commit. This terminal no-effect fact preserves the successful generated version and carries the immutable Closing request/revision; committed posting can only finish and settle. Adapter-thrown cancellation exceptions use the same content-free retry exception as other dependency failures.
- Review fixes preserve public signatures while adding revision-scoped submission identities inside the existing AD-29 tuple, bounded asynchronous owner observation, exact intake-intent checks, and explicit recovery-required reporting for failed runtime owners. Accepted-before-capacity Closing and failed lookups after mutation commit now terminate with every exact lease resolved.
- The Level-2 harness replays dispatched public envelopes through the real `Handle`/`Apply` seams and injects faults before and after every command append. It also covers lost scheduling acknowledgement, FR-8 order, lease/Closing races, malformed authority, failed/discarded output, and an AD-27 reflection/poison-input sweep.
- Goal B migration/repair, User action-intent outboxes, deletion Effective/purge, real adapters, and Level-4/5 qualification remain deferred exactly as approved. No AppHost exists in this domain repository, so no Aspire baseline could be run here.

## Spec Change Log

- 2026-11-17: Completed exactly five command-admission/replay patches: shared case-insensitive payload binding, business-revision identity, trusted delivery metadata, missing/foreign public-handler authority and isolated phase-fact guards. Focused verification passes 53/53; source Domain passes 1,075/1,075. Package suites execute 6,508 cases with 6,507 passes and one unchanged audit-policy failure reproduced on clean approved baseline with Builds `717e5ab2`; no audit/test was weakened. Source Server remains blocked by Conversations Platform source mapping. [Evidence and exact limits](../../../../implementation-artifacts/tests/command-admission-replay-2026-11-17/README.md). Final review corrections pass all 66 named controls; affected full suites are Domain 1,084/1,084 and Server 2,062/2,063, retaining only the same audit-policy failure. Combined package results are 6,520/6,521.

- 2026-11-16: Completed exactly five deferred workflow patches under `../../../../implementation-artifacts/spec-five-deferred-workflow-hardening-items.md`: same-activity generation/mutation recording, bounded exact checkpoint observation, exponential activity retry, both terminal Blocked mappings, and safe local failure diagnostics. The maintained Release/package gate passes 6,449 tests (including 1,047 Domain and 2,028 Server), with 57 focused controls, zero warnings, failures or skips. Debug/source remains separately blocked by EventStore CA1822 diagnostics and the Conversations Platform source mapping. [Workflow evidence](../../../../implementation-artifacts/tests/workflow-hardening-2026-11-16/README.md).

- 2026-11-16: Coordinator review corrections and final package gate pass all 6,330 Agents tests, including 1,924 Server cases; exactly these five review patches remain complete. [Final verification](../../../../implementation-artifacts/tests/interaction-intake-recovery-2026-11-16/README.md).

- 2026-11-16: Completed exactly five deferred intake-recovery patches under `../../../../implementation-artifacts/spec-five-deferred-interaction-intake-recovery-items.md`: typed Conflict/RecoveryRequired outcomes, shared opaque-ID validation before effects, exact revision-contended permit retry, revision-zero rejection-only directory recovery, and rejection-only interaction creation. All seven separate review deferrals remain unchanged. Release/package verification passed 1,042 Domain and 1,914 Server tests (plus focused 5/30-case runs), with zero failures or skips and zero build warnings. Retained logs/XML: `/home/administrator/verification/agents-intake-recovery-20261116/`. Debug/source checks remain separately blocked by EventStore CA1822 errors and Conversations requiring the Platform-selected source mapping; no gate was suppressed.

- 2026-11-16: Final workflow-hardening review corrections pass 6,465 native package tests and all 73 named controls, with five warning-free builds and all 16 final code/test hashes bound. Exactly the five selected workflow patches remain checked; other story patches and owner deferrals remain unchanged. [Final workflow evidence](../../../../implementation-artifacts/tests/workflow-hardening-2026-11-16/README.md).

## Review Triage Log

| Finding | Verdict | Evidence | Route |
| --- | --- | --- | --- |
| BH-1 Closing before capacity | high | After acceptance, Closing selects a pre-Provider disposition, but its precondition requires CapacityAdmissionRecorded. Both immediate post-acceptance checkpoints reject indefinitely. | patch (group C1) |
| BH-2 failed output lookup after mutation commit | high | GenerationFailed binds the Provider lease; LeaseResult has no negative result for an already committed ProposalMutation, and terminal execution returns with that lease outstanding. | patch (group C2) |
| BH-3 divergent intake retry | high | SendAsync returns a submission receipt, not domain acceptance. Recovery checks only the original directory/interaction pair and never compares them to the newly submitted request. A rejected changed digest can therefore return Scheduled. | patch (group C3) |
| BH-4 cached stale revision | high | EventStore AggregateActor checks message-keyed terminal duplicates and completes domain rejections terminally; MessageId and gateway IdempotencyKey both remain unchanged when ExpectedRevision changes. A concurrent append can strand retries. | patch (group C4) |
| BH-5 uncreated permit after Closing | false | Closing is itself a durable owner fact. Recovery returns before creation whenever this fact exists, so the retained permit is deterministically suppressed on every replay without another dispatch. The intent explicitly keeps permits and defers deletion Effective/purge; an extra negative creation acknowledgement has no demonstrated consumer in this scope. | reject |
| BH-6 failed runtime reported Scheduled | medium | The scheduler returns on Exists without inspecting RuntimeStatus, including Failed/Terminated. Such an instance does not establish a running owner for unfinished business state. Preserve its exact identity and report a safe explicit recovery-required failure rather than a false successful schedule. | patch (group C5) |
| BH-7 unconsumable permit fields | medium | Registration omits the response-mode and nonblank identity guards already enforced by permitted creation. An accepted permit with these fields cannot be consumed. Apply the existing creation prerequisites at registration. | patch (group C6) |
| BH-8 altered reservation status retry | medium | Existing duplicate comparison assigns caller Status before checking Reserved, so an altered or undefined status can be accepted as NoOp. Normalize to the original Reserved shape and validate the submitted shape before duplicate comparison. | patch (group C7) |
| BH-9 misleading terminal public status | medium | ApplyAutomaticFact leaves pre-acceptance terminal failures Requested and unsuccessful posting Generated; AgentInteractionAuditInspection.ToStatusView returns Status directly. Existing Blocked/PostingFailed statuses can represent these failures without changing the phase-pinned output-safety mapping. | patch (group C8) |
| BH-10 fixture lookup count versus transport | false | IAutomaticInteractionStepEffects explicitly defines immutable-id execution or exact lookup. Multiple generation seam calls are therefore permitted lookups; the fixture models the external idempotent result by immutable identity. No live transport is implemented or claimed, and the approved intent explicitly defers real Provider/posting adapters. Three seam calls do not establish three transport executions. | reject |
| BH-11 asynchronous owner visibility | medium | Recovery counts immediate read/dispatch iterations, so an accepted asynchronous append can exhaust the loop before becoming observable. Add bounded cancellation-aware observation between unobserved submissions and a delayed-owner fixture. | patch (group C9) |
| EC-1 Closing before capacity | high | Same verified transition and precondition as BH-1; both newly accepted checkpoints can reach this rejection. | patch (group C1) |
| EC-2 cached stale revision | high | Same message-keyed terminal rejection path verified for BH-4; both source and packaged EventStore use this transport identity. | patch (group C4) |
| VG-1 canonicalization coverage | medium | Pre-verified: registration tests enumerate command names while the Handle/Apply harness bypasses the registered canonical-intent adapter. ExpectedRevision/Fact.Revision normalization and changed business intent lack executable assertions. | patch (group C10) |
| VG-2 authority policy coverage | medium | Pre-verified: existing Claims/Accepts matrices cover setup/governance, not the new workflow/deletion assertions. The direct fixture does not exercise gateway claim ownership or principal/proof admission. | patch (group C11) |
| VG-3 legacy posting regression coverage | medium | Pre-verified: legacy-to-permitted rejection is covered, but permitted Generated/Closing-suppressed streams are never submitted to legacy PostAgentResponse. Removing its new guard would bypass posting leases. | patch (group C12) |


All twelve surviving review groups were patched. Final Local verification executed the covering methods in both lanes (49 dedicated review regression cases per lane); machine-readable evidence is retained in `/tmp/agents-story-6-1-final-validation/review-patch-verification.json`. No intent/spec loopback or deferred finding was required.

## Design Notes

Partial-host evidence model: Level 2 is deterministic replay through `Handle`/`Apply`, plus NSubstitute `WorkflowContext` ordering and fault injection. Live Dapr (Level 4) and production-like restart, frozen-cohort and RTO evidence (Level 5) stay `Blocked`. These are named in the verifier output and are never claimed.

Lease idempotency: `LeaseId = H(conversation-effect-lease, Tenant, Conversation, Interaction, Kind, OperationFamily, OperationIdentity)`. Acquiring the same id with identical fields is a no-op. Any field change is `DivergentDuplicate`. Committing a non-Reserved lease returns the recorded commit revision, or rejects if the lease was cancelled.

## Verification

The following mapping is Level 2 only. Executed xUnit XML is retained in `/tmp/agents-story-6-1/{source,package}/Hexalith.Agents.Tests.xml` (domain suites) and `Hexalith.Agents.Server.Tests.xml` (Server suites). The verifier requires named suites to execute with no skips.

| Frozen I/O row | Passing-test evidence to inspect in retained XML |
| --- | --- |
| Happy path | `AutomaticInteractionWorkflowTests.SingleOwnerCallsActivitiesInFr8OrderAndConfirmationStopsAfterVersion`; `Fr8OrderedAcceptanceApproverResolutionAndMembershipLeaseTests.RecordedAcceptanceFollowsEveryOrderedPreparationAndMembershipResult`; `AutomaticInteractionCheckpointAgreementTests.EveryCheckpointReturnsTheRecordedOutcomeAndDispatchesAtMostOneCommand` |
| Restart | `AutomaticInteractionRestartIntegrationTests.CrashBeforeOrAfterEveryCommandCheckpointConvergesToTheIdenticalPersistedEndState`; `PermitAndCreationOutboxLostAckTests.ExactRetryRecoversTheOriginalPermitCreationAndAcknowledgement`; `WorkflowStartOutboxTests.LostScheduleAcknowledgementDoesNotCreateASecondInstance`; `DuplicateCommandTimerAndVersionRecoveryTests.TerminalReplaysAddNoCommandVersionAttemptOrPost` |
| Pre-acceptance failure | `Fr8RateApproverContextBudgetAndSafetyFailuresCreateNoMembershipEffectTests.TypedFailureSettlesAndNeverAcquiresMembership` (rate, open, Approver, context, Budget and safety variants); `AutomaticInteractionTwinPolicyTests.EvaluateAndDecideShareTheSameDecisionAndOrderedDispositionSequence` |
| Output authority | `ProviderOutputSafetyDecisionPhasePinTests.MissingAuthorityRecordsNotInvokedDispositionsAndSettlesProviderWithoutCallingIt`; `ProviderCannotStartWithoutPhasePinnedOutputSafetyDecisionTests.MalformedAuthorityNeverInvokesProvider`; `OutputSafetySuccessorCannotRelabelAuthorizedAttemptTests.ChangedAuthorityOnTheSameBranchIsADivergentDuplicate`; `InitialOutputSafetyUsesPhasePinnedStatusTests.SafetyFailureUsesOnlyTheExactProductSelectedStatusAndRetainsNoContent` |
| Closing races | `ConversationEffectLeaseCommitRaceTests.ClosingWinsOrCommitWinsWithoutRevokingCommittedWork` (all seven kinds); `WorkflowStartImmediatelyBeforeAndAfterLeaseCommitAndBarrierClosingTests.CommitAndClosingHaveOneWinnerEvenWhenTheAppendAcknowledgementIsLost`; `MembershipCommitImmediatelyBeforeAndAfterClosingEffectiveTests.MembershipReservationLosesOrCommittedMembershipSettlesWithoutLateAcceptance`; `PreProviderCapacityCannotRemainQueuedOrAdmittedAfterClosingTests.ClosingSettlesExistingCapacityAndNeverInvokesProvider`; `GeneratedOutputDiscardedWhenProposalMutationCommitLosesTests.OnlyTheWinningMutationCommitCanPersistOutputAfterClosing`; `StaleReservedWorkerCannotActAfterClosingTests.ExactAcquireAndCommitRetriesAreRejectedAfterCancellation`; `AutomaticPostingClosingRecoveryTests.PostingCommitAndClosingConvergeWithoutChangingTheGeneratedVersion`; `AutomaticPostingClosingRecoveryTests.AutomaticModeRecordsAWinningGeneratedMutationThenSuppressesPostingWithoutAcquiringANewLease`; `AutomaticPostingClosingRecoveryTests.RecordedPostSuppressionSurvivesLostAcknowledgementAndRestart`; `PostingSuppressionDecisionTests.ClosingBoundSuppressionIsIdempotentAndRejectsAnyLaterPostingResult`; `PostingSuppressionDecisionTests.SuppressionRequiresClosingEvidenceAndCannotCarryEffectAuthorityOrOutput` |
| Retry or divergence | `ConversationInteractionDirectoryAggregateTests.ExactRetryIsNoOpAndChangedProtectedIntentConflicts`; `InteractionPermitCreationOutboxTests.PermitCreatedFirstEventContainsTheSoleReciprocalOutboxesAndAd29Identities`; `StaleReservedWorkerCannotActAfterClosingTests.ChangedLeasePayloadIsAConflictAndAnExactReservationIsNoOp`; `ProjectionLagCannotErasePermitTests.RecoveryFindsThePermitWhenTheInteractionAndAcknowledgementAreStillAbsent` |
| Unauthorized or cross-tenant | `AutomaticInteractionIsolationTests.CrossTenantCallStartsNoWorkflow`; `AutomaticInteractionIsolationTests.FailedPreCreationGatesReturnTheSameNotFoundBeforeDependenciesOrOwners`; `CrossTenantProtectionKeyAliasSubstitutionTests.WrongProtectionTenantOrInteractionCannotCreatePermit` |
| Plaintext in workflow state | `WorkflowExecutionStateBoundaryTests.EveryWorkflowAndActivityContractContainsOnlyIdsRevisionsDigestsSafeEnumsAndProtectedReferences`; `WorkflowExecutionStateBoundaryTests.NonIdentityTextIsRejectedBeforeScheduling`; `WorkflowExecutionStateBoundaryTests.UnknownContentMembersAndCrossTenantReferencesCannotBeSilentlyIgnored`; `WorkflowActivityFailureSafetyTests.RawDependencyExceptionBecomesOnlyASafeRetryCode` |

**Commands:**
- `pwsh ./eng/verify-story-6.1.ps1 -Mode Local` -- expected: exit 0, all story classes pass, zero warnings.
- `pwsh ./eng/verify-story-6.1.ps1 -Mode Live` -- expected: non-zero exit naming EXT-HOST-1, EXT-PROTECTION-1, EXT-TOPOLOGY-1, OD-DAPR-SECURITY-1 and the other unavailable records.
- `pwsh ./eng/verify-story.ps1 -Story 5.1` -- expected: source and package lanes are green and the minimum counts are met.

**Executed local evidence (2026-10-20):**
- Final `pwsh ./eng/verify-story-6.1.ps1 -Mode Local -ArtifactsPath /tmp/agents-story-6-1-final-validation` exited 0. Source: 731 Contracts, 6 Client, 985 domain, 1,262 Server, 1,158 UI (4,142 total). Package: 731 Contracts, 6 Client, 985 domain, 1,224 Server, 1,158 UI (4,104 total). Every build reported zero warnings; every test passed with zero skips/errors/not-run. Logs, per-project xUnit XML, and `result.json` are retained in `/tmp/agents-story-6-1-final-validation/`.
- All eight frozen matrix rows and all twelve review patch groups matched passing methods in both lanes. Machine-readable evidence: `matrix-verification.json` and `review-patch-verification.json` in that final evidence directory.
- The original Closing/OCE regressions were reproduced before their fixes (five failures in eight cases). Red/green xUnit XML and logs remain in `/tmp/agents-story-6-1/review-fixes/`. The subsequent focused review run passed 50 domain cases and 190 Server cases; evidence remains in `/tmp/agents-story-6-1/review-round-2/`.
- Final `pwsh ./eng/verify-story-6.1.ps1 -Mode Live -ArtifactsPath /tmp/agents-story-6-1-final-validation` exited 1 as required. `live-result.json` and `live.log` name EXT-HOST-1, EXT-PROTECTION-1, EXT-TOPOLOGY-1, EXT-SECRETS-1, EXT-PARTIES-1, EXT-CONV-AI-1, EXT-PROVIDER-1, EXT-SAFETY-1, EXT-TOKEN-1, OD-DAPR-SECURITY-1, OD-INITIAL-OUTPUT-SAFETY-STATUS-1, and OD-RATE-CONCURRENCY-CONSUMPTION-1. External calls: zero; Level 4/5 remain Blocked.
- Final `pwsh ./eng/verify-story.ps1 -Story 5.1` exited 0 on the patched implementation, including shared package authority, source/package builds and tests, executable negative dependency-mode gates, exact inventory, and isolated consumers for all six packages. Log: `/tmp/agents-story-6-1-final-validation/verify-story-5.1.log`.

## v7 requirement trace

- R4 (FR-8) — Call Agent From Conversation; see the imported criteria and governing epic.
- R6 (FR-10) — Handle Generation Failure; see the imported criteria and governing epic.
- R9 (FR-19) — Enforce Tenant Isolation; see the imported criteria and governing epic.
- R10 (FR-20) — Enforce Role And Policy Authorization; see the imported criteria and governing epic.
- R11 (FR-21) — Fail Closed On Dependency Uncertainty; see the imported criteria and governing epic.
- R14 (FR-24) — Capture Agent Audit Evidence; see the imported criteria and governing epic.
- R15 (FR-25) — Expose Operational Status; see the imported criteria and governing epic.
- R18 (FR-28) — Define Launch Readiness Controls; see the imported criteria and governing epic.
- R23 (FR-34) — Gate Content-Bearing Execution On Payload Protection Availability; see the imported criteria and governing epic.

## v6 epic acceptance and dependencies

As a Runtime Operator,
I want each accepted automatic interaction owned durably by one Dapr Workflow,
So that restart and replay preserve EventStore truth without duplicating execution state.

**Primary Demonstrable Outcome:** One accepted automatic interaction survives injected restarts at each current workflow checkpoint and reaches the same persisted safe outcome with no duplicate interaction, command, timer, or version.

**Dependencies:**

- **Prior stories:** 5.5 through 5.8.
- **External:** EXT-HOST-1, EXT-PROTECTION-1, EXT-SECRETS-1, EXT-PARTIES-1, EXT-CONV-AI-1, and EXT-TOPOLOGY-1 must be Available for live Dapr composition, EventStore migration-write fencing and protected content, trusted capabilities/key alias custody, caller/Agent Party verification and membership, live Conversation context, and production-like restart evidence; deterministic no-content component tests may run without executing an unavailable external seam and cannot satisfy live evidence. `OD-DAPR-SECURITY-1` and `OD-INITIAL-OUTPUT-SAFETY-STATUS-1` must be approved at the exact runtime-bound decision versions before any live Dapr/Provider workload is enabled. A deployment inventory containing legacy plaintext is additionally blocked by `OD-LEGACY-PLAINTEXT-DISPOSITION-1` and the absence of an outcome-specific procedure.
- **Forward dependencies:** None; deterministic context, safety, generation, and posting activities prove orchestration before their live adapters are introduced.

**Acceptance Criteria:**

**Given** an automatic Agent Call candidate has passed pre-creation authorization, readiness, Source Conversation access, and payload-protection gates at their exact revisions, with no membership read or mutation yet performed
**When** the platform registers durable intake and starts the interaction-owned acceptance sequence
**Then** `AgentCallAcceptance:RegisterInteractionPermit` conditionally appends one content-free permit plus a target-limited durable creation outbox on the source `ConversationAgentState`; this is the directory-registration cut, not `AgentCallAccepted`. The permit names the deterministic AgentInteractionId/logical command, request fingerprint, source revision, outbox id, protection-key alias, and monotonic permit high-water, while the outbox payload is only the sealed AD-22 `ProtectedContent` request under that interaction's DEK and never a plaintext/directory projection field
**And** incomplete directory migration/write-fence readiness or a Closing/Effective Conversation-deletion barrier rejects before any interaction/workflow/provider content; otherwise the creation outbox idempotently creates exactly that `AgentInteraction`, whose first append stores the request/snapshot as business truth and atomically emits the directory acknowledgement plus the sole workflow-start outbox. Consuming that outbox reserves then same-owner commits `WorkflowStart`; if Closing wins, it atomically cancels the reservation, normal start is suppressed, and the interaction terminalizes safely, while a committed lease starts only the exact instance and reaches `Settled` at its first durable checkpoint
**And** the one AD-13 sequence preserves Product-fixed FR-8: joint rate/open admission is step 5, a committed `ApproverResolution` lease encloses Confirmation-only Conversations/Parties Eligible Approver resolution at step 6, a committed Context lease is step 7, descriptor/Budget reservation is step 8, prompt/context safety is step 9, and a separately reserved/committed `ConversationMembership` roster read/idempotent join is step 10 immediately before `AgentCallAccepted`. A failure through step 9 proves no membership effect occurred; any pre-acceptance failure records its typed owner outcome and aborts/settles every preparation and committed lease without removing the directory permit
**And** every effect lease follows `Reserved -> CommittedToEffect -> Settled` or `Reserved -> CancelledBeforeCommit` on the same `ConversationAgentState`; only the commit revision authorizes its exact recoverable target step, Closing races with commit at the same expected revision, and a stale worker cannot act after cancellation
**And** Budget reservation and capacity acquire/queue begin only from their exact interaction-owned `BudgetReservationAuthorized` and `CapacityAdmissionAuthorized` revisions; their results/acknowledgements are distinct, and the deletion admission or migration-repair fence serializes every such phase start. After capacity admission is durably recorded, the generic Provider lease commits using owner-local evidence only, without reading the non-owner output-status decision. The next interaction step records exactly one branch: an effective exact authority appends `ProviderInvocationAuthorized` binding the lease commit plus exact decision revision, contract digest, selected status/reason/metric/open-lease mapping, catalog activation, and observation before Provider work; Open/missing/malformed/unavailable authority appends content-free `ProviderInvocationNotAuthorized` plus exact NotInvoked Budget and CancelNoInvocation capacity dispositions, whose releases/acknowledgements and negative target result settle the committed lease without Provider work. A later decision/catalog successor cannot relabel or strand either recorded branch. Confirmed Provider failure records its typed reason. A timeout triggers lookup of the original attempt. `ProviderInvocation:RecordIndeterminateUnderEffectLease` records terminal `AgentGenerationOutcome.Indeterminate` once for an unknown outcome, suppresses retry and keeps the reservation encumbered. Initial invocation records public call status `GenerationFailed`; regeneration preserves the prior proposal and caller-slot state; output-safety denial/unavailability uses only the authorized branch's phase-pinned mapping. Both branches have proposal/version/content/failure-record identity fields absent
**And** if Closing wins after capacity queue/admission but before Provider authorization, exact allocator lookup plus proof of no authorization, begin, or active invocation permits only `PreProviderCapacityDispositionDecided(CancelNoInvocation)`, release of that existing identity, and acknowledgement; it never invents no-use or acquires/invokes. Only safety-allowed complete output requires a separate committed `ProposalMutation(RecordGeneratedVersion)` lease before persistence; if Closing wins, returned content is discarded while only the content-free Provider outcome, Budget/capacity settlement, and Provider-lease settlement are recorded. No current Product requirement authorizes retaining failed or incomplete output bytes in V1
**And** exact permit/outbox/interaction/workflow-start/lease retry or lost acknowledgement reads the owner streams/instance, changed payload conflicts, no permit disappears because a projection lags, and Microsoft Agent Framework workflows, Python DurableAgent, MCP, A2A, in-memory workers, and alternate durable owners are absent.

**Given** the current repository may contain legacy directly-created AgentInteraction or generation-failure streams
**When** Story 6.1 enables the Conversation interaction directory
**Then** a fresh Platform Operator starts one deterministic tenant-targeted `InteractionDirectoryMigration` Workflow; Begin retains `LR-TOPOLOGY`, `LR-EVENTSTORE`, `LR-TENANT-ACCESS`, and `LR-SECRETS`, explicitly omits only the circular `LR-AUDIT-PROTECTION-DELETION` record, and directly proves exact principal, protection/attestation, audit-spool, topology, tenant, EventStore, inventory, and expected-revision evidence
**And** the Workflow quiesces call and legacy interaction writers, freezes the finite tenant checkpoint/count/hash/high-water inventory, installs the authoritative EventStore namespace migration-epoch guard, revokes the legacy direct-write credential/epoch, idempotently materializes every legacy stream as content-free `MigratedFrom(StreamId, Revision)` plus current owner/protection outcome, and requires two identical post-fence scans before `DirectoryReady`
**And** every later create or content-bearing append requires the current epoch plus an exact directory permit or committed-effect capability, so stale, disconnected, queued, and restored writers are rejected at the EventStore boundary. A rejected attempt is containment evidence; any accepted post-fence write invalidates readiness and proves the write-fence gate cannot pass
**And** repair first records only the old/successor epoch plan. Its committed authorization then lets `EXT-HOST-1` atomically install the directory-repair fence, revoke new permit, creation/workflow-start/User-action-intent outbox, lease-acquire/commit, and rate/open/Budget/capacity phase-authorization capability at EventStore, and return a directory/effect-authorization checkpoint; exact lookup resolves a lost acknowledgement. Only after recording that receipt may the Workflow freeze every pre-fence directory/effect high-water plus every active deletion admission ordinal, owner/ordinal cycle, continuous content-guard binding plus ordered invalidation-gap chain, legal-hold contender, barrier/containment observed-guard-revision authorization and stale result, destruction seal, and batch identity/capability-key/guard-issued state plus referenced protection-owner consumed-or-revoked outcome. A pre-fence winner is included; a stale/disconnected/restored post-fence append writes nothing
**And** the old-epoch bridge is limited to that finite cohort while preserving all those guard facts. It delivers pending creation outboxes, starts only an already-committed start, consumes reserved starts/intents after cancellation, drives committed User actions and unleased phases only to their exact result/acknowledgement, and never cancels/rebinds committed work. It then compares every checkpoint/high-water, atomically installs a successor epoch preserving and acknowledging every deletion/hold guard, compare-token, and batch guard-issued and protection-owner outcome fact, and revokes the old epoch, repair fence, and bridge before full reconciliation and two successor scans may restore `DirectoryReady`
**And** completion requires every legacy sensitive field already protected under the exact engine/key contract or a signed independently verified exact-empty checkpoint. Plaintext is a negative fixture that remains `PayloadProtectionUnavailable` under Open `OD-LEGACY-PLAINTEXT-DISPOSITION-1`; this story selects no migration, eradication, immutable-history exception, or unsupported-deployment outcome.

**Given** deterministic activity outcomes for context, safety, generation, and posting
**When** an activity succeeds, blocks, fails, times out, or is replayed
**Then** each durable step dispatches at most one server-trusted command, records its command/effect identity, and resumes from EventStore state rather than treating workflow history as proposal or interaction truth
**And** exact replay creates no duplicate interaction, attempt placeholder, proposal version, timer, or posting outcome.

**Given** the generation activity has the only transient copy of safety-allowed output
**When** it reserves and commits the exact version-mutation lease, writes the version and acknowledges the result
**Then** each stage issues one deterministic command to its owner and resumes from its recorded revision. The directory owns reservation, commit and settlement. The interaction serializes the protected version or the content-free `OutputUnavailable` outcome for the same attempt and preassigned version. The positive append requires the exact committed child lease and the applicable proposal base. A losing writer reads the winning result. Workflow history sees a reference only for a committed version.
**And** inject a crash before child reservation, after child commit and on each side of the version append, including a delayed surviving writer. Recover the target outcome by the original attempt and preassigned version. After confirmed Provider success and loss of the exact bytes, run `ConversationEffectLease:CloseGeneratedOutputReservationForRecovery` against that deterministic child identity. Its conditional directory receipt closes an absent child against later acquisition, cancels a reserved child against commit, or identifies the original committed child. Require that receipt and the original Provider lease before the negative target compare-and-append. Unknown directory, target or byte-recovery evidence stays pending. Bind the winning result to the appropriate receipt and settle outstanding committed leases exactly once. Preserve actual Provider usage, prior proposal and mode-specific caller-lease handling. Recovery cannot generate another Provider request or manufacture a reference.

**Given** independent producers frame the AD-29 interaction tuple `t, hexa, c, p, é` (composed U+00E9)
**When** each prefixes every component with its decimal UTF-16 code-unit count and a colon, appends U+001F after each value, and hashes the UTF-8 encoding with SHA-256
**Then** both derive the untagged interaction ID `b8a3d7cf15c8a19b836ee147109d0c21f52b45002035ab16b463d93a83cc2371`. Cover empty and supplementary-plane components with the same framing.

**Given** any Dapr Workflow input, output, custom status, timer payload, retry state, or activity contract
**When** the AD-27 execution-state content sweep runs
**Then** workflow history contains protected EventStore references and safe enums/identities only
**And** prompt, context, generated, edited, failed, or audit plaintext is rejected before workflow persistence.

**Given** faults injected before and after each current command checkpoint
**When** the platform restarts
**Then** the frozen eligible interaction cohort is fully accounted for, accepted EventStore state has RPO 0, current projections catch up, and processing is restored within 15 monotonic minutes for the exercised path
**And** pre-fault terminal decisions remain unchanged and mixed clock origins cannot qualify.

**Given** an unauthorized or tenant-mismatched call
**When** call acceptance is evaluated
**Then** denial occurs before EventStore interaction creation and workflow start
**And** no workflow identity, timing distinction, status record, or downstream dependency call reveals the target tenant.

**Evidence Manifest:**

| Field | Story 6.1 evidence |
| --- | --- |
| Requirements | FR8, FR10, FR19-FR21, FR24, FR25, FR28, FR30, FR34; NFR1-NFR5, NFR11; UX-DR27, UX-DR48, UX-DR50; AD-2-AD-4, AD-7, AD-12, AD-13, AD-17, AD-18, AD-22, AD-23, AD-27, AD-29, AD-30; EXT-HOST-1; EXT-PROTECTION-1; EXT-SECRETS-1; EXT-PARTIES-1; EXT-CONV-AI-1; EXT-TOPOLOGY-1; OD-DAPR-SECURITY-1; OD-INITIAL-OUTPUT-SAFETY-STATUS-1; conditional OD-LEGACY-PLAINTEXT-DISPOSITION-1 |
| OwnedClauses | FR8.fixed-step-5-through-10-order-and-one-explicit-accepted-interaction; FR10.safe-workflow-failure; FR24.workflow-linked-audit; FR30.complete-Conversation-interaction-directory; NFR3.no-duplicate-business-state; NFR11.RPO-zero-and-restart; UX-DR27.authoritative-interaction-states; UX-DR48.failure-is-not-proposal; AD-2.ConversationAgentState-interaction-directory-and-effect-cutover; AD-2.InteractionDirectoryMigration-write-and-directory-repair-fences; AD-7.interaction-permit-create/start-and-step-10-membership-lease; AD-12.same-owner-effect-commit; AD-13.output-safety-phase-pin-and-pre-Provider-capacity-disposition; AD-18.single-durable-owner; AD-23.frozen-cohort-monotonic-recovery; AD-29.deterministic-interaction-id; AD-30.migration-principal-and-effect-capabilities |
| Dependencies | Stories 5.5-5.8; EXT-HOST-1, EXT-PROTECTION-1, EXT-SECRETS-1, EXT-PARTIES-1, EXT-CONV-AI-1, and EXT-TOPOLOGY-1 Available for live Level 4/5 evidence; approved OD-DAPR-SECURITY-1 and OD-INITIAL-OUTPUT-SAFETY-STATUS-1 versions exactly match the deployed runtime/status contract; when the frozen deployment inventory contains legacy plaintext, OD-LEGACY-PLAINTEXT-DISPOSITION-1 plus an outcome-specific architecture procedure remain mandatory blockers |
| EvidenceLevel | Levels 2, 4, and 5: replay-safe logic, live Dapr Workflow component, production-like failure injection |
| TestOrArtifact | ConversationInteractionDirectoryAggregateTests; InteractionDirectoryMigrationBootstrapPrincipalAndWriteFenceTests; InteractionDirectoryMigrationCutoverTests; InteractionDirectoryRepairFenceCheckpointRaceTests; InteractionDirectoryMigrationRepairEpochBridgeTests; InteractionDirectoryMigrationActiveDeletionScopeFencePreservationTests; InteractionPermitCreationOutboxTests; ConversationEffectLeaseCommitRaceTests; WorkflowStartOutboxTests; Fr8OrderedAcceptanceApproverResolutionAndMembershipLeaseTests; UserProposalActionIntentOutboxRecoveryTests; ProviderOutputSafetyDecisionPhasePinTests; PreProviderCapacityDeletionDispositionTests; GeneratedProposalMutationLeaseTests; GenerationFailureProviderLeaseTests; AutomaticInteractionWorkflowTests; AutomaticInteractionRestartIntegrationTests; RecoveryCohortManifest; LR-RECOVERY partial observation for workflow-owned identities |
| VerificationCommand | pwsh ./eng/verify-story-6.1.ps1 |
| NegativeEvidence | AutomaticInteractionIsolationTests.CrossTenantCallStartsNoWorkflow; ConversationDeletionBarrierRejectsBeforePermitInteractionWorkflowAndProviderTests; PermitAndCreationOutboxLostAckTests; WorkflowStartImmediatelyBeforeAndAfterLeaseCommitAndBarrierClosingTests; ApproverResolutionImmediatelyBeforeAndAfterLeaseCommitAndBarrierClosingTests; UserActionIntentImmediatelyBeforeAndAfterCommitClosingAndApiCrashTests; StaleReservedWorkerCannotActAfterClosingTests; Fr8RateApproverContextBudgetAndSafetyFailuresCreateNoMembershipEffectTests; MembershipCommitImmediatelyBeforeAndAfterClosingEffectiveTests; ProviderCannotStartWithoutPhasePinnedOutputSafetyDecisionTests; OutputSafetySuccessorCannotRelabelAuthorizedAttemptTests; PreProviderCapacityCannotRemainQueuedOrAdmittedAfterClosingTests; GeneratedOutputDiscardedWhenProposalMutationCommitLosesTests; GenerationFailureCannotInventProposalVersionOrRetainOutputTests; LegacyMigrationWrongPrincipalWrongTenantWrongStreamAndCircularGateTests; LegacyDirectoryMigrationStaleDisconnectedRestoredWriterAndProvedEmptyTests; MigrationRepairFenceMustPrecedeCohortFreezeTests; MigrationRepairOldEpochOutboxUserIntentCommittedLeaseReservedLeaseActiveDeletionFenceAndRestoreTests; LegacyPlaintextCannotReachDirectoryReadyTests; CrossTenantProtectionKeyAliasSubstitutionTests; ProjectionLagCannotErasePermitTests; AlternateDurableOwnerGuardTests; DuplicateCommandTimerAndVersionRecoveryTests; OpenOrMismatchedDaprSecurityDecisionBlocksWorkloadTests |
| Result | In progress. The approved Goal A covers deterministic Level 2 recovery. Goal B migration and live restart qualification are outstanding. Host, Secrets, Parties and Conversations are Committed. Protection and Topology are Uncommitted. Live execution requires the applicable Available records and governed decisions. OD-DAPR-SECURITY-1 and OD-INITIAL-OUTPUT-SAFETY-STATUS-1 are Open. A nonempty legacy-plaintext deployment also requires OD-LEGACY-PLAINTEXT-DISPOSITION-1 and its outcome-specific procedure. |
