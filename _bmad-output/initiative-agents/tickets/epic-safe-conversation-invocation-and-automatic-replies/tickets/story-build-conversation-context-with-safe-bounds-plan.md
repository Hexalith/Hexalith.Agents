---
baseline_commit: 799f1e0b67057bc8ea95ffa569e22d5364b3cee9
ticket: 3
status: "done"
type: "feature"
baseline_revision: "799f1e0b67057bc8ea95ffa569e22d5364b3cee9"
---

# Story 2.3: Build Conversation Context With Safe Bounds

Status: done

<!-- Note: Validation is optional. Run validate-create-story for quality check before dev-story. -->

## Story

As a Conversation Participant,
I want `hexa` to use the authorized Conversation context safely,
so that the answer is grounded in the Conversation without silent truncation or unrelated data exposure.

## Acceptance Criteria

**AC1 - Load only authorized Conversation detail + visible timeline through the Conversations boundary; V1 excludes all non-conversation sources**
**Given** an AgentInteraction passes invocation gates
**When** context building starts
**Then** the system loads only authorized Conversations detail and visible timeline content through supported Conversations client/API boundaries
**And** V1 excludes long-term memory, project content, folder content, file content, tool output, external-channel content, and non-conversation retrieval.

**AC2 - Full-context fit records full-context usage + policy version + budget metadata + safe evidence, raw context redacted**
**Given** the full Source Conversation fits the selected Provider/model context budget after reserving configured output tokens
**When** context building completes
**Then** the interaction records full-context usage, context policy version, model budget metadata, and safe context evidence
**And** raw context is protected or redacted from logs, telemetry, queue summaries, and status badges.

**AC3 - Oversized or not-fresh-enough context with no approved bounded behavior fails closed with no side effects**
**Given** the Source Conversation exceeds the safe context budget or cannot be loaded fresh enough
**When** no approved bounded-context behavior is configured
**Then** the system records a context-blocked failure
**And** no provider call, Proposed Agent Reply, or Conversation Message is created.

**AC4 - Approved bounded-context behavior records behavior + policy version + bounds + audit-safe metadata; never silent truncation**
**Given** an approved bounded-context behavior exists
**When** it is used
**Then** the behavior, policy version, bounds, and audit-safe metadata are recorded
**And** the system never silently truncates context without explicit policy evidence.

[Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-2.3-Build-Conversation-Context-With-Safe-Bounds; _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-9-Build-V1-Conversation-Context; #FR-10-Handle-Generation-Failure; #FR-19-Enforce-Tenant-Isolation; #FR-21-Fail-Closed-On-Dependency-Uncertainty; #FR-24-Capture-Agent-Audit-Evidence; #FR-25-Expose-Operational-Status; _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-11-Conversation-Context-Bounds; #AD-3-Pure-Aggregates-Side-Effects-Outside; #AD-4-Interaction-Snapshot; #AD-6-Conversations-Boundary; #AD-10-Provider-Capability-Floor; #AD-12-Authorization-And-Dependency-Uncertainty; #AD-14-Sensitive-Content-And-Secret-Safety; #AD-18-Hybrid-Agent-Runtime-Ownership]

## Tasks / Subtasks

- [x] **Task 1 - Add the safe context contracts (status, classifications, measurement input, evidence, command, events, rejection, query/view)** (AC: #1, #2, #3, #4)
  - [x] Extend `src/Hexalith.Agents.Contracts/AgentInteraction/AgentInteractionStatus.cs` **additively** — append `ContextReady` (ordinal 5) and `ContextBlocked` (ordinal 6) after the existing `Unknown=0, Requested, Authorized, Denied, Blocked`. Do NOT renumber or reshape existing members (AD-2 additive rule, exactly as `Authorized`/`Denied`/`Blocked` were appended in Story 2.2). `ContextReady` = context was built within safe bounds (full or bounded) and the call may proceed to generation (Story 2.4); `ContextBlocked` = context could not be built within safe bounds and the call fails closed. Keep the `[JsonConverter(typeof(JsonStringEnumConverter))]` serialize-by-name attribute; `Unknown = 0` stays the sentinel. **Do NOT add a `ContextLoading` status** — see the Dev Notes "Why No ContextLoading Status" rationale (the durable owner records only the two terminal context outcomes; "context loading" is the transient UI representation of an `Authorized` interaction whose build is in flight, surfaced by Story 2.6).
  - [x] Add `AgentInteractionContextMode.cs` (enum) under `AgentInteraction/`: `Unknown = 0, Full, Bounded`. `Full` = the entire Source Conversation fit the budget; `Bounded` = an approved bounded-context behavior was applied. Mirror `AgentInteractionGateOutcome.cs` (serialize-by-name, `Unknown = 0` sentinel, one safe XML doc line per member — never carries raw content, AD-14).
  - [x] Add `AgentInteractionContextLoadOutcome.cs` (enum) under `AgentInteraction/`: `Unknown = 0, Loaded, Unauthorized, Stale, Unavailable`. This is the **server-assembled** classification of the Conversations read (assembled by the orchestrator from the live `GetConversationAsync` result — Task 3). `Loaded` = authorized + fresh enough; the four non-`Loaded` values are AD-12's fail-closed vocabulary mapped from the Conversations `ConversationDetailResult` (`Hidden`→`Unauthorized`, `Unavailable`→`Unavailable`, not-trust-bearing freshness→`Stale`). Serialize-by-name, `Unknown = 0` sentinel.
  - [x] Add `AgentInteractionContextBlockReason.cs` (enum) under `AgentInteraction/`: `Unknown = 0, ContextUnavailable, ContextNotFresh, ExceedsModelBudget, ModelBudgetUnavailable`. `ContextUnavailable` covers both `Unauthorized` and `Unavailable` load outcomes (coarse, no cross-tenant disclosure — AC1/AD-12); `ContextNotFresh` = stale load (AC3 "cannot be loaded fresh enough"); `ExceedsModelBudget` = full context too large and no approved bounded behavior (AC3); `ModelBudgetUnavailable` = provider/model budget could not be determined (catalog entry missing/disabled or invalid limits). Serialize-by-name, `Unknown = 0` sentinel.
  - [x] Add the value object `AgentInteractionContextMeasurement.cs` under `AgentInteraction/`: `public record AgentInteractionContextMeasurement(AgentInteractionContextLoadOutcome LoadOutcome, int FullContextTokenCount, int MessageCount, int ContextWindowTokenLimit, int ReservedOutputTokenCount, int ProviderCapabilityVersion, string ContextPolicyReference, AgentInteractionBoundedContextBehavior? ApprovedBoundedBehavior)`. This is the **server-assembled** input the orchestrator (Task 4) puts on the command — the pure aggregate never reads dependencies itself (AD-3). It carries ONLY safe scalars/enums/references and the **measured token count** — NEVER the raw conversation text (AD-14). Add the nested value object `AgentInteractionBoundedContextBehavior.cs`: `public record AgentInteractionBoundedContextBehavior(string BehaviorReference, int BoundedContextTokenLimit)` — non-null ONLY when the resolved context policy declares an approved bounded behavior (V1 default `"full-conversation-v1"` resolves to `null`; OQ-10 keeps bounded behavior deferred — see Dev Notes).
  - [x] Add the value object `AgentInteractionContextEvidence.cs` under `AgentInteraction/`: `public record AgentInteractionContextEvidence(AgentInteractionContextMode Mode, int FullContextTokenCount, int UsedContextTokenCount, int MessageCount, int ReservedOutputTokenCount, int ContextWindowTokenLimit, int ProviderCapabilityVersion, string ContextPolicyReference, string? BoundedBehaviorReference)`. This is the **safe audit evidence** recorded on both outcome events (AC2 "safe context evidence", AC4 "audit-safe metadata"). Carries ONLY safe numerics/enums/references — NEVER message text, prompt, claims, tokens(secret), PartyId personal data, or provider payloads (AD-9, AD-14). `BoundedBehaviorReference` is `null` for `Full`; for a blocked-before-load case the numeric fields are `0`/`Unknown` and the `Reason` (on the event) classifies the failure.
  - [x] Add the server-trusted command `BuildAgentInteractionContext.cs` under `AgentInteraction/Commands/`: `public record BuildAgentInteractionContext(string AgentInteractionId, AgentInteractionContextMeasurement Measurement)` (plain `public record`, NO base interface, NO attribute — mirror `EvaluateAgentInteractionGate.cs` / `RequestAgentInteraction.cs`). XML doc MUST state: the `Measurement` is **server-assembled from a trusted live Conversations read + token measurement + provider-catalog budget read** by `AgentInteractionContextOrchestrator` (Task 4); the pure aggregate never reads dependencies itself (AD-3); any client-supplied measurement is stripped/overwritten by the orchestrator. The interaction id and tenant come from the `CommandEnvelope` (`AggregateId`/`TenantId`); `AgentInteractionId` on the payload mirrors the gate command's redundant-id precedent.
  - [x] Add the durable outcome events under `AgentInteraction/Events/` implementing `IEventPayload` (these RECORD the context decision as Audit Evidence — FR-24 — so they are success events, NOT `IRejectionEvent`, exactly like `AgentInteractionGateFailed`):
    - `AgentInteractionContextReady.cs`: `public record AgentInteractionContextReady(string AgentInteractionId, AgentInteractionContextEvidence Evidence) : IEventPayload` — transitions status to `ContextReady`. Covers AC2 (full) and AC4 (bounded) via `Evidence.Mode`.
    - `AgentInteractionContextBlocked.cs`: `public record AgentInteractionContextBlocked(string AgentInteractionId, AgentInteractionContextBlockReason Reason, AgentInteractionContextEvidence Evidence) : IEventPayload` — transitions status to `ContextBlocked`. This is the durable context-blocked audit record (AC3). `Evidence` still carries the measured tokens + budget + policy so an administrator can see WHY it was blocked (e.g. `FullContextTokenCount` vs `ContextWindowTokenLimit − ReservedOutputTokenCount`).
  - [x] Add the structural rejection under `AgentInteraction/Events/Rejections/` implementing `IRejectionEvent` (context **cannot be evaluated** — distinct from a recorded context-blocked decision): `AgentInteractionContextNotBuildableRejection.cs`: `public record AgentInteractionContextNotBuildableRejection(string AgentInteractionId, AgentInteractionContextNotBuildableReason Reason) : IRejectionEvent`. Add the enum `AgentInteractionContextNotBuildableReason.cs`: `Unknown = 0, InteractionNotRequested, InteractionNotAuthorized`. Mirror `AgentInteractionGateNotEvaluableRejection.cs` — carries only the id plus a safe classification enum.
  - [x] Add the safe inspection query/view under `AgentInteraction/Queries/` (read binding deferred, mirroring `GetAgentInteractionGateEvidenceQuery.cs` + view + result so administrators can distinguish "context policy failures" — FR-25):
    - `GetAgentInteractionContextEvidenceQuery.cs`: `public record GetAgentInteractionContextEvidenceQuery(string AgentInteractionId)`.
    - `AgentInteractionContextInspectionStatus.cs` (enum): `Unknown = 0, Success, NotAuthorized, NotFound` — mirror `AgentInteractionGateInspectionStatus.cs`.
    - `AgentInteractionContextEvidenceView.cs`: `public record AgentInteractionContextEvidenceView(string AgentInteractionId, AgentInteractionStatus Status, AgentInteractionContextEvidence? Evidence, AgentInteractionContextBlockReason? BlockReason)` — the safe audit view; `Evidence`/`BlockReason` let an administrator distinguish a full vs bounded vs blocked context decision (FR-25) without any raw content.
    - `AgentInteractionContextEvidenceResult.cs`: `public record AgentInteractionContextEvidenceResult(AgentInteractionContextInspectionStatus Status, AgentInteractionContextEvidenceView? Evidence)` with `Success(view)`/`NotAuthorized()`/`NotFound()` factories — mirror `AgentInteractionGateEvidenceResult.cs`. On `NotAuthorized`/`NotFound` the view is `null` so a failed inspection NEVER reveals whether the interaction exists in another tenant (AC1 tenant isolation; FR-19).
  - [x] Keep `Hexalith.Agents.Contracts` inward-only (no sibling-module contract references, no server/provider/Dapr/UI packages, no `Hexalith.Conversations.Contracts` import). All new identifiers (`AgentInteractionId`, the context-policy reference) stay opaque `string`s; the `ContextPolicyReference` reuses `AgentInteractionSnapshot.DefaultContextPolicyReference` as its single source of truth — do NOT introduce a competing default string. [Source: ARCHITECTURE-SPINE.md#AD-9; 2-2 story Task 1; ProjectReferenceDirectionTests.cs (Contracts references nothing)]

- [x] **Task 2 - Implement the pure context evaluation on the AgentInteraction aggregate + state** (AC: #1, #2, #3, #4)
  - [x] Add a **third** static handler to `src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.cs`: `public static DomainResult Handle(BuildAgentInteractionContext command, AgentInteractionState? state, CommandEnvelope envelope)`. Keep the existing `Handle(RequestAgentInteraction, …)` and `Handle(EvaluateAgentInteractionGate, …)` unchanged. The new handler is auto-discovered by the existing assembly scan (no host change).
  - [x] Guard cascade (use the **positive** `state is { IsRequested: true } requested` pattern — Story 2.2's CA1062 learning: the negative `state is not { IsRequested: true }` early-return is not recognized as a null-guard for later `state.Status` access): `ArgumentNullException.ThrowIfNull(command/envelope)` → `string interactionId = envelope.AggregateId` → `if (state is { IsRequested: true } requested)` then: **idempotent terminal check** (if `requested.Status` is already `ContextReady` or `ContextBlocked` → `DomainResult.NoOp()`) → **authorization precondition** (if `requested.Status != AgentInteractionStatus.Authorized` → `DomainResult.Rejection([new AgentInteractionContextNotBuildableRejection(interactionId, AgentInteractionContextNotBuildableReason.InteractionNotAuthorized)])`) → **evaluate** via `AgentInteractionContextPolicy.Evaluate(interactionId, command.Measurement)`. The fall-through (state not requested) → `DomainResult.Rejection([new AgentInteractionContextNotBuildableRejection(interactionId, AgentInteractionContextNotBuildableReason.InteractionNotRequested)])`.
  - [x] **Idempotent terminal context (AD-13):** the context decision is recorded **once and is terminal**; the aggregate NEVER silently flips a recorded `ContextReady`/`ContextBlocked` decision. A re-issued context command on an already-decided interaction is a clean `NoOp`. (A re-issued command on a `Denied`/`Blocked` gate outcome is NOT a no-op — it is `InteractionNotAuthorized`, because context must never be built on a call that failed the gate.)
  - [x] **Pure evaluation** via a new internal helper `AgentInteractionContextPolicy.Evaluate(interactionId, measurement)` (see next subtask). Keep the aggregate PURE (AD-3): emit events only. No Conversations read, no token counting, no provider SDK, no catalog read, no Dapr, no HTTP, no logging/telemetry, no `DateTimeOffset.UtcNow`, no `Guid.NewGuid`. The measurement arrives pre-assembled from trusted server reads (Task 4); the aggregate's only job is the deterministic measurement→decision computation.
  - [x] Add `src/Hexalith.Agents/AgentInteraction/AgentInteractionContextPolicy.cs` (internal static, mirror `AgentInvocationGatePolicy.cs`). It holds the pure budget math and is **shared by the aggregate and the orchestrator** (via the existing `InternalsVisibleTo("Hexalith.Agents.Server")`) so they cannot drift — exactly like `AgentInvocationGatePolicy`. Two entry points:
    - `Evaluate(string interactionId, AgentInteractionContextMeasurement m) -> DomainResult` (used by the aggregate).
    - `Decide(AgentInteractionContextMeasurement m) -> AgentInteractionStatus` (used by the orchestrator to compute the returned status from the same rule).
  - [x] **Budget rules (the heart of AC2/AC3/AC4 — see the "Context Budget Rules" table in Dev Notes):**
    1. If `m.LoadOutcome != Loaded` → `ContextBlocked` with reason mapped: `Unauthorized`/`Unavailable` → `ContextUnavailable`; `Stale` → `ContextNotFresh`; `Unknown` → `ContextUnavailable`. Evidence numerics are `0`/`Unknown`.
    2. Else validate the budget: if `m.ContextWindowTokenLimit <= 0` OR `m.ReservedOutputTokenCount < 0` OR `m.ReservedOutputTokenCount >= m.ContextWindowTokenLimit` OR `m.ProviderCapabilityVersion <= 0` → `ContextBlocked(ModelBudgetUnavailable)` (fail closed — the budget could not be trusted).
    3. Else compute `availableContextBudget = m.ContextWindowTokenLimit - m.ReservedOutputTokenCount` and `fits = m.FullContextTokenCount <= availableContextBudget`.
    4. If `fits` → `ContextReady` with `Evidence.Mode = Full`, `UsedContextTokenCount = FullContextTokenCount`, `BoundedBehaviorReference = null`.
    5. Else if `m.ApprovedBoundedBehavior is { } bounded` AND `bounded.BoundedContextTokenLimit > 0` AND `bounded.BoundedContextTokenLimit <= availableContextBudget` → `ContextReady` with `Evidence.Mode = Bounded`, `UsedContextTokenCount = Min(FullContextTokenCount, bounded.BoundedContextTokenLimit)`, `BoundedBehaviorReference = bounded.BehaviorReference` (AC4 — behavior + bounds + policy version recorded; never silent because the behavior reference is explicit evidence).
    6. Else → `ContextBlocked(ExceedsModelBudget)` (AC3 — oversized + no approved bounded behavior; NEVER a silent truncation). Evidence records `FullContextTokenCount` + budget so audit shows the overflow.
  - [x] Extend `src/Hexalith.Agents/AgentInteraction/AgentInteractionState.cs` **additively**: add `public AgentInteractionContextEvidence? ContextEvidence { get; set; }` and `public AgentInteractionContextBlockReason? ContextBlockReason { get; set; }` (mirror the nullable `GateVerdicts` precedent). In `Apply(AgentInteractionContextReady e)` set `Status = AgentInteractionStatus.ContextReady; ContextEvidence = e.Evidence;`. In `Apply(AgentInteractionContextBlocked e)` set `Status = AgentInteractionStatus.ContextBlocked; ContextEvidence = e.Evidence; ContextBlockReason = e.Reason;`. Add a no-op `Apply(AgentInteractionContextNotBuildableRejection e)` via the existing `MarkReplayOnlyEventHandled()` helper. **Every** non-`InteractionRequested` apply keeps the `if (!IsRequested) return;` guard so replay over a stream that begins before the request stays total (copy the exact guard from `Apply(AgentInteractionAuthorized)`).
  - [x] Do NOT add any new snapshot fields and do NOT mutate the `AgentInteractionSnapshot`. The frozen `ContextPolicyReference` (default `"full-conversation-v1"`) is READ as input to context building; the concrete context-policy version recorded in evidence flows from it. The budget numbers are NOT on the snapshot — they are read live from the ProviderCatalog at build time (Task 4) for the snapshotted `ProviderId`/`ModelId`/`ProviderCapabilityVersion`. [Source: AgentInteractionSnapshot.cs:37-54; AD-4; AD-10]

- [x] **Task 3 - Add the live Conversations context-read seam + the deferred token-measurement port (fail-closed)** (AC: #1, #2, #3)
  - [x] Add `src/Hexalith.Agents.Server/Ports/IConversationContextReader.cs` → `Task<ConversationContextReadResult> ReadAsync(string tenantId, string sourceConversationId, string callerPartyId, string callerPrincipalId, CancellationToken ct)`. **Caller-identity note:** the Conversations authorized read keys on a security **principal** (`GetConversationQuery.CallerPrincipalId`, sent as the `X-Caller-Principal-Id` header and consumed by Conversations' tenant-access service) — this is conceptually distinct from a `PartyId` (which Conversations uses for participants/authors). Carry BOTH on this port: `callerPrincipalId` maps to `GetConversationQuery.CallerPrincipalId` for the authorized read, and `callerPartyId` is available for any participation cross-check. The request DTO (Task 4) carries `ActorUserId` (the principal) and `CallerPartyId`; pass `ActorUserId` as `callerPrincipalId`. Resolving a fully reconciled caller-principal is a known V1 seam choice that finalizes with the live binding (config-gated; unit tests use stubs, so the default graph still fails closed safely). This is the **content** read that Story 2.2's `IConversationAccessReader` deferred to this story ("the live `IConversationClient` binding is deferred to Story 2.3 which wires the live context read"). It is distinct from `IConversationAccessReader` (which returns only an access outcome + freshness for the gate); this reader returns the **loaded visible timeline content** needed for token measurement plus the load classification + freshness. Add `ConversationContextReadResult.cs`: `public record ConversationContextReadResult(AgentInteractionContextLoadOutcome Outcome, IReadOnlyList<ConversationContextMessage>? Messages, int MessageCount, bool IsFresh)` with a static `Unavailable` fail-closed default (mirror `ConversationAccessReadResult.Unavailable`). Add the **server-internal, transient** carrier `ConversationContextMessage.cs`: `public record ConversationContextMessage(string Text, DateTimeOffset CreatedAt)` — this holds the sensitive visible message text ONLY for in-memory token measurement; it is NEVER serialized to EventStore, NEVER put on a command/event/view/result, and NEVER logged (AD-14). It lives under `Server/Ports/` and stays inside the Server boundary.
  - [x] Add the **live** `src/Hexalith.Agents.Server/Ports/ConversationClientContextReader.cs` implementing `IConversationContextReader` over the Conversations PUBLIC seam `IConversationClient.GetConversationAsync(GetConversationQuery)`. Mapping (read the actual types in `Hexalith.Conversations.Client`/`.Contracts` before coding):
    - Build `GetConversationQuery(SchemaVersion SchemaVersion, TenantId TenantId, string CallerPrincipalId, string CorrelationId, ConversationId ConversationId)` (exact param order/types — use `SchemaVersion.Current`) mapping the Agents opaque `tenantId`/`sourceConversationId` strings into the Conversations `TenantId`/`ConversationId` value types (`sealed record(string Value)`); pass `callerPrincipalId` as `CallerPrincipalId` and the request's correlation id as `CorrelationId`.
    - On `ConversationClientResult<ConversationDetailResult>`: `!IsSuccess` → `Outcome = Unavailable`. On success inspect `ConversationDetailResult` by its `FreshnessState` (a `ProjectionTrustState` `sealed record` with instances `Current`/`Stale`/`Rebuilding`/`Unavailable`/`Forbidden`/`Redacted` — there is NO `Visible` instance; `Visible`/`Hidden`/`Unavailable` are the result's FACTORY method names, not discriminator values) plus `Details`: `Details is null` with `Forbidden`/`Redacted` → `Unauthorized`; `Details is null` otherwise (`Unavailable`/`Rebuilding`) → `Unavailable`; `Details` present but `ConversationDetailsV1.Freshness.AllowsTrustBearingDecision() == false` (i.e. not `Current`/`Current`/`!IsStale`) → `Stale`; `Details` present + trust-bearing → `Loaded`, projecting `ConversationDetailsV1.Messages` (`ConversationTimelineMessageProjectionV1.Text` + `CreatedAt`, ordered) into `ConversationContextMessage[]` and `MessageCount`.
    - Wrap the whole call in fail-closed exception handling: `catch (Exception ex) when (ex is not OperationCanceledException)` → return `ConversationContextReadResult.Unavailable` (NEVER propagate the raw exception or its message — AD-14, no payload/stack-trace leak).
  - [x] Add `src/Hexalith.Agents.Server/Ports/DeferredConversationContextReader.cs` returning `Task.FromResult(ConversationContextReadResult.Unavailable)` (fail-closed, mirror `DeferredConversationAccessReader` / `DeferredAgentConfigurationSnapshotReader`). It is the safe default when no live Conversations binding is configured (so an accidental production call yields a clean `ContextBlocked(ContextUnavailable)` rather than a 500).
  - [x] Add `src/Hexalith.Agents.Server/Ports/IConversationContextTokenMeasurer.cs` → `Task<ConversationContextTokenMeasurement> MeasureAsync(IReadOnlyList<ConversationContextMessage> messages, string providerId, string modelId, CancellationToken ct)`. Add `ConversationContextTokenMeasurement.cs`: `public record ConversationContextTokenMeasurement(bool IsAvailable, int TokenCount)` with a static `NotAvailable` fail-closed default. Add `DeferredConversationContextTokenMeasurer.cs` returning `NotAvailable` (fail closed → the budget read maps to `ModelBudgetUnavailable` / block). **Do NOT bind a specific tokenizer library** — no token-counting utility exists in the module and the architecture keeps provider SDK "deferred, adapter-local when selected." Keep the live token-measurement binding deferred behind this port so the budget decision stays pure + unit-testable (the orchestrator measures, the aggregate decides on the supplied count). [Source: ARCHITECTURE-SPINE.md#Stack "Provider SDK Deferred; adapter-local"; AD-3]
  - [x] **Reuse — do NOT re-create:** `IProviderCatalogReader.GetEntryAsync(tenantId, providerId, modelId, ct)` already exists, is already registered, and returns `ProviderCatalogEntryReadResult(Status, Entry)` whose `ProviderCatalogEntryView` carries `ContextWindowTokenLimit`, `MaxOutputTokenLimit`, and `CapabilityVersion` — this is the model-budget source. Reuse it; add no duplicate. The reserved output tokens = the entry's `MaxOutputTokenLimit` (the configured output ceiling for the selected model — AC2 "after reserving configured output tokens"). [Source: ProviderCatalogEntryView.cs:35-42; IProviderCatalogReader.cs; Program.cs:55]

- [x] **Task 4 - Implement the context-building orchestration (trusted measurement assembly, no side effects)** (AC: #1, #2, #3, #4)
  - [x] Add `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionContextOrchestrator.cs` (mirror the thin 6-step shape of `AgentInteractionGateOrchestrator.cs`). Constructor injects `IConversationContextReader`, `IConversationContextTokenMeasurer`, `IProviderCatalogReader` (reused), and `IAgentCommandDispatcher` — each `ArgumentNullException.ThrowIfNull`.
  - [x] `ExecuteAsync(AgentInteractionContextRequest request, CancellationToken ct)`:
    1. **Read** the conversation context through `IConversationContextReader.ReadAsync(...)` (fail-closed try/catch → `Unavailable`).
    2. If `read.Outcome != Loaded` → assemble a measurement with that load outcome and `0` numerics (skip measurement/budget — the policy maps it to `ContextBlocked`). Otherwise continue.
    3. **Measure** tokens via `IConversationContextTokenMeasurer.MeasureAsync(read.Messages!, request.ProviderId, request.ModelId, ct)` (fail-closed try/catch → `NotAvailable`). If `!IsAvailable` → drive `ModelBudgetUnavailable` (set budget limits to a value the policy rejects, or carry a flag — see budget rules; simplest: treat as `ContextWindowTokenLimit = 0` so the policy blocks with `ModelBudgetUnavailable`).
    4. **Read budget** via `IProviderCatalogReader.GetEntryAsync(request.TenantId, request.ProviderId, request.ModelId, ct)` (fail-closed try/catch). If not `Success`/entry null/not `SupportsTextGeneration`/limits invalid → `ContextWindowTokenLimit`/`ReservedOutputTokenCount` set so the policy blocks with `ModelBudgetUnavailable`. Else `ContextWindowTokenLimit = entry.ContextWindowTokenLimit`, `ReservedOutputTokenCount = entry.MaxOutputTokenLimit`, `ProviderCapabilityVersion = entry.CapabilityVersion`.
    5. **Resolve the context policy** from `request.ContextPolicyReference` into `AgentInteractionBoundedContextBehavior?`. For V1 the only policy is `"full-conversation-v1"` → `null` (no approved bounded behavior — fail closed when oversized; OQ-10 keeps bounded behavior deferred). Keep this a small pure helper (e.g. `ContextPolicyResolution.Resolve(reference)`); document that a future story adds bounded policies. Any unknown reference also resolves to `null` (fail closed).
    6. **Assemble** the server-trusted `AgentInteractionContextMeasurement(loadOutcome, fullContextTokenCount, messageCount, contextWindowTokenLimit, reservedOutputTokenCount, providerCapabilityVersion, request.ContextPolicyReference, approvedBoundedBehavior)` — any client-supplied measurement value is discarded.
    7. **Build** the `BuildAgentInteractionContext(interactionId, measurement)` command and the `CommandEnvelope` (`AggregateId = request.AgentInteractionId`, `Domain = "agent-interaction"`, `CommandType = nameof(BuildAgentInteractionContext)`, `BuildTrustedExtensions(request.ClientSuppliedExtensions)` stripping the reserved-key set — copy `_reservedExtensionKeys` + `BuildTrustedExtensions` verbatim from the gate orchestrator).
    8. **Dispatch** via `IAgentCommandDispatcher.DispatchAsync(envelope, ct)` (live dispatch stays deferred behind `DeferredAgentCommandDispatcher`).
    9. **Return** a safe `AgentInteractionContextOutcomeResult(interactionId, status)` where `status` is computed from the SAME pure rule the aggregate uses — `AgentInteractionContextPolicy.Decide(measurement)` — so orchestrator and aggregate cannot drift.
  - [x] Add `Application/AgentInteractions/AgentInteractionContextRequest.cs` (request + `AgentInteractionContextOutcomeResult` outcome record in one file, mirroring `AgentInteractionGateRequest.cs`). The request carries `MessageId`, `CorrelationId`, `TenantId`, `AgentInteractionId`, the snapshot-recorded `SourceConversationId`/`CallerPartyId`/`ProviderId`/`ModelId`/`ProviderCapabilityVersion`/`ContextPolicyReference` (these come from the recorded `InteractionRequested`/snapshot — passed in by the durable owner of the context step), `ActorUserId`, `ClientCorrelationId?`, and `ClientSuppliedExtensions?`. `AgentInteractionContextOutcomeResult(string AgentInteractionId, AgentInteractionStatus Status)`.
  - [x] **No side effects (AC3):** the orchestration MUST NOT call any provider adapter (no model invocation — generation is Story 2.4), MUST NOT post to Conversations (`AppendMessageAsync` — posting is Story 2.5), and MUST NOT create a Proposed Agent Reply. It only reads conversation content (read-only `GetConversationAsync`), measures tokens, reads the catalog budget, and dispatches the context command. **The raw conversation text (`ConversationContextMessage.Text`) is used only transiently for measurement and then discarded — it is NEVER persisted by Agents, never put on the command/result, never logged** (AD-14; Conversations remains the owner of the content).
  - [x] Register in `src/Hexalith.Agents.Server/Program.cs` alongside the existing deferred registrations (the new aggregate handler needs no host change — it is auto-discovered by the existing `AddEventStoreDomainService(typeof(AgentsAssemblyMarker).Assembly, …)` scan):
    - `builder.Services.AddSingleton<IConversationContextTokenMeasurer, DeferredConversationContextTokenMeasurer>();`
    - The context reader: register the **live** `ConversationClientContextReader` only when a `Conversations` config section exists (mirror the `if (builder.Configuration.GetSection("Parties").Exists()) { … }` conditional at Program.cs:40-43), otherwise register `DeferredConversationContextReader`. **The Conversations client registration extension is `AddHexalithConversationsClient` (NOT `AddConversationsClient`/`AddPartiesClient`) and its signature DIFFERS from the Parties pattern** — it is `IServiceCollection.AddHexalithConversationsClient(Action<ConversationClientOptions> configure)` (a lambda), not `IConfiguration`-based. `ConversationClientOptions` has a single `Uri? Endpoint`. So register with e.g. `builder.Services.AddHexalithConversationsClient(o => o.Endpoint = new Uri(builder.Configuration["Conversations:BaseUrl"]!));` then `builder.Services.AddSingleton<IConversationContextReader, ConversationClientContextReader>();`. (Verify the exact `ConversationClientOptions` member names in `Hexalith.Conversations.Client/ConversationClientServiceCollectionExtensions.cs` before coding.)
    - `builder.Services.AddScoped<AgentInteractionContextOrchestrator>();`
  - [x] Add the Conversations.Client source `ProjectReference` to **`src/Hexalith.Agents.Server/Hexalith.Agents.Server.csproj` only** (the Server boundary): `<ProjectReference Include="$(HexalithConversationsRoot)\src\Hexalith.Conversations.Client\Hexalith.Conversations.Client.csproj" />`. **A single Client reference suffices** — `Hexalith.Conversations.Client.csproj` already references `Hexalith.Conversations.Contracts` transitively, so the query/result/projection types flow in (adding the Contracts reference explicitly is harmless but optional). The `$(HexalithConversationsRoot)` MSBuild root is already defined in `Directory.Build.props`. Mirror the existing Parties.Client block (csproj:31-32). Contracts/Client/UI/domain projects MUST NOT reference Conversations — only Server. [Source: Hexalith.Agents.Server.csproj:31-32; Directory.Build.props $(HexalithConversationsRoot)]

- [x] **Task 5 - Add focused tests and run the narrow verification** (AC: #1, #2, #3, #4)
  - [x] **Domain tests** (`tests/Hexalith.Agents.Tests/`): extend `AgentInteractionTestData.cs` with a `StateAuthorized()` helper (apply `InteractionRequested` then `AgentInteractionAuthorized` so the context step's precondition is met), measurement builders (`Measurement(loadOutcome, fullTokens, windowLimit, reservedOut, …)`, `LoadedMeasurement(...)`, `FullFitsMeasurement()`, `OversizedMeasurement()`, `BoundedApprovedMeasurement(...)`), and **add the three new event cases** to the `ApplyAll` switch. Add `AgentInteractionContextAggregateTests.cs` + extend `AgentInteractionStateReplayTests.cs` covering:
    - full context fits → `AgentInteractionContextReady(Mode=Full)` + state `ContextReady`, `UsedContextTokenCount == FullContextTokenCount`;
    - approved bounded behavior + oversized → `AgentInteractionContextReady(Mode=Bounded)` + `BoundedBehaviorReference` recorded + `UsedContextTokenCount == bounded limit` (AC4);
    - **oversized + no approved bounded behavior → `AgentInteractionContextBlocked(ExceedsModelBudget)`** — the AD-17 named "context-too-large blocking" gate test; assert NO `ContextReady` event is emitted (never a silent truncation, AC3/AC4);
    - stale load → `AgentInteractionContextBlocked(ContextNotFresh)`; unauthorized/unavailable load → `AgentInteractionContextBlocked(ContextUnavailable)`; invalid/zero budget → `AgentInteractionContextBlocked(ModelBudgetUnavailable)`;
    - `BuildAgentInteractionContext` on a not-yet-requested aggregate → `AgentInteractionContextNotBuildableRejection(InteractionNotRequested)`; on a `Requested`-but-not-`Authorized` / `Denied` / `Blocked` interaction → `…(InteractionNotAuthorized)`;
    - idempotent re-build on an already `ContextReady`/`ContextBlocked` interaction → `NoOp` (decision never flips);
    - replay determinism over a stream containing request + authorize + context events; persisted `AgentInteractionContextNotBuildableRejection` is a replay-safe no-op; full reflection-dispatch + JSON round-trip via `ProcessAsync`.
  - [x] **Contract tests** (`tests/Hexalith.Agents.Contracts.Tests/`): System.Text.Json round-trip for `BuildAgentInteractionContext`, `AgentInteractionContextReady`, `AgentInteractionContextBlocked`, `AgentInteractionContextNotBuildableRejection`, `AgentInteractionContextMeasurement`, `AgentInteractionBoundedContextBehavior`, `AgentInteractionContextEvidence`, the new enums, the query, the view + result; marker conformance (`AgentInteractionContextReady`/`AgentInteractionContextBlocked` are `IEventPayload`; `AgentInteractionContextNotBuildableRejection` is `IRejectionEvent`); enum serialize-by-name + `Unknown` fallback; **`AgentInteractionStatus` additive extension does not perturb existing `Unknown`/`Requested`/`Authorized`/`Denied`/`Blocked` round-trips** (ordinals 0-4 unchanged, 5/6 added). The assembly-wide `ContractsSecretNonDisclosureTests` auto-covers the new types — confirm no member trips the forbidden secret/PII tokens. **Explicitly assert** the measurement/evidence/view types carry ONLY safe numerics/enums/references (no `Text`, prompt, message content, claims, tokens-secret, `PartyId`, or provider payload member), and `AgentInteractionContextEvidenceResult.NotAuthorized()`/`NotFound()` carry a `null` view (AC1 tenant isolation). If you add an attribute-absence assertion, scope it to "no `Hexalith`-namespaced attribute" (Story 2.1 learning: the compiler emits `Nullable*Attribute` on records with nullable members).
  - [x] **Server tests** (`tests/Hexalith.Agents.Server.Tests/`): `AgentInteractionContextOrchestratorTests.cs` with NSubstitute stubs proving (a) loaded + fits → dispatched `BuildAgentInteractionContext` with `Measurement.LoadOutcome == Loaded` and the policy returns `ContextReady`; (b) oversized → dispatched measurement + returned `ContextBlocked`; (c) stale read → `ContextBlocked` (`ContextNotFresh`); (d) `Hidden`/`Unavailable` read → `ContextBlocked` (`ContextUnavailable`); (e) catalog missing/disabled/invalid-limits → `ContextBlocked` (`ModelBudgetUnavailable`); (f) a reader/measurer/catalog stub that THROWS → fail-closed block (NO unhandled exception, NO raw error text in the outcome — AD-14); (g) client-supplied measurement values and reserved client extensions are discarded/stripped; (h) **no provider adapter is invoked, no `IConversationClient.AppendMessageAsync` is called, no proposal is created** (mirror `Only_reads_…_no_provider_invocation_or_conversation_post`); (i) **the dispatched command and the returned result contain NO raw message text** (assert the serialized envelope/outcome has none of the stub's conversation text); (j) with ALL bindings left as their `Deferred*` defaults the context build fails closed to `ContextBlocked` (`ContextUnavailable`). Add a focused `ConversationClientContextReaderTests.cs` proving the `GetConversationAsync` mapping: `Visible`+fresh → `Loaded` with messages; `Hidden` → `Unauthorized`; `Unavailable` → `Unavailable`; stale freshness → `Stale`; client `!IsSuccess` / thrown exception → `Unavailable` (fail closed, no raw error). The structural guard tests (`ProjectReferenceDirectionTests`, `ModuleLayout`, `PublicContractPackageBoundaryTests`, `StructuralSeedConformanceTests`, `PackageVersionCentralizationTests`, `BuildContractConformanceTests`) must stay green — note `ProjectReferenceDirectionTests` only inspects `Hexalith.Agents*` references so the new `Hexalith.Conversations.Client` Server reference does not trip it (like the existing Parties.Client reference); verify `PublicContractPackageBoundaryTests` (compiled-assembly external-leak guard) still passes since all Conversations types stay inside the Server adapter.
  - [x] Keep xUnit v3 `3.2.2` + Shouldly `4.3.0` (no raw `Assert.*`); NSubstitute `5.3.0` only outside aggregate logic; aggregate tests are pure command/state/event tests. Test method names follow the surrounding files' snake_case `[Fact]`/`[Theory]` style.
  - [x] Write a test-summary artifact to `_bmad-output/implementation-artifacts/tests/2-3-test-summary.md` and include it in the File List (matches the prior-story convention).
  - [x] Run from `/home/administrator/projects/hexalith/agents/Hexalith.Agents`:
    - `dotnet restore Hexalith.Agents.slnx`
    - `dotnet build Hexalith.Agents.slnx --configuration Release` (must be 0 warnings / 0 errors — `TreatWarningsAsErrors=true`; if the default parallel build flakes while traversing project references, use serialized `-m:1` per the Story 2.2 learning)
    - `dotnet test tests/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj --configuration Release`
    - `dotnet test tests/Hexalith.Agents.Contracts.Tests/Hexalith.Agents.Contracts.Tests.csproj --configuration Release`
    - `dotnet test tests/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj --configuration Release`
    - Regression: `Hexalith.Agents.UI.Tests` consumes Contracts — confirm it still builds/passes after the additive enum change. Do NOT run solution-wide `dotnet test`. (If the sandbox blocks VSTest's local TCP listener with `SocketException (13): Permission denied`, run the built xUnit v3 test executables directly — Story 2.2 learning.)

## Dev Notes

### Critical Guardrails

- This story is the **Conversation context-building step ONLY**, layered onto the `AgentInteraction` aggregate (Story 2.1) and gated on the `Authorized` status (Story 2.2). Implement: the context command + the `ContextReady`/`ContextBlocked` outcome events + the `NotBuildable` rejection, the safe measurement/evidence contracts, the pure aggregate context evaluation + state transition, the **live Conversations content read** (`IConversationContextReader` over `IConversationClient.GetConversationAsync`), the deferred token-measurement port, the context orchestration, and tests. Do **NOT** implement: provider generation + the Content Safety check (Story 2.4 — this story performs NO model invocation), automatic posting to Conversations (Story 2.5 — NO `AppendMessageAsync`), or invocation UX/status UI (Story 2.6 — this story only RECORDS the statuses 2.6 renders). [Source: epics.md#Epic-2; ARCHITECTURE-SPINE.md sequence lines 240-243]
- **AD-11 is the heart of this story.** "V1 context is built only from authorized Conversations detail and visible timeline content. If full source context cannot be loaded fresh enough or cannot fit the selected model context budget after reserving configured output tokens, record context-blocked failure and create no provider call, proposal, or Conversation Message." Every AC traces to this sentence; its *Prevents* clause forbids silent truncation and summary substitution. [Source: ARCHITECTURE-SPINE.md#AD-11; PRD FR-9]
- **Pure aggregate, side effects outside (AD-3).** The Conversations read, token measurement, and catalog budget read all happen in the Server orchestration/adapters and feed back through the trusted `BuildAgentInteractionContext` command. The aggregate does the deterministic budget math only — the EXACT same shape as the Story 2.2 gate (orchestrator assembles verdicts → `EvaluateAgentInteractionGate` → pure `AgentInvocationGatePolicy`). [Source: ARCHITECTURE-SPINE.md#AD-3; AgentInteractionAggregate.cs Handle(EvaluateAgentInteractionGate) :98-133]
- **Context-blocked is a recorded SUCCESS outcome, NOT an `IRejectionEvent`.** The interaction durably transitions to `ContextBlocked` with safe evidence — that record IS the Audit Evidence (FR-24, AC3, FR-25 "distinguish context policy failures"). Reserve `IRejectionEvent` (`AgentInteractionContextNotBuildableRejection`) for the case where context **cannot be evaluated at all** (interaction not requested, or not authorized) — that produces no state change. This is the exact `AgentInteractionGateFailed` (success) vs `AgentInteractionGateNotEvaluableRejection` (rejection) distinction from Story 2.2. [Source: AgentInteractionGateFailed.cs:5-27; AgentInteractionGateNotEvaluableRejection.cs]
- **Fail closed everywhere (FR-21, AD-12).** Missing/unauthorized/stale/unavailable load → block; unobtainable or invalid budget → block; oversized with no approved bounded behavior → block. A reader/measurer/catalog that throws or returns not-available → block (`ContextUnavailable`/`ModelBudgetUnavailable`), never a pass and never an unhandled exception. With all live bindings deferred, every context build fails closed to `ContextBlocked(ContextUnavailable)` — the correct safe default until the real Conversations/tokenizer bindings are wired. [Source: PRD FR-21; ARCHITECTURE-SPINE.md#AD-12]
- **Never silently truncate (AD-11, NFR Context Bounds, §5 Non-Goal).** Oversized context with no approved bounded behavior MUST block — never quietly trim to fit. The ONLY way bounded context is used is an explicit, approved `AgentInteractionBoundedContextBehavior` whose `BehaviorReference` + bounds are recorded as evidence (AC4). V1's only context policy (`"full-conversation-v1"`) approves NO bounded behavior, so V1 always blocks on overflow. [Source: PRD §5 Non-Goals; NFR Context Bounds; OQ-10]
- **OQ-10 is an open question bound to THIS story.** "Which approved bounded-context behavior, if any, is allowed when a Conversation is too large for the selected model, and what provider/model budgets define that branch? — Owner: Architecture — Revisit before context-building implementation stories are accepted." Resolution: implement the bounded-context branch's **shape** (the `Bounded` mode, evidence, and policy-gated path) so AC4 is satisfiable and tested, but ship V1 with **no approved bounded behavior** wired (the policy resolver returns `null` for `"full-conversation-v1"`). The bounded path is exercised only by tests that supply an approved behavior. A future story binds a concrete bounded policy once OQ-10 is decided. Do NOT invent a truncation/summarization behavior. [Source: PRD OQ-10; ARCHITECTURE-SPINE.md#AD-11 Prevents clause]
- **Sensitive content & redaction (AD-14, NFR Privacy).** Loaded Conversation context is "context-derived content" = sensitive, the same class as the `Prompt` from Story 2.1. The raw text (`ConversationContextMessage.Text`) is used ONLY transiently in the Server for token measurement and is then discarded — it is NEVER persisted by Agents (Conversations owns it), NEVER put on a command/event/view/result/state, and NEVER written to logs, telemetry dimensions, queue summaries, or status badges. Only safe metadata (token COUNTS, budget numbers, policy reference, capability version, mode) goes on the evidence. This keeps the new events content-free, so they are NOT subject to the AD-14 "content-bearing workflows stay disabled until payload protection" gate. [Source: ARCHITECTURE-SPINE.md#AD-14; PRD NFR Privacy, Provider Safety; 2-1 Prompt handling]
- **Idempotency & determinism (AD-13).** The context decision is recorded once and is terminal — re-evaluation on a decided interaction is a `NoOp`; the decision never silently flips. The context step reuses the deterministic `AgentInteractionId` (no new id derivation). Command-layer dedup by `CausationId`/`MessageId` is automatic (EventStore actor) — do not re-implement. The durable owner (AD-18) coordinates context loading as a replay/idempotency-safe step. [Source: ARCHITECTURE-SPINE.md#AD-13, #AD-18; 2-2 idempotent-terminal pattern]
- **No cross-tenant disclosure (AC1, FR-19).** Tenant scope comes from the envelope; the live `GetConversationAsync` read is tenant-scoped and the load outcome is a coarse safe enum (`Unauthorized`/`Unavailable` are returned identically whether a conversation is absent or cross-tenant). The evidence inspection returns a `null` view on `NotAuthorized`/`NotFound`. [Source: PRD FR-19; AD-12; AgentInteractionGateEvidenceResult.cs]

### Why No `ContextLoading` Status

Story 2.1's `AgentInteractionStatus` doc comment forward-listed "context-loading" as a possible later state, and the UX state table shows a `context loading` Agent-Call state. **This story deliberately does NOT add a durable `ContextLoading` status.** The architecture sequence records only two outcomes back to the interaction — `RecordContextReady` or `ContextBlocked` (ARCHITECTURE-SPINE.md lines 240-243) — exactly like the Story 2.2 gate transitioned `Requested → Authorized | Denied | Blocked` with no transient "authorizing" status. "Context loading" is the **transient UI representation** of an `Authorized` interaction whose context build is in flight (the orchestrator is mid-read before it dispatches the single context command); it is surfaced by Story 2.6 from the in-flight call state, not persisted as an aggregate status. Adding a durable loading status would require an extra started-event with no architectural backing and would complicate idempotency. If a later story needs a durable in-flight marker, it can be appended additively then. [Source: ARCHITECTURE-SPINE.md sequence lines 237-243; AgentInteractionStatus.cs:5-8; UX EXPERIENCE.md state table]

### Design: Where Each Responsibility Lives

```
(durable owner / context step — AD-18; gated on Status == Authorized; live Conversations binding conditional)
        │  AgentInteractionContextRequest (interactionId + snapshot-recorded ids + ContextPolicyReference, ActorUserId)
        ▼
Hexalith.Agents.Server — AgentInteractionContextOrchestrator                 [impure: reads, measures, dispatches]
        │  1. IConversationContextReader.ReadAsync  → loaded visible timeline content + load outcome + freshness
        │        (live ConversationClientContextReader over IConversationClient.GetConversationAsync — AD-6;
        │         Hidden→Unauthorized, Unavailable→Unavailable, !trust-bearing→Stale, Visible+fresh→Loaded)
        │  2. IConversationContextTokenMeasurer.MeasureAsync(messages, providerId, modelId) → token count [DEFERRED]
        │  3. IProviderCatalogReader.GetEntryAsync → ContextWindowTokenLimit / MaxOutputTokenLimit / CapabilityVersion [REUSE]
        │  4. resolve ContextPolicyReference → approved bounded behavior?  (V1 "full-conversation-v1" → none)
        │  each read fail-closed (catch → Unavailable / NotAvailable; never leak raw error — AD-14)
        │  → assemble trusted AgentInteractionContextMeasurement (token COUNT only, never raw text)
        │  → BuildAgentInteractionContext(interactionId, measurement)
        │  → CommandEnvelope(AggregateId=interactionId, Domain="agent-interaction"); strip reserved client extensions
        │  → IAgentCommandDispatcher.Dispatch(...)   [DeferredAgentCommandDispatcher — no live dispatch yet]
        │  → return AgentInteractionContextOutcomeResult(id, status)   ← safe; status via shared AgentInteractionContextPolicy.Decide
        ▼
Hexalith.Agents — AgentInteractionAggregate.Handle(BuildAgentInteractionContext, state, envelope)   [pure: events only]
        │  guards → not-requested rejection → not-authorized rejection → terminal NoOp →
        │  AgentInteractionContextPolicy.Evaluate(measurement):
        │     load != Loaded                       → ContextBlocked(ContextUnavailable | ContextNotFresh)
        │     invalid/zero budget                  → ContextBlocked(ModelBudgetUnavailable)
        │     fullTokens ≤ window − reservedOutput  → ContextReady(Full)
        │     else + approved bounded behavior     → ContextReady(Bounded, bounds recorded)
        │     else                                 → ContextBlocked(ExceedsModelBudget)
        ▼
AgentInteractionState.Apply(...)   [pure: in-place, replay-safe]   Status → ContextReady | ContextBlocked ; ContextEvidence recorded
```

No model invocation, no Conversations post, no proposal anywhere in this flow. Raw conversation text never leaves the Server adapter. Generation (2.4) and posting (2.5) attach to the same aggregate later, gated on `Status == ContextReady`. [Source: ARCHITECTURE-SPINE.md#AD-3, #AD-6, #AD-11, #AD-18; 2-2 gate design]

### Current Code State To Preserve

Read these files completely before editing; they are the exact templates to mirror (do not reinvent):

- `Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.cs` — the Story-2.2 `Handle(EvaluateAgentInteractionGate, …)` (positive `state is { IsRequested: true } requested` pattern, idempotent-terminal `NoOp`, not-evaluable rejection fall-through, pure events-only shape). Add the third `Handle(BuildAgentInteractionContext, …)` beside it.
- `Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInteractionState.cs` — `IsRequested`, `Status`, the nullable `GateVerdicts` precedent, the `Apply(AgentInteractionAuthorized)`/`Apply(AgentInteractionGateFailed)` with the `if (!IsRequested) return;` guard, the `MarkReplayOnlyEventHandled()` no-op pattern. Extend additively with `ContextEvidence` + `ContextBlockReason` and the three new `Apply` overloads.
- `Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInvocationGatePolicy.cs` — the internal-static pure-helper shape with the `Evaluate(…) -> DomainResult` + `Decide(…) -> AgentInteractionStatus` twin shared by aggregate and orchestrator. `AgentInteractionContextPolicy.cs` is its sibling (budget math instead of verdict classification).
- `Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInteractionRequestPolicy.cs` — re-exports `DefaultContextPolicyReference = AgentInteractionSnapshot.DefaultContextPolicyReference`. Reuse this single source; do not add a competing default.
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/AgentInteractionStatus.cs` — append ordinals 5/6 additively (do not reshape 0-4).
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/AgentInteractionSnapshot.cs` — the frozen snapshot: read `ProviderId`/`ModelId`/`ProviderCapabilityVersion`/`ContextPolicyReference`; do NOT mutate it or add fields. The budget numbers are NOT here — they come from the catalog at build time.
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/Events/AgentInteractionGateFailed.cs` + `AgentInteractionAuthorized.cs` — the `IEventPayload` success-event shape (id + safe payload, no wall-clock field) to copy for the two context outcome events.
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/Queries/AgentInteractionGateEvidenceView.cs` + `…Result.cs` + `…InspectionStatus.cs` + `GetAgentInteractionGateEvidenceQuery.cs` — the "safe evidence view + null-view-on-NotAuthorized/NotFound result" shape to copy for the context evidence query.
- `Hexalith.Agents/src/Hexalith.Agents.Server/Ports/IConversationAccessReader.cs` + `ConversationAccessReadResult.cs` + `DeferredConversationAccessReader.cs` — the Story-2.2 deferred access seam that explicitly hands the live `GetConversationAsync` wiring to THIS story; mirror its result/Unavailable shape for `IConversationContextReader`.
- `Hexalith.Agents/src/Hexalith.Agents.Server/Ports/IProviderCatalogReader.cs` + `…/ProviderCatalog/ProviderCatalogEntryView.cs` — the reused budget source (`ContextWindowTokenLimit`/`MaxOutputTokenLimit`/`CapabilityVersion`). Already registered in `Program.cs:55`.
- `Hexalith.Agents/src/Hexalith.Agents.Server/Ports/DeferredAgentConfigurationSnapshotReader.cs` — the return-not-available deferred shape to copy for the deferred reader/measurer.
- `Hexalith.Agents/src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionGateOrchestrator.cs` + `AgentInteractionGateRequest.cs` — the thin 6-step orchestrator shape, `_reservedExtensionKeys`, `BuildTrustedExtensions`, per-read fail-closed try/catch, `CommandEnvelope` build, deferred dispatch, safe outcome via the shared policy. `AgentInteractionContextOrchestrator` mirrors it with the context readers.
- `Hexalith.Agents/src/Hexalith.Agents.Server/Program.cs` — canonical host: the `if (GetSection("Parties").Exists())` conditional-live-client pattern (40-43), the deferred reader + scoped orchestrator registrations (93-96). Add the context measurer + conditional context reader + context orchestrator alongside.
- `Hexalith.Agents/src/Hexalith.Agents.Server/Hexalith.Agents.Server.csproj` — the Parties.Client/Contracts source `ProjectReference` block (31-32) to mirror for Conversations.Client.
- `Hexalith.Conversations/src/Hexalith.Conversations.Client/IConversationClient.cs` + `…Contracts/Queries/GetConversationQuery.cs`, `ConversationDetailResult.cs`, `ConversationDetailsV1.cs`, `…Projections/ConversationTimelineMessageProjectionV1.cs`, `ProjectionFreshnessV1.cs`, `…TrustStates/ProjectionTrustState.cs` — the live read seam + return shape + freshness helper (`AllowsTrustBearingDecision()`). Read these before writing `ConversationClientContextReader`.
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentInteractionTestData.cs` / `AgentInteractionGateAggregateTests.cs` / `AgentInteractionStateReplayTests.cs`, `…Contracts.Tests/AgentInteractionGateContractsTests.cs`, `…Server.Tests/AgentInteractionGateOrchestratorTests.cs` + `ProjectReferenceDirectionTests.cs` — fixture builders, the snake_case `[Fact]` Shouldly style, and the structural guards to extend/keep green.

What must be preserved:

- `.slnx` only, `net10.0`, `LangVersion 14`, nullable, implicit usings, **warnings as errors**, Central Package Management, no inline package versions. **No new packages** — the context step needs none (token measurement is a deferred port with no library bound). [Source: Directory.Build.props; Directory.Packages.props; global.json (SDK 10.0.301)]
- Aggregate purity and replay-safety: no I/O, no Conversations/catalog reads, no token counting, no wall-clock, no `Guid.NewGuid`, no direct state mutation outside `Apply`, no-op `Apply` for the rejection. [Source: ARCHITECTURE-SPINE.md#AD-3; AgentInteractionState.cs]
- Contracts stay provider-SDK-free, secret-value-free, PII-free, content-free, and free of sibling-module contract references (NO `Hexalith.Conversations.Contracts` import in Contracts — the Conversations types live ONLY in the Server adapter). The `AgentInteractionStatus` extension is additive — existing ordinals 0-4 untouched so Story 2.1/2.2 round-trip/replay tests stay green. [Source: ProjectReferenceDirectionTests.cs:22; ARCHITECTURE-SPINE.md#AD-9]
- Sibling Hexalith modules referenced as **source `ProjectReference`s** via the `$(HexalithConversationsRoot)`/`$(HexalithPartiesRoot)`/etc. discovery blocks — never converted to NuGet, and Agents references only the public `*.Client`/`*.Contracts` seams (never `Hexalith.Conversations.Server` internals). [Source: Directory.Build.props; ARCHITECTURE-SPINE.md#AD-6]

### Context Budget Rules (AC2/AC3/AC4 — the pure decision)

The orchestrator assembles one `AgentInteractionContextMeasurement`; the aggregate decides on it. **Reserved output tokens = the catalog entry's `MaxOutputTokenLimit`** (the configured output ceiling for the selected model — AC2 "after reserving configured output tokens"). `availableContextBudget = ContextWindowTokenLimit − ReservedOutputTokenCount`.

| Condition (evaluated in order) | Outcome | Status | Evidence |
| --- | --- | --- | --- |
| `LoadOutcome` is `Unauthorized`/`Unavailable`/`Unknown` | block | `ContextBlocked` | reason `ContextUnavailable`; numerics `0` |
| `LoadOutcome` is `Stale` | block | `ContextBlocked` | reason `ContextNotFresh`; numerics `0` |
| budget invalid (`ContextWindowTokenLimit ≤ 0`, `ReservedOutputTokenCount < 0`, `ReservedOutputTokenCount ≥ ContextWindowTokenLimit`, or `ProviderCapabilityVersion ≤ 0`) | block | `ContextBlocked` | reason `ModelBudgetUnavailable` |
| `Loaded` and `FullContextTokenCount ≤ availableContextBudget` | full | `ContextReady` | `Mode=Full`, `UsedContextTokenCount=FullContextTokenCount`, budget + policy ref + capability version recorded (AC2) |
| `Loaded`, oversized, approved bounded behavior present + its limit fits | bounded | `ContextReady` | `Mode=Bounded`, `BoundedBehaviorReference` + bounds + `UsedContextTokenCount` + policy ref recorded (AC4) |
| `Loaded`, oversized, no approved bounded behavior | block | `ContextBlocked` | reason `ExceedsModelBudget`; `FullContextTokenCount` + budget recorded so audit shows the overflow (AC3 — never silent) |

V1 (`"full-conversation-v1"`) → `ApprovedBoundedBehavior` is always `null`, so the bounded row is unreachable in production and the oversized case always blocks. [Source: PRD FR-9; ARCHITECTURE-SPINE.md#AD-10, #AD-11; ProviderCatalogEntryView.cs:35-42]

### Server Ports (new + reused)

| Port | New/Reuse | Method | Deferred impl | Live binding |
| --- | --- | --- | --- | --- |
| `IConversationContextReader` | NEW | `ReadAsync(tenantId, sourceConversationId, callerPartyId, ct)` → `ConversationContextReadResult` | `DeferredConversationContextReader` → `Unavailable` | **`ConversationClientContextReader`** over `IConversationClient.GetConversationAsync` — registered when a `Conversations` config section exists (this story wires it) |
| `IConversationContextTokenMeasurer` | NEW | `MeasureAsync(messages, providerId, modelId, ct)` → `ConversationContextTokenMeasurement` | `DeferredConversationContextTokenMeasurer` → `NotAvailable` | deferred (no tokenizer library bound; adapter-local when selected) |
| `IProviderCatalogReader` | REUSE | `GetEntryAsync(tenantId, providerId, modelId, ct)` → `ProviderCatalogEntryReadResult` | `DeferredProviderCatalogReader` (existing) | existing |
| `IAgentCommandDispatcher` | REUSE | `DispatchAsync(envelope, ct)` | `DeferredAgentCommandDispatcher` (existing) | existing |

Deferred convention (mandatory, mirrors Stories 1.2–2.2): live external bindings stay deferred so the DI graph is complete and unit-testable; the decision logic + measurement assembly are implemented and tested NOW against NSubstitute stubs. The live `ConversationClientContextReader` IS authored in this story (per Story 2.2's hand-off) but registered only behind a `Conversations` config section so the default graph still fails closed. [Source: 2-2 Deferred convention; Program.cs:40-43, 93-96]

### Cross-Module Boundaries (Conversations now read LIVE; others referenced only)

- **Conversations:** context is loaded through the PUBLIC `IConversationClient.GetConversationAsync(GetConversationQuery)` authorized read seam (AD-6). `GetConversationQuery(SchemaVersion, TenantId, CallerPrincipalId, CorrelationId, ConversationId)` uses Conversations value types (`TenantId`/`ConversationId` are `sealed record(string Value)`); map the Agents opaque `string`s into them inside the Server adapter only. The return `ConversationClientResult<ConversationDetailResult>` exposes `ConversationDetailResult` (`FreshnessState`, `Details`, factories `Visible`/`Hidden`/`Unavailable`) → `ConversationDetailsV1.Messages` (`IReadOnlyList<ConversationTimelineMessageProjectionV1>`, each with `string Text` + `DateTimeOffset CreatedAt`) and `ConversationDetailsV1.Freshness` (`ProjectionFreshnessV1` with `AllowsTrustBearingDecision()` = `FreshnessState==Current && ReasonCode==Current && !IsStale` — use this for the `Loaded` vs `Stale` decision). Agents never writes Conversation streams and never posts here (posting is Story 2.5). [Source: Hexalith.Conversations.Client/IConversationClient.cs:53-55; Contracts/Queries/ConversationDetailResult.cs; ConversationDetailsV1.cs; Projections/ConversationTimelineMessageProjectionV1.cs; ProjectionFreshnessV1.cs; ARCHITECTURE-SPINE.md#AD-6]
- **ProviderCatalog:** budget metadata is read live via the existing `IProviderCatalogReader.GetEntryAsync` for the snapshotted `ProviderId`/`ModelId`. The `ProviderCatalogEntryView` carries `ContextWindowTokenLimit`, `MaxOutputTokenLimit`, `CapabilityVersion`. Per AD-4 the interaction snapshotted the `ProviderCapabilityVersion` at request time; if the current catalog entry's `CapabilityVersion` no longer matches or the entry is missing/disabled/not text-capable, fail closed (`ModelBudgetUnavailable`). The provider catalog is the budget source, NOT the snapshot. [Source: ProviderCatalogEntryView.cs:29-42; AD-4; AD-10]
- **EventStore:** `CommandEnvelope.ToString()`/`EventEnvelope.ToString()` redact payloads with `[REDACTED]`; the context events add no content-bearing fields anyway (only safe numerics/enums/references). `AggregateId` regex `^[a-zA-Z0-9]([a-zA-Z0-9._-]*[a-zA-Z0-9])?$`, ≤256, no colons — the context command reuses the deterministic `AgentInteractionId` as `AggregateId` (no new id derivation). `DomainResult.Success`/`Rejection`/`NoOp` are the only outcome shapes; a result cannot mix events and rejections. [Source: 2-2 EventStore boundary; CommandEnvelope.cs; DomainResult.cs]
- **Tenants/Parties:** unchanged from prior stories — `TenantId`/`CallerPartyId` stay opaque envelope-/snapshot-supplied `string`s; no PII on any event/view. The gate (Story 2.2) already proved tenant access + caller Party + conversation access before `Authorized`; this story re-reads conversation content within that same authorized tenant scope. [Source: 2-2 Cross-Module Boundaries]

### Latest Technical Information

- No new packages. The context step is pure domain + orchestration over existing/new deferred ports; provider SDK / tokenizer packages remain out of scope (token measurement is a deferred port with NO library bound — introduce one in a later adapter story when a model is selected). xUnit v3 `3.2.2`, Shouldly `4.3.0`, NSubstitute `5.3.0` centrally managed; SDK pinned `10.0.301`. Conversations is a local sibling source `ProjectReference` (architecture pins commit `46df0cd`). [Source: Directory.Packages.props; global.json; ARCHITECTURE-SPINE.md#Stack]
- AD-18 durable-owner runtime (Microsoft Agent Framework workflow / Dapr Workflow) is the eventual caller of the context step between the gate and generation; its live topology stays deferred (as Stories 2.1/2.2 deferred the AppHost). The context orchestrator is implemented + unit-tested standalone now, and the live Conversations client binding is registered conditionally. [Source: ARCHITECTURE-SPINE.md#AD-18; #Deferred]

### Testing Requirements

- **Aggregate** (`Hexalith.Agents.Tests`): full-fits → `ContextReady(Full)`; approved-bounded + oversized → `ContextReady(Bounded)` with bounds; **oversized + no bounded → `ContextBlocked(ExceedsModelBudget)`** (the AD-17 "context-too-large blocking" gate; assert no `ContextReady`); stale → `ContextBlocked(ContextNotFresh)`; unauthorized/unavailable → `ContextBlocked(ContextUnavailable)`; invalid budget → `ContextBlocked(ModelBudgetUnavailable)`; not-requested → `NotBuildable(InteractionNotRequested)`; requested-but-not-authorized/denied/blocked → `NotBuildable(InteractionNotAuthorized)`; idempotent re-build on a decided interaction → `NoOp`; replay determinism over request+authorize+context streams; persisted rejection replay-safe no-op; full `ProcessAsync` reflection-dispatch + JSON round-trip.
- **Contracts** (`Hexalith.Agents.Contracts.Tests`): round-trip all new types; marker conformance (outcome events `IEventPayload`, rejection `IRejectionEvent`); enum serialize-by-name + `Unknown` fallback; secret/PII/content guard stays green; explicit assertion that measurement/evidence/view carry ONLY safe numerics/enums/references (no `Text`/message content/prompt/claims/tokens-secret/PartyId/provider payload) and the evidence result view is `null` on NotAuthorized/NotFound; `AgentInteractionStatus` additive extension does not perturb existing 0-4 round-trips.
- **Server** (`Hexalith.Agents.Server.Tests`): per-outcome measurement mapping + returned status; fail-closed on reader/measurer/catalog throw or not-available → block (no raw error in outcome); client-supplied measurement discarded, reserved extensions stripped; all-deferred → `ContextBlocked(ContextUnavailable)`; **no provider invocation, no Conversations post, no proposal; no raw context text on the dispatched command or returned result**; `ConversationClientContextReader` `GetConversationAsync` mapping (Visible/Hidden/Unavailable/Stale/exception); structural guard tests (`ProjectReferenceDirectionTests`, `ModuleLayout`, `PublicContractPackageBoundaryTests`, seed/package guards) remain green.
- Build/test loop (run from `Hexalith.Agents/`): `dotnet restore Hexalith.Agents.slnx`; `dotnet build Hexalith.Agents.slnx --configuration Release` (0W/0E; serialized `-m:1` if parallel build flakes); then `dotnet test` each of `Hexalith.Agents.Tests`, `Hexalith.Agents.Contracts.Tests`, `Hexalith.Agents.Server.Tests` individually `--configuration Release`. Do not run solution-wide `dotnet test`. Regression: confirm `Hexalith.Agents.UI.Tests` still builds/passes after the additive enum change. (If the sandbox blocks VSTest's TCP listener, run the built xUnit v3 executables directly — Story 2.2 learning.)

### Project Structure Notes

New/changed code (no new projects — extend existing `Hexalith.Agents.Contracts`, `Hexalith.Agents`, `Hexalith.Agents.Server`, and the three test projects):

- `src/Hexalith.Agents.Contracts/AgentInteraction/` — **new** `AgentInteractionContextMode`, `AgentInteractionContextLoadOutcome`, `AgentInteractionContextBlockReason`, `AgentInteractionContextNotBuildableReason`, `AgentInteractionContextInspectionStatus` (enums); `AgentInteractionBoundedContextBehavior`, `AgentInteractionContextMeasurement`, `AgentInteractionContextEvidence` (value objects); `Commands/BuildAgentInteractionContext`; `Events/AgentInteractionContextReady`, `Events/AgentInteractionContextBlocked`; `Events/Rejections/AgentInteractionContextNotBuildableRejection`; `Queries/GetAgentInteractionContextEvidenceQuery`, `Queries/AgentInteractionContextEvidenceView`, `Queries/AgentInteractionContextEvidenceResult`; **modify** `AgentInteractionStatus` (append `ContextReady`/`ContextBlocked`).
- `src/Hexalith.Agents/AgentInteraction/` — **modify** `AgentInteractionAggregate` (add context `Handle`), `AgentInteractionState` (add `ContextEvidence`/`ContextBlockReason` + 3 `Apply`); **new** `AgentInteractionContextPolicy`.
- `src/Hexalith.Agents.Server/Ports/` — **new** `IConversationContextReader`/`ConversationContextReadResult`/`ConversationContextMessage`/`ConversationClientContextReader`/`DeferredConversationContextReader`, `IConversationContextTokenMeasurer`/`ConversationContextTokenMeasurement`/`DeferredConversationContextTokenMeasurer`.
- `src/Hexalith.Agents.Server/Application/AgentInteractions/` — **new** `AgentInteractionContextOrchestrator`, `AgentInteractionContextRequest` (+ `AgentInteractionContextOutcomeResult`), and a small `ContextPolicyResolution` helper (or fold the V1 resolver into the orchestrator).
- `src/Hexalith.Agents.Server/Program.cs` — **modify** (register the token measurer + conditional context reader + context orchestrator).
- `src/Hexalith.Agents.Server/Hexalith.Agents.Server.csproj` — **modify** (add the Conversations.Client source `ProjectReference`).
- `tests/` — 66 (+ extend `AgentInteractionTestData.cs`, `AgentInteractionStateReplayTests.cs`); `Hexalith.Agents.Contracts.Tests/AgentInteractionContextContractsTests.cs`; `Hexalith.Agents.Server.Tests/AgentInteractionContextOrchestratorTests.cs` + `ConversationClientContextReaderTests.cs`; `_bmad-output/implementation-artifacts/tests/2-3-test-summary.md`.

Discovery loaded: root epics + nested planning artifacts (PRD `prd-agents-2026-06-23` FR-9/10/12/19/20/21/24/25 + Context-Bounds/Privacy/Provider-Safety/Reliability NFRs + OQ-10; architecture spine `architecture-agents-2026-06-23-2` AD-3/4/6/9/10/11/12/13/14/17/18 + the interaction-lifecycle sequence; UX `ux-agents-2026-06-23` Agent-Call state table + accessibility floor), the as-built Agents module source (the Story-2.1/2.2 `AgentInteraction` aggregate/state/policy/contracts/orchestrators/ports, the reused `IProviderCatalogReader` budget source, the deferred `IConversationAccessReader` seam), the Conversations public client seam (`GetConversationAsync` → `ConversationDetailResult`/`ConversationDetailsV1`/`ConversationTimelineMessageProjectionV1`/`ProjectionFreshnessV1`), and sibling `project-context.md` for EventStore/Conversations/Parties/Tenants. Prepared with parallel research subagents analyzing the architecture spine, PRD, as-built code, and Story 2.1 + UX simultaneously.

### References

- [Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-2.3-Build-Conversation-Context-With-Safe-Bounds]
- [Source: _bmad-output/initiative-agents/archive-v6/epics.md#Epic-2-Safe-Conversation-Invocation-And-Automatic-Replies]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-9-Build-V1-Conversation-Context]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-10-Handle-Generation-Failure]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-12-Prevent-Automatic-Posting-When-Policy-Fails]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-19-Enforce-Tenant-Isolation]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-21-Fail-Closed-On-Dependency-Uncertainty]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-24-Capture-Agent-Audit-Evidence]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#FR-25-Expose-Operational-Status]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#NFR-Context-Bounds]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#OQ-10-Bounded-Context-Behavior]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-11-Conversation-Context-Bounds]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-3-Pure-Aggregates-Side-Effects-Outside]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-4-Interaction-Snapshot]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-6-Conversations-Boundary]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-10-Provider-Capability-Floor]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-12-Authorization-And-Dependency-Uncertainty]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-13-Idempotent-External-Effects]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-14-Sensitive-Content-And-Secret-Safety]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-17-Contract-And-Test-Gates]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-18-Hybrid-Agent-Runtime-Ownership]
- [Source: Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInteractionState.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents/AgentInteraction/AgentInvocationGatePolicy.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/AgentInteractionStatus.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/AgentInteractionSnapshot.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/AgentInteraction/Events/AgentInteractionGateFailed.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/ProviderCatalog/ProviderCatalogEntryView.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Ports/IConversationAccessReader.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Ports/IProviderCatalogReader.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionGateOrchestrator.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Program.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Hexalith.Agents.Server.csproj]
- [Source: Hexalith.Agents/tests/Hexalith.Agents.Server.Tests/ProjectReferenceDirectionTests.cs]
- [Source: Hexalith.Conversations/src/Hexalith.Conversations.Client/IConversationClient.cs]
- [Source: Hexalith.Conversations/_bmad-output/project-context.md]
- [Source: _bmad-output/initiative-agents/tickets/epic-safe-conversation-invocation-and-automatic-replies/tickets/story-request-hexa-from-a-source-conversation-plan.md]
- [Source: _bmad-output/initiative-agents/tickets/epic-safe-conversation-invocation-and-automatic-replies/tickets/story-enforce-invocation-authorization-and-dependency-readiness-plan.md]

## Story Completion Status

Ultimate context engine analysis completed - comprehensive developer guide created. Story status is `ready-for-dev`.

## Dev Agent Record

### Agent Model Used

Claude Opus 4.8 (1M context) — `claude-opus-4-8[1m]`

### Debug Log References

- `dotnet build Hexalith.Agents.slnx --configuration Release -m:1` → **0 warnings / 0 errors** (`TreatWarningsAsErrors=true`).
- `dotnet test` per project (Release): `Hexalith.Agents.Tests` **456/456**, `Hexalith.Agents.Contracts.Tests` **140/140**, `Hexalith.Agents.Server.Tests` **178/178**; regression `Hexalith.Agents.UI.Tests` **156/156**. No VSTest socket failure occurred. (Counts re-verified during the 2026-06-24 senior review; the earlier 451/169 figures predated the added budget-boundary and `ContextPolicyResolution` tests.)
- Mid-build fixes: the internal `AgentInteractionContextPolicy` is not visible to `Hexalith.Agents.Server.Tests` (removed a redundant direct call — the orchestrator's returned status already proves the decision); added `using Hexalith.Agents.Contracts.Agent;` to the orchestrator test for `AgentResponseMode`; discarded a configured-substitute call to silence CS4014.

### Completion Notes List

- **Contracts (Task 1):** additive `AgentInteractionStatus.ContextReady=5`/`ContextBlocked=6` (ordinals 0–4 untouched); new enums `AgentInteractionContextMode`, `AgentInteractionContextLoadOutcome`, `AgentInteractionContextBlockReason`, `AgentInteractionContextNotBuildableReason` (all serialize-by-name, `Unknown=0`) and `AgentInteractionContextInspectionStatus` (mirrors the gate inspection status); value objects `AgentInteractionBoundedContextBehavior`, `AgentInteractionContextMeasurement`, `AgentInteractionContextEvidence` (safe numerics/enums/references only — no raw text); command `BuildAgentInteractionContext`; events `AgentInteractionContextReady`/`AgentInteractionContextBlocked` (`IEventPayload` success records); rejection `AgentInteractionContextNotBuildableRejection` (`IRejectionEvent`); query/view/result. Contracts stays inward-only (no Conversations import — the `ContextPolicyReference` reuses `AgentInteractionSnapshot.DefaultContextPolicyReference`).
- **Pure domain (Task 2):** third `AgentInteractionAggregate.Handle(BuildAgentInteractionContext, …)` with the guard cascade (positive `state is { IsRequested: true } requested` → idempotent terminal `NoOp` → `InteractionNotAuthorized` rejection unless `Authorized` → pure `AgentInteractionContextPolicy.Evaluate`); fall-through → `InteractionNotRequested`. `AgentInteractionContextPolicy` holds the budget math shared by aggregate (`Evaluate`) and orchestrator (`Decide`) via the existing `InternalsVisibleTo("Hexalith.Agents.Server")`. State extended additively with `ContextEvidence`/`ContextBlockReason` + 3 `Apply` overloads (each keeping the `if (!IsRequested) return;` guard; the rejection is a no-op). Aggregate stays pure — no I/O, time, or `Guid.NewGuid`.
- **Server ports (Task 3):** new `IConversationContextReader`/`ConversationContextReadResult`/`ConversationContextMessage` (the transient sensitive-text carrier — never serialized/logged), the **live** `ConversationClientContextReader` over `IConversationClient.GetConversationAsync` (Hidden/Redacted→Unauthorized, Unavailable/Rebuilding→Unavailable, !trust-bearing→Stale, visible+fresh→Loaded; fully fail-closed try/catch), `DeferredConversationContextReader`, and the deferred token-measurement port (`IConversationContextTokenMeasurer`/`ConversationContextTokenMeasurement`/`DeferredConversationContextTokenMeasurer`). Reused `IProviderCatalogReader` as the budget source — no duplicate.
- **Orchestration (Task 4):** `AgentInteractionContextOrchestrator` (read content → measure tokens → read catalog budget → resolve policy → assemble trusted measurement → dispatch `BuildAgentInteractionContext`; raw text discarded after measurement, reserved client extensions stripped, returned status via the shared policy). `AgentInteractionContextRequest`/`AgentInteractionContextOutcomeResult` and the pure `ContextPolicyResolution` (V1 `"full-conversation-v1"` and any unknown reference → `null` bounded behavior). `Program.cs` registers the deferred measurer, the conditional live/deferred context reader (behind a `Conversations` config section via `AddHexalithConversationsClient`), and the scoped orchestrator. `Hexalith.Agents.Server.csproj` adds the `Hexalith.Conversations.Client` source `ProjectReference` (Server boundary only).
- **No side effects:** no provider/model invocation (Story 2.4), no Conversations post / `AppendMessageAsync` (Story 2.5), no proposal. With all live bindings deferred, every context build fails closed to `ContextBlocked(ContextUnavailable)`. **OQ-10:** the bounded path's shape is implemented + tested, but V1 approves no bounded behavior. **No `ContextLoading` status** added (transient UI concern, Story 2.6).

### File List

**Added — Contracts (`src/Hexalith.Agents.Contracts/AgentInteraction/`)**
- `AgentInteractionContextMode.cs`
- `AgentInteractionContextLoadOutcome.cs`
- `AgentInteractionContextBlockReason.cs`
- `AgentInteractionContextNotBuildableReason.cs`
- `AgentInteractionContextInspectionStatus.cs`
- `AgentInteractionBoundedContextBehavior.cs`
- `AgentInteractionContextMeasurement.cs`
- `AgentInteractionContextEvidence.cs`
- `Commands/BuildAgentInteractionContext.cs`
- `Events/AgentInteractionContextReady.cs`
- `Events/AgentInteractionContextBlocked.cs`
- `Events/Rejections/AgentInteractionContextNotBuildableRejection.cs`
- `Queries/GetAgentInteractionContextEvidenceQuery.cs`
- `Queries/AgentInteractionContextEvidenceView.cs`
- `Queries/AgentInteractionContextEvidenceResult.cs`

**Added — Domain (`src/Hexalith.Agents/AgentInteraction/`)**
- `AgentInteractionContextPolicy.cs`

**Added — Server (`src/Hexalith.Agents.Server/`)**
- `Ports/IConversationContextReader.cs`
- `Ports/ConversationContextReadResult.cs`
- `Ports/ConversationContextMessage.cs`
- `Ports/ConversationClientContextReader.cs`
- `Ports/DeferredConversationContextReader.cs`
- `Ports/IConversationContextTokenMeasurer.cs`
- `Ports/ConversationContextTokenMeasurement.cs`
- `Ports/DeferredConversationContextTokenMeasurer.cs`
- `Application/AgentInteractions/AgentInteractionContextOrchestrator.cs`
- `Application/AgentInteractions/AgentInteractionContextRequest.cs`
- `Application/AgentInteractions/ContextPolicyResolution.cs`

**Added — Tests**
- `tests/Hexalith.Agents.Tests/AgentInteractionContextAggregateTests.cs`
- `tests/Hexalith.Agents.Contracts.Tests/AgentInteractionContextContractsTests.cs`
- `tests/Hexalith.Agents.Server.Tests/AgentInteractionContextOrchestratorTests.cs`
- `tests/Hexalith.Agents.Server.Tests/ConversationClientContextReaderTests.cs`
- `tests/Hexalith.Agents.Server.Tests/ContextPolicyResolutionTests.cs`
- `_bmad-output/implementation-artifacts/tests/2-3-test-summary.md`

**Modified**
- `src/Hexalith.Agents.Contracts/AgentInteraction/AgentInteractionStatus.cs` (append `ContextReady`/`ContextBlocked`)
- `src/Hexalith.Agents/AgentInteraction/AgentInteractionAggregate.cs` (third `Handle`)
- `src/Hexalith.Agents/AgentInteraction/AgentInteractionState.cs` (`ContextEvidence`/`ContextBlockReason` + 3 `Apply`)
- `src/Hexalith.Agents.Server/Program.cs` (register measurer + conditional context reader + orchestrator)
- `src/Hexalith.Agents.Server/Hexalith.Agents.Server.csproj` (Conversations.Client `ProjectReference`)
- `tests/Hexalith.Agents.Tests/AgentInteractionTestData.cs` (context fixtures + `ApplyAll` cases)
- `tests/Hexalith.Agents.Tests/AgentInteractionStateReplayTests.cs` (context replay tests)
- `_bmad-output/initiative-agents/archive-v6/sprint-status.yaml` (status → review)

### Change Log

| Date | Change |
| --- | --- |
| 2026-06-24 | Implemented Story 2.3 — Build Conversation Context With Safe Bounds. Added the safe context contracts (status extension, enums, measurement/evidence value objects, command, `ContextReady`/`ContextBlocked` events, `NotBuildable` rejection, query/view/result), the pure aggregate context evaluation + `AgentInteractionContextPolicy` budget math + additive state transitions, the live Conversations content-read seam (`ConversationClientContextReader`) + deferred token-measurement port, and the context-building orchestration (trusted measurement assembly, no side effects, raw text discarded). Build 0W/0E; 456 domain + 140 contracts + 178 server tests pass; 156 UI regression tests pass. Status → review. |
| 2026-06-24 | Senior Developer Review (AI, auto-fix) — re-verified build (0W/0E) and tests (456/140/178 + 156 UI regression) and confirmed the live Conversations `GetConversationAsync` mapping is semantically correct against the real Conversations source (Hidden→Unauthorized reachable; freshness/factory semantics match). No critical or high findings. Auto-fixed: added the missing `ContextPolicyResolutionTests.cs` to the File List; corrected stale 451/169 test counts to 456/178 (Debug Log + test-summary). Recorded one low follow-up note (capability-version reconciliation). Status → done. |

## Senior Developer Review (AI)

**Reviewer:** Jérôme Piquot (automated adversarial review) · **Date:** 2026-06-24 · **Outcome:** Approve (auto-fix applied)

### What was independently verified (not just trusted)

- **Build:** `dotnet build Hexalith.Agents.slnx --configuration Release -m:1` → **0 warnings / 0 errors** (`TreatWarningsAsErrors=true`), re-run during review.
- **Tests (re-run, `--configuration Release`):** `Hexalith.Agents.Tests` **456/456**, `Hexalith.Agents.Contracts.Tests` **140/140**, `Hexalith.Agents.Server.Tests` **178/178**, regression `Hexalith.Agents.UI.Tests` **156/156**.
- **Live Conversations mapping (the highest-risk surface):** verified `ConversationClientContextReader` against the actual `Hexalith.Conversations` source. `IConversationClient.GetConversationAsync` returns `IsSuccess: true` with `Value.FreshnessState == Forbidden` + `Details == null` for a hidden conversation, so the reader's `Hidden/Redacted → Unauthorized` branch **is reachable**; `ProjectionTrustState` instances are singletons (so `==` is valid); `ProjectionFreshnessV1.AllowsTrustBearingDecision()` = `Current && Current && !IsStale` matches the `Loaded`-vs-`Stale` split; `GetConversationQuery` param order and `TenantId`/`ConversationId`/`SchemaVersion.Current` all match.
- **AC tracing:** AC1 (only authorized Conversations detail + visible timeline; no non-conversation sources), AC2 (full-fit records usage + policy version + budget metadata + safe evidence; raw text never on command/event/result — asserted by `The_dispatched_command_and_returned_result_carry_no_raw_message_text`), AC3 (oversized/not-fresh/untrustworthy-budget fail closed with no provider call / post / proposal), AC4 (approved bounded behavior records reference + bounds; oversized + no approved behavior blocks — never silent truncation) all implemented and tested, including the exact fit/over-budget boundaries.
- **Cross-cutting invariants:** pure aggregate (no I/O, time, or `Guid.NewGuid`); additive `AgentInteractionStatus` (ordinals 0–4 preserved, 5/6 appended); idempotent-terminal `NoOp` (decision never flips); replay-safe no-op for the rejection; content-free contracts (AD-14 secret/PII guard); fail-closed-by-default DI graph (`Deferred*` → `ContextBlocked(ContextUnavailable)`); reserved client-extension keys stripped; `Conversations` reference confined to the Server boundary only.

### Findings

**🔴 Critical:** none. No task marked `[x]` was found undone; every AC is implemented and tested.

**🟠 High:** none.

**🟡 Medium**

1. **File List omitted `ContextPolicyResolutionTests.cs`** (`tests/Hexalith.Agents.Server.Tests/`) — a real, dev-authored source test present in git but not documented. **Fixed:** added to the File List.

**🟢 Low**

2. **Stale recorded test counts.** Debug Log, Change Log, and `../../../../implementation-artifacts/tests/2-3-test-summary.md` recorded 451 domain / 169 server; the actual suites are 456 / 178 (the recorded figures predate the added budget-boundary and `ContextPolicyResolution` tests). **Fixed:** corrected the Debug Log, Change Log, and test-summary.
3. **`../../../../implementation-artifacts/tests/2-3-qa-e2e-test-summary.md`** is present (untracked) but not in the File List. Left as-is: it is a separate QA-automation-step artifact under `_bmad-output/`, not a dev-authored source file for this story.
4. **Capability-version reconciliation (follow-up, not auto-fixed).** Dev Notes §Cross-Module Boundaries describes failing closed (`ModelBudgetUnavailable`) when the catalog entry's `CapabilityVersion` no longer matches the snapshot-recorded `ProviderCapabilityVersion` (AD-4/AD-10); the orchestrator instead uses the catalog's current `CapabilityVersion` and never reads `request.ProviderCapabilityVersion` (documented on the request as "carried for symmetry/audit"). This matches **Task 4 step 4's explicit instruction** ("`ProviderCapabilityVersion = entry.CapabilityVersion`"), so the implementation is internally consistent and the choice is defensible (the AD-10 capability floor is re-validated by the Story 2.2 gate before `Authorized`). **No code change applied** — enforcing a match here could cause false over-blocking and would contradict the task checklist; flagged so the team can reconcile the Dev Notes prose against Task 4 in a later story if a context-time floor re-check is actually wanted.
5. **`AgentInteractionContextInspectionStatus` lacks `[JsonConverter(typeof(JsonStringEnumConverter))]`** that the other new context enums carry. Left as-is: it deliberately mirrors the `AgentInteractionGateInspectionStatus` template, the read-path binding for this query/view/result is deferred, and round-trip is covered by the contract tests.

### Decision

0 critical issues remain → **status set to `done`** and sprint tracking synced. The two documentation defects (Medium #1, Low #2) were auto-fixed in this file; the remaining Low items are recorded as notes/follow-ups and do not block automation.

## v7 requirement trace

- R2 (FR-9) — Build V1 Conversation Context; see the imported criteria and governing epic.
- R6 (FR-19) — Enforce Tenant Isolation; see the imported criteria and governing epic.
- R8 (FR-21) — Fail Closed On Dependency Uncertainty; see the imported criteria and governing epic.

## v6 epic acceptance and dependencies

As a Conversation Participant,
I want `hexa` to use the authorized Conversation context safely,
So that the answer is grounded in the Conversation without silent truncation or unrelated data exposure.

**Acceptance Criteria:**

**Given** an AgentInteraction passes invocation gates
**When** context building starts
**Then** the system loads only authorized Conversations detail and visible timeline content through supported Conversations client/API boundaries
**And** V1 excludes long-term memory, project content, folder content, file content, tool output, external-channel content, and non-conversation retrieval.

**Given** the full Source Conversation fits the selected Provider/model context budget after reserving configured output tokens
**When** context building completes
**Then** the interaction records full-context usage, context policy version, model budget metadata, and safe context evidence
**And** raw context is protected or redacted from logs, telemetry, queue summaries, and status badges.

**Given** the Source Conversation exceeds the safe context budget or cannot be loaded fresh enough
**When** no approved bounded-context behavior is configured
**Then** the system records a context-blocked failure
**And** no provider call, Proposed Agent Reply, or Conversation Message is created.

**Given** an approved bounded-context behavior exists
**When** it is used
**Then** the behavior, policy version, bounds, and audit-safe metadata are recorded
**And** the system never silently truncates context without explicit policy evidence.
