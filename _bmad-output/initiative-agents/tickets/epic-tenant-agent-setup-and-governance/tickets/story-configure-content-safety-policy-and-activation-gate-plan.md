---
baseline_commit: 8e87cd691204d497d149e4b645de4e85ba8e22e8
ticket: 7
status: "done"
type: "feature"
baseline_revision: "8e87cd691204d497d149e4b645de4e85ba8e22e8"
---

# Story 1.7: Configure Content Safety Policy And Activation Gate

Status: done

<!-- Note: Validation is optional. Run validate-create-story for quality check before dev-story. -->

## Story

As an Agent Administrator or release operator,
I want to configure the active Content Safety and prompt policy for `hexa`,
so that production or production-like enablement cannot proceed without explicit safety rules.

## Acceptance Criteria

**AC1 - Defining a Content Safety Policy records the safe policy fields + a policy version, auditable and future-only**
**Given** `hexa` has identity, Provider/model, response mode, and policy configuration
**When** an authorized administrator or release operator defines Content Safety Policy
**Then** the policy records prompt constraints, blocked or restricted output categories, safety failure handling, audit treatment, and policy version
**And** changes are auditable and affect only future Agent Calls.

**AC2 - Activation fails closed when no active Content Safety Policy exists, without exposing unsafe policy content**
**Given** no active Content Safety Policy exists
**When** an administrator attempts to activate `hexa` for production or production-like launch validation
**Then** activation is rejected
**And** status identifies Content Safety Policy as a blocker without exposing unsafe policy content.

**AC3 - Both modes share the active policy unless a stricter mode-specific policy is configured; differences are visible in safe status**
**Given** both Automatic Response Mode and Confirmation Response Mode are available
**When** Content Safety Policy is evaluated during setup
**Then** both modes use the same active policy unless a stricter mode-specific policy is configured
**And** mode-specific differences are visible in safe setup status.

**AC4 - The full activation gate is complete: all gates valid → `hexa` is active and callable; any uncertain dependency blocks**
**Given** Agent readiness is evaluated
**When** identity, Provider/model, response mode, approver policy where applicable, lifecycle, and Content Safety Policy are all valid
**Then** `hexa` can be marked active and callable in setup readiness
**And** any missing, stale, ambiguous, disabled, or unavailable dependency blocks activation.

[Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-1.7-Configure-Content-Safety-Policy-And-Activation-Gate; prds/prd-agents-2026-06-23/prd.md#4-10-content-safety-and-launch-readiness (FR-26, FR-27, NFR-7); architecture/architecture-agents-2026-06-23-2/ARCHITECTURE-SPINE.md#AD-2-Aggregate-Boundaries; #AD-3-Pure-Aggregates-Side-Effects-Outside; #AD-4-Interaction-Snapshot; #AD-12-Authorization-And-Dependency-Uncertainty; #AD-14-Sensitive-Content-And-Secret-Safety]

## Tasks / Subtasks

- [x] **Task 1 - Add the content-safety public contracts to `Hexalith.Agents.Contracts/Agent/`** (AC: #1, #2, #3)
  - [x] Add the enum `ContentSafetyFailureHandling` under `Hexalith.Agents.Contracts/Agent/` with values `Unknown = 0, BlockAndAudit, BlockWithAuditableOverride`. Decorate it `[JsonConverter(typeof(JsonStringEnumConverter))]`; document `Unknown = 0` as the fail-safe sentinel that **cannot be configured** (a defined policy must specify how a safety failure is handled). `BlockAndAudit` = failed content is blocked and audited with no override path; `BlockWithAuditableOverride` = the policy defines an auditable override path an Approver may use (FR-27 "Approvers cannot override failures unless the policy defines an auditable override path"). Note that **enforcement of this choice is Epic 2/3** (Story 2.4 / Story 3.5); this story only records the governance choice. Mirror the XML-doc/sentinel style of `ApproverPolicyBasisDisclosure.cs`.
  - [x] Add the enum `ContentSafetyAuditTreatment` with values `Unknown = 0, MetadataOnly, RedactedExcerpt` (`[JsonStringEnumConverter]`, `Unknown = 0` fail-safe sentinel, cannot be configured). `MetadataOnly` = audit records only the safety-failure classification/metadata, never the unsafe content (default safe; AD-14 "without exposing unsafe content where forbidden"); `RedactedExcerpt` = audit may record a redacted excerpt under EventStore payload-protection. Note enforcement is Epic 2/4 (Story 2.4 / Story 4.2).
  - [x] Add the policy value object `AgentContentSafetyPolicy` (bare record) under `Hexalith.Agents.Contracts/Agent/`: `AgentContentSafetyPolicy(IReadOnlyList<string> PromptConstraints, IReadOnlyList<string> BlockedOutputCategories, IReadOnlyList<string> RestrictedOutputCategories, ContentSafetyFailureHandling FailureHandling, ContentSafetyAuditTreatment AuditTreatment)`. Prompt constraints + output-category lists are **safe governance labels/descriptors** (tenant/governance-defined strings) — never secrets, never Party PII, never conversation-derived content. The exact category taxonomy/filter set is deferred to a Product+Security decision (PRD OQ-9); this story fixes the **structure**, not the taxonomy. Document that the constraint/category text is policy content kept off the status surface (AC2; AD-14) and never echoed in rejections/logs/telemetry/audit summaries. The monotonic policy *version* is assigned by the aggregate (not on this value object), exactly like `ApproverPolicyVersion`.
  - [x] Add the cohesive configuration value object `AgentContentSafetyConfiguration(AgentContentSafetyPolicy ActivePolicy, AgentContentSafetyPolicy? AutomaticModePolicy, AgentContentSafetyPolicy? ConfirmationModePolicy)` — the unit the command/event/state reuse (mirror how `AgentApproverPolicy` bundled its fields). `ActivePolicy` is the policy both modes use by default; `AutomaticModePolicy`/`ConfirmationModePolicy` are the **optional stricter mode-specific overrides** (AC3). A `null` override means "this mode uses the active policy." Document that V1 records and surfaces a mode-specific policy as the effective policy for that mode; machine-validating that an override is genuinely *stricter* than the active policy is deferred (consistent with the deferred safety-filter provider — OQ-9), so the override is a governance declaration the configurer is responsible for keeping at least as restrictive.
  - [x] Add the aggregate command `Agent/Commands/ConfigureAgentContentSafetyPolicy(AgentContentSafetyConfiguration Configuration)`. Bare record; the Agent id comes from the envelope. No policy version on the payload (the aggregate assigns it). No wall-clock, no verdict — content-safety configuration has **no external dependency to resolve**. Mirror `ConfigureAgentApproverPolicy.cs` doc style.
  - [x] Add the success event `Agent/Events/AgentContentSafetyPolicyConfigured(string AgentId, AgentContentSafetyConfiguration Configuration, int ContentSafetyPolicyVersion, int ConfigurationVersion) : IEventPayload` (no wall-clock). This durable event **is** the AC1 audit evidence of the policy choice: the configured policy (+ any mode overrides), the new monotonic `ContentSafetyPolicyVersion`, and the bumped configuration version. Mirror `AgentApproverPolicyConfigured.cs`.
  - [x] **Reuse** the existing `AgentNotFoundRejection`, `AgentAdministrationDeniedRejection`, and `InvalidAgentConfigurationRejection` (Story 1.3) for not-found / unauthorized / structurally-invalid-policy rejections — do NOT add new rejection events for those. The missing-policy activation block surfaces through the existing `AgentActivationBlockedRejection` carrying the new blocker (Task 3), exactly as the provider/approver gates do.
  - [x] Extend `AgentActivationBlocker` by **appending** (preserve existing ordinals `Unknown=0 … MissingResponseMode=7, MissingApproverPolicy=8, ApproverPolicyUnresolvable=9`): `MissingContentSafetyPolicy = 10` (no active Content Safety Policy is configured, so production/production-like enablement is not permitted). Do not reorder/renumber. Document it as the final Epic 1 activation gate (AC4 capstone).
  - [x] Extend `AgentStatusView` by **appending** (keep `IReadOnlyList<AgentActivationBlocker> ActivationBlockers` the final positional parameter): `bool HasContentSafetyPolicy`, `int ContentSafetyPolicyVersion`, `bool HasAutomaticContentSafetyOverride`, `bool HasConfirmationContentSafetyOverride`. These feed the 1.8 overview / `agent-readiness-badge` (content-safety gate + mode-specific-difference surfacing, AC3) and carry **no policy content** (presence/version booleans only — AC2). Do NOT put the policy lists, prompt constraints, or categories on the status view — they live on state and the configuration read path (`GetAgentConfigurationQuery`, deferred read-model).
  - [x] Keep `Hexalith.Agents.Contracts` inward-only (no provider SDK, no `Microsoft.Agents.AI`, no Dapr, no server infra, no sibling-module types). The Story 1.1 secret-non-disclosure guard (forbidden member tokens `Secret`/`ApiKey`/`Credential`/`Password`/`ConnectionString`, and the contracts-test PII tokens `DisplayName`/`Contact`/`Email`/`Phone`/`PersonalData`) must stay green and unweakened — all new member names (`PromptConstraints`, `BlockedOutputCategories`, `RestrictedOutputCategories`, `FailureHandling`, `AuditTreatment`, `ActivePolicy`, `ContentSafetyPolicyVersion`, `HasContentSafetyPolicy`, etc.) are clear of those tokens.

- [x] **Task 2 - Extend the pure `Agent` aggregate replay state** (AC: #1, #3)
  - [x] In `Hexalith.Agents/Agent/AgentState.cs` add: `public AgentContentSafetyConfiguration? ContentSafety { get; set; }` (null = no policy configured → fails the activation gate) and `public int ContentSafetyPolicyVersion { get; set; }` (0 until a policy is configured). These are the ONLY new durable fields — safe references/enums + a version, no secrets, no conversation-derived content (AD-9, AD-14). Document that the policy text is policy/governance content held as the durable source of truth but never surfaced on the status view, rejections, logs, or audit summaries (mirror the `Instructions` field's AD-14 note).
  - [x] Add `Apply(AgentContentSafetyPolicyConfigured e)` → set `ContentSafety = e.Configuration`, `ContentSafetyPolicyVersion = e.ContentSafetyPolicyVersion`, `ConfigurationVersion = e.ConfigurationVersion` (guarded by `if (!IsCreated) return;` exactly like the other update applies).
  - [x] No new no-op rejection `Apply` is needed — the only rejections this story emits (`AgentNotFoundRejection`, `AgentAdministrationDeniedRejection`, `InvalidAgentConfigurationRejection`, `AgentActivationBlockedRejection`) already have replay-safe no-op `Apply` overloads in `AgentState`. Confirm replay stays total.

- [x] **Task 3 - Implement the pure aggregate handler + extend the activation gate** (AC: #1, #2, #3, #4)
  - [x] In `Hexalith.Agents/Agent/AgentAggregate.cs` add `Handle(ConfigureAgentContentSafetyPolicy command, AgentState? state, CommandEnvelope envelope)` following the established guard cascade: `ArgumentNullException.ThrowIfNull(command/envelope)` → `IsAgentAdmin(envelope)` else `Denied(agentId, envelope, nameof(ConfigureAgentContentSafetyPolicy))` → `state is null || !state.IsCreated` else `AgentNotFoundRejection`. Then **structural validation** via a new private helper `ValidateAndNormalizeContentSafety(command.Configuration, out AgentContentSafetyConfiguration normalized)` (reuse `Invalid(...)` → `InvalidAgentConfigurationRejection`, never echoing a configured value). Idempotent: a configuration equal to the recorded one (active policy + both mode overrides equal by value — sequence-equal lists + equal enums + matching null/non-null overrides) → `DomainResult.NoOp()` (AD-13). Else emit `AgentContentSafetyPolicyConfigured(agentId, normalized, state.ContentSafetyPolicyVersion + 1, state.ConfigurationVersion + 1)` — bumps both the policy version (AC1) and the configuration version (AD-4); lifecycle unchanged (Story 1.3 invariant); future-only.
  - [x] Add the private helper `ValidateAndNormalizeContentSafety(AgentContentSafetyConfiguration? config, out AgentContentSafetyConfiguration normalized)` (mirror `ValidateAndNormalizeApproverPolicy` in shape and safe-reason style): reject `null` config → "Content safety configuration is required."; reject `null` `ActivePolicy` → "An active content safety policy is required."; validate+normalize the active policy via an inner `ValidateAndNormalizePolicy`; if `AutomaticModePolicy`/`ConfirmationModePolicy` are non-null, each must independently pass `ValidateAndNormalizePolicy` (a configured override must itself be a valid policy). Return a safe reason or `null` with the normalized config in `normalized`.
  - [x] Add the inner per-policy validator/normalizer `ValidateAndNormalizePolicy(AgentContentSafetyPolicy policy, out AgentContentSafetyPolicy normalized)`: reject `FailureHandling == ContentSafetyFailureHandling.Unknown` → "Content safety failure handling must be specified."; reject `AuditTreatment == ContentSafetyAuditTreatment.Unknown` → "Content safety audit treatment must be specified."; normalize each list by **`.Trim()`-ing each entry, dropping entries that are null/blank after trimming, and de-duplicating ordinally** (note: the existing `NormalizeOptionalText` helper only maps blank→`null` — it does NOT trim a non-blank value — so trim explicitly before the blank check and before storing/comparing); after normalization require **at least one** prompt constraint OR one blocked/restricted output category, else "A content safety policy must define at least one prompt constraint or output category." (an empty policy is not a real safety policy and must not satisfy the activation gate — keeping `state.ContentSafety is not null` equivalent to "a valid active policy exists"). The reason is a safe classification and **never echoes a configured value** (AD-14).
  - [x] **Configuring the policy never reads any sibling module** (AD-3): content-safety configuration is fully self-contained Agent state — there is no external dependency to resolve (unlike the approver-policy and provider gates). The aggregate stays pure — no I/O, no `UtcNow`, no `Guid.NewGuid`, no dependency reads, **no trusted envelope verdict, and no resolver port** are needed for content safety.
  - [x] **Extend `Handle(ActivateAgent)`** to feed content-safety readiness into `ComputeActivationBlockers` (Task 4): pass `hasContentSafetyPolicy: state.ContentSafety is not null`. Because an empty/invalid policy is rejected at configuration time (above), a non-null `ContentSafety` is exactly a valid active policy — so the gate is a **pure state check**, identical in spirit to the `MissingPartyIdentity`/`MissingProviderSelection` gates and needing no verdict. This means content safety **cannot be bypassed by a direct-gateway `ActivateAgent`** (no trusted verdict to forge or omit) — the aggregate reads it straight from its own rehydrated state. Update the `Handle(ActivateAgent)` block comment to record content safety as the final Epic 1 activation gate (AC2, AC4).

- [x] **Task 4 - Wire the content-safety gate into `AgentConfigurationPolicy` + `AgentInspection`** (AC: #2, #3, #4)
  - [x] Change `AgentConfigurationPolicy.ComputeActivationBlockers` to also accept `bool hasContentSafetyPolicy` (append it as the final parameter). After the existing response-mode/approver gates, append last: `if (!hasContentSafetyPolicy) blockers.Add(AgentActivationBlocker.MissingContentSafetyPolicy);`. Keep the full deterministic order: display name → instructions → party identity → provider selection → provider unavailable → response mode → approver policy missing → approver policy unresolvable → **content safety policy missing**. Update the method's XML-doc order note.
  - [x] Update both callers:
    - `AgentAggregate.Handle(ActivateAgent, ...)` passes `hasContentSafetyPolicy: state.ContentSafety is not null` (Task 3).
    - `AgentInspection.ToView(state)` passes `hasContentSafetyPolicy: state.ContentSafety is not null`, and sets the new view fields: `HasContentSafetyPolicy = state.ContentSafety is not null`, `ContentSafetyPolicyVersion = state.ContentSafetyPolicyVersion`, `HasAutomaticContentSafetyOverride = state.ContentSafety?.AutomaticModePolicy is not null`, `HasConfirmationContentSafetyOverride = state.ContentSafety?.ConfirmationModePolicy is not null`. Content safety is self-contained Agent state (no external dependency), so — unlike the provider/approver gates — `AgentInspection` surfaces the **live, accurate** content-safety gate with no `…Resolved: true` trust assumption. Keep `AgentInspection` pure (no dependency reads); extend the existing provider/approver boundary comment to note content safety needs no resolver.
  - [x] Confirm lifecycle and blockers stay distinct (Story 1.3 invariant; `agent-readiness-badge`): a configured content-safety policy clears `MissingContentSafetyPolicy` but does not by itself make a `Draft`/`Disabled` agent `Active`. This is the AC4 capstone — with this gate in place the full Epic 1 readiness set (display name, instructions, party identity, provider/model, response mode, approver policy where applicable, content safety) is complete, so a fully-configured agent with all live verdicts `Valid` activates.

- [x] **Task 5 - Content-safety config orchestration in `Hexalith.Agents.Server`** (AC: #1)
  - [x] Add `Hexalith.Agents.Server/Application/Agents/AgentContentSafetyPolicyOrchestrator` (thin): authorize the actor as Agents admin (fail closed before dispatch), strip the reserved keys from any client-supplied extensions and repopulate only the trusted `actor:agentsAdmin` server-side, build `ConfigureAgentContentSafetyPolicy(configuration)`, and dispatch through `IAgentCommandDispatcher`. **Mirror `AgentResponseModeOrchestrator` exactly** (it is the closest analog — a config orchestration with **no dependency verdict**): same `_reservedExtensionKeys` set (reuse the existing `internal const` references `AgentProviderSelectionOrchestrator.AgentAdminExtensionKey` / `ProviderSelectionValidationExtensionKey` / `AgentActivationProviderRevalidation.ApproverPolicyValidationExtensionKey` — they are `internal`, and the new orchestrator is in the same `Hexalith.Agents.Server` assembly, so do NOT widen their visibility), same `BuildTrustedExtensions` that strips reserved keys then sets only `actor:agentsAdmin = true`. No new reserved key is introduced (content-safety configuration carries no verdict).
  - [x] Add the matching server-internal request/outcome records `AgentContentSafetyPolicyRequest` + `AgentContentSafetyPolicyOutcome` (mirror `AgentResponseModeRequest`/`AgentResponseModeOutcome`): the request carries `MessageId, CorrelationId, TenantId, AgentId, ActorUserId, bool IsAgentsAdmin, AgentContentSafetyConfiguration Configuration, IReadOnlyDictionary<string,string>? ClientSuppliedExtensions = null`; the outcome carries `Denied()`/`FromDispatch()` factories.
  - [x] **Authorization note ("release operator"):** AC1/AC2 name "an authorized administrator **or release operator**." V1 gates this through the same transitional, server-populated `actor:agentsAdmin` extension used by every other config command (the aggregate's own XML-doc states the authorization model is transitional — "Replace this gate when the Agents authorization model exists"). Document in the orchestrator that the production authorization model will also recognize a distinct **release-operator** role authorized to define Content Safety Policy and perform launch validation; folding it under the single fail-closed admin gate for V1 is deliberate (a release-operator-only principal is granted when the real authz model / FR-28 launch-readiness work lands — Epic 4). Do NOT invent a second transitional extension key in this story.
  - [x] Register the orchestration in `Hexalith.Agents.Server/Program.cs`: `AgentContentSafetyPolicyOrchestrator` (scoped), in a Story 1.7 block mirroring the Story 1.6 registration. The aggregate's new `Handle` auto-registers via the existing assembly scan (`typeof(AgentsAssemblyMarker).Assembly` + `typeof(ServerAssemblyMarker).Assembly`) — no host change for the handler. **No** new port, resolver, or activation-revalidation change is needed (content safety has no external dependency to resolve, so `AgentActivationProviderRevalidation` is unchanged — it still re-resolves only provider + approver). Live command dispatch / AppHost topology remain deferred via `DeferredAgentCommandDispatcher` (mirroring 1.2/1.4/1.5/1.6). No new NuGet/SDK/sibling-module reference.

- [x] **Task 6 - Tests + narrow verification** (AC: #1, #2, #3, #4)
  - [x] **Domain (`tests/Hexalith.Agents.Tests`):** extend `AgentTestData` with: a `SampleContentSafetyPolicy` (≥1 prompt constraint + ≥1 blocked category, `BlockAndAudit`, `MetadataOnly`) and a `SampleContentSafetyConfiguration` (active only, no overrides) constant; a `StateWithContentSafety(...)` helper; the new event in the `ApplyAll` dispatch switch (`case AgentContentSafetyPolicyConfigured e: state.Apply(e); break;`); and **extend `StateWithSelectedProvider` and `StateConfirmationReady` to ALSO apply `AgentContentSafetyPolicyConfigured`** so they remain "fully readiness-cleared" states (this is the analog of how 1.6 extended `StateWithSelectedProvider` to record Automatic mode — after 1.7 a readiness-cleared state must include a content-safety policy). New `AgentContentSafetyPolicyTests`: configure success (records active policy + version, bumps `ContentSafetyPolicyVersion` and `ConfigurationVersion`, lifecycle unchanged); configure with a mode-specific override success; structural rejects → `InvalidAgentConfigurationRejection` (null config, null active policy, `Unknown` failure handling, `Unknown` audit treatment, empty active policy with no constraint/category, an invalid mode override); list normalization (blank/duplicate entries trimmed+dropped); idempotent identical configuration → `NoOp`; changed policy → new event + bumped `ContentSafetyPolicyVersion`, prior event preserved (AC1 future-only); not-found → `AgentNotFoundRejection`; unauthorized → `AgentAdministrationDeniedRejection`; replay through `Apply`.
  - [x] **Activation gate (`tests/Hexalith.Agents.Tests`):** activation blocked by `MissingContentSafetyPolicy` when all else is ready but no policy is configured (Automatic and Confirmation); a fully-configured Automatic agent (party + provider + Automatic mode + content safety) with a `Valid` provider verdict → activatable; a fully-configured Confirmation agent (… + approver policy + content safety) with `Valid` provider+approver verdicts → activatable; content safety needs **no verdict**, so a direct-gateway `ActivateAgent` cannot bypass it — verify `MissingContentSafetyPolicy` appears purely from state with any/absent verdicts; the `MissingContentSafetyPolicy` blocker is appended **last** in the documented deterministic order (a fresh draft yields `[MissingPartyIdentity, MissingProviderSelection, MissingResponseMode, MissingContentSafetyPolicy]`).
  - [x] **Update prior activation tests (critical regression — exactly as 1.5/1.6 updated their predecessors):** activation now also gates on content safety. Because `StateWithSelectedProvider`/`StateConfirmationReady` are extended to include a content-safety policy, the existing "activatable" happy paths stay green automatically; but every test that asserts an **exact blocker list** for a state **without** a content-safety policy must append `MissingContentSafetyPolicy` (in the documented last position), and any test asserting a specific `ConfigurationVersion` on the extended helper states must account for the extra config event. **Version-delta note:** extending `StateWithSelectedProvider` and `StateConfirmationReady` adds exactly **one** `AgentContentSafetyPolicyConfigured` event each, so each helper's terminal `ConfigurationVersion` increases by 1 (and a new `ContentSafetyPolicyVersion = 1` appears); in the `AgentLifecycleE2ETests` journey every `ConfigurationVersion` assertion at and after the content-safety step shifts by one. Touch at least: `AgentResponseApproverActivationTests` (the `MissingResponseMode`-only, `MissingApproverPolicy`-no-policy, and documented-blocker-order tests — e.g. a fresh draft now asserts `[MissingPartyIdentity, MissingProviderSelection, MissingResponseMode, MissingContentSafetyPolicy]`), `AgentAggregateTests`, `AgentConfigurationValidationTests`, `AgentPartyIdentityTests` (its all-gates-fail test gains `MissingContentSafetyPolicy` last), `AgentProviderSelectionTests`, `AgentInspectionTests`, and the `AgentLifecycleE2ETests` journey (add a `ConfigureAgentContentSafetyPolicy` step before activation; update blocker/version expectations). A previously-passing "activates" test that now stops at `MissingContentSafetyPolicy` is the correct consequence of the new gate, not a test bug.
  - [x] **Contracts (`tests/Hexalith.Agents.Contracts.Tests`):** new event/command implement the expected EventStore marker interfaces; System.Text.Json round-trip for `AgentContentSafetyPolicyConfigured` (incl. the nested `AgentContentSafetyConfiguration`/`AgentContentSafetyPolicy` with its string lists and the optional mode overrides) and `ConfigureAgentContentSafetyPolicy`, and the extended `AgentStatusView`; `ContentSafetyFailureHandling`, `ContentSafetyAuditTreatment`, and the new `AgentActivationBlocker.MissingContentSafetyPolicy` serialize **by name** and unknown/absent input deserializes to the `Unknown`/sentinel fail-safe; assert the existing blocker ordinals are preserved and `MissingContentSafetyPolicy == 10`; assert the new event/value objects expose only id-reference/enum/version/safe-string members and no secret/credential/Party-PII member (extend the forbidden-token list usage from `AgentResponseModeApproverPolicyContractsTests`); the status view exposes the new `HasContentSafetyPolicy`/`ContentSafetyPolicyVersion`/`HasAutomaticContentSafetyOverride`/`HasConfirmationContentSafetyOverride` fields (assert each by name+type, mirroring `Status_view_exposes_safe_response_and_approver_fields_only`) and does **not** expose the policy lists/constraints/categories (assert no member name contains `Constraint`/`Categor`/`Policy`-list shapes); the Story 1.1 `ContractsSecretNonDisclosureTests` and contracts-boundary guards stay green and unweakened. Update `AgentContractsRoundTripTests` for the extended `AgentStatusView` constructor (+4 fields, `ActivationBlockers` still last).
  - [x] **Server (`tests/Hexalith.Agents.Server.Tests`):** `AgentContentSafetyPolicyOrchestratorTests` (authorize fail-closed when not admin; strips client-supplied reserved keys incl. `actor:agentsAdmin` and the verdict keys; dispatches `ConfigureAgentContentSafetyPolicy` with the right server-populated `actor:agentsAdmin` extension and the configuration payload) using a substituted `IAgentCommandDispatcher` (NSubstitute `5.3.0` already centralized). Structural/boundary guards (`ProjectReferenceDirectionTests`, `PublicContractPackageBoundaryTests`, `StructuralSeedConformanceTests`, `ModuleLayout`, `PackageVersionCentralizationTests`, `BuildContractConformanceTests`) stay green.
  - [x] xUnit v3 + Shouldly; PascalCase BDD-style names matching the surrounding tests; no raw `Assert.*`. Run from `Hexalith.Agents/`: `dotnet restore Hexalith.Agents.slnx`, `dotnet build Hexalith.Agents.slnx --configuration Release` (must be **0 warnings / 0 errors**, warnings-as-errors), then each touched test project individually with `dotnet test <project> --configuration Release`.

## Dev Notes

### Critical Guardrails

- This story is **Content Safety Policy configuration onto the existing `Agent` aggregate + the content-safety activation gate (the final Epic 1 readiness gate), ONLY**. Do NOT implement: **safety enforcement** — applying the policy to generated content so unsafe output cannot post or become an approvable proposal (FR-27 is **Epic 2 / Story 2.4**, with approver-override enforcement in **Story 3.5**); the FrontComposer setup UI / readiness badge rendering (1.8); audit-evidence query surfacing of the safety decision (FR-24, **Story 4.2**); launch-readiness metric/latency/cost gates (FR-28, **Epic 4**); the concrete safety-filter/content-policy provider and the exact category/filter taxonomy (deferred — PRD OQ-9); the live read-model binding; or any live command-dispatch / AppHost topology wiring. The aggregate makes **no dependency reads** in this story — content safety is self-contained Agent configuration, so it needs **no resolver port, no verdict evaluator, and no trusted envelope extension** (this is *simpler* than the 1.5 provider and 1.6 approver gates). [Source: epics.md#Epic-1; prd.md#4-10-content-safety-and-launch-readiness; ARCHITECTURE-SPINE.md#Deferred (Safety filters/content policy provider); prd.md#12-open-questions (OQ-9)]
- **Configuration-time vs enforcement-time split (the central scope line).** 1.7 *defines and stores* the Content Safety Policy (prompt constraints, blocked/restricted categories, failure handling, audit treatment, policy version, optional mode overrides) and *gates activation* on a policy being present and valid. Epic 2 *applies* the policy to generated content before any Conversation side effect (Story 2.4), and Epic 3 *enforces* the override path at approval time (Story 3.5). Store here; enforce there. [Source: prd.md#4-10 (FR-26 store, FR-27 enforce); epics.md#Story-1.7; #Story-2.4-generate-and-safety-check-agent-output; #Story-3.5]
- **The `Agent` aggregate owns the Content Safety Policy (AD-2).** Layer it onto the **existing** `Agent` aggregate (1.3–1.6) — extend it; do not create a new aggregate, and do not fold it onto `ProviderCatalog`/`AgentInteraction`. The interaction snapshot (Epic 2) will copy the `ContentSafetyPolicyVersion` at request time (AD-4), which is exactly why a policy change bumps both `ContentSafetyPolicyVersion` and `ConfigurationVersion`. [Source: ARCHITECTURE-SPINE.md#AD-2-Aggregate-Boundaries; #AD-4-Interaction-Snapshot]
- **Aggregates stay pure (AD-3) — and content safety is the purest gate yet.** The policy is entirely self-contained Agent state; there is no Tenants/Parties/Conversations/provider read to perform, so there is **no trusted `…:validation` envelope extension** for content safety. The activation gate reads `state.ContentSafety is not null` directly. Because an empty/invalid policy is rejected at configuration time, "policy present" ≡ "policy valid," and a direct-gateway `ActivateAgent` **cannot bypass the gate** (there is no verdict to omit/forge). The aggregate emits events only — no I/O, no `UtcNow`, no `Guid.NewGuid`. [Source: ARCHITECTURE-SPINE.md#AD-3-Pure-Aggregates-Side-Effects-Outside; #Consistency-Conventions (Mutation, Time)]
- **Fail closed on content-safety readiness (AD-12, AC2/AC4).** No active Content Safety Policy → activation is rejected with `MissingContentSafetyPolicy`; the rejection and status never treat a missing policy as permissive and never echo policy content. This completes the AC4 capstone: with this gate, the full Epic 1 readiness set (display name, instructions, party identity, provider/model, response mode, approver policy where applicable, content safety) must all be valid before `hexa` is `Active` and callable; any missing/stale/ambiguous/disabled/unavailable dependency blocks activation. [Source: ARCHITECTURE-SPINE.md#AD-12-Authorization-And-Dependency-Uncertainty; epics.md#Story-1.7 AC2/AC4; EXPERIENCE.md#uj-1 (climax: "hexa becomes active and callable only after every required gate is valid")]
- **Policy changes affect future Agent Calls only; nothing is rewritten (AC1, AD-4).** A changed policy emits a new append-only event and bumps the version(s); prior events are immutable. `AgentInteraction` (Epic 2) snapshots the content-safety policy version at request time, so in-flight/historical interactions are unaffected. Re-applying an equal configuration is a deterministic `NoOp` (AD-13). [Source: ARCHITECTURE-SPINE.md#AD-4; #AD-13-Idempotent-External-Effects; prd.md#4-10 (FR-26 "changes are auditable and affect future Agent Calls only"); epics.md#Story-1.7 AC1]
- **Both modes share the active policy unless a stricter mode-specific policy is configured (AC3).** The `ActivePolicy` is the default for both Automatic and Confirmation; optional `AutomaticModePolicy`/`ConfirmationModePolicy` are stricter overrides. The status view surfaces *which* modes carry an override (`HasAutomaticContentSafetyOverride`/`HasConfirmationContentSafetyOverride`) so the 1.8 setup status can show mode-specific differences **without exposing policy content** (AC2/AC3). Machine-proving that an override is genuinely stricter is deferred with the safety-filter provider (OQ-9); V1 records the override as the effective policy for that mode and treats the configurer as responsible for keeping it at least as restrictive. [Source: prd.md#4-10 (FR-26 mode-specific policy); epics.md#Story-1.7 AC3]
- **Authorization + tenant isolation fail closed before mutation/disclosure (AD-12, FR-19/20).** Reuse the transitional, server-populated `actor:agentsAdmin` extension gate exactly as 1.3–1.6 — client-supplied reserved extensions (`actor:agentsAdmin`, `provider:selectionValidation`, `approver:policyValidation`) are stripped at the entry point and never trusted. Unauthorized config → `AgentAdministrationDeniedRejection`. "Release operator" (AC1/AC2) is, in V1, folded under this single admin gate; the distinct release-operator role is introduced with the production authorization model / FR-28 launch-readiness work (Epic 4) — do not add a second transitional key here. Config changes are auditable (the durable event is the audit evidence — FR-24). [Source: prd.md#4-7 (FR-19/FR-20/FR-24); prd.md#4-10 (FR-26 release operator); ARCHITECTURE-SPINE.md#AD-12; 1-6-configure-response-mode-and-approver-policy.md#Critical-Guardrails]

### Design: Where Each Responsibility Lives (no AD-3 round-trip needed)

```
Admin/Release-operator/API → Server orchestration (Application/Agents) ── authorize actor (agentsAdmin)
   CONFIG PATH (store only — self-contained, NO dependency reads, NO verdict):
      AgentContentSafetyPolicyOrchestrator → dispatch ConfigureAgentContentSafetyPolicy(Configuration)
            envelope.Extensions (server-populated, client-stripped): actor:agentsAdmin = true
                  │
   pure AgentAggregate.Handle ────────────┘  structural validation + normalization only → emits
        AgentContentSafetyPolicyConfigured(Configuration, ContentSafetyPolicyVersion, ConfigurationVersion)

   ACTIVATION PATH (the content-safety gate is a PURE STATE CHECK — no resolver, no verdict):
      AgentActivationProviderRevalidation   (UNCHANGED — still re-resolves provider + approver only)
            └─ dispatch ActivateAgent
                  envelope.Extensions: actor:agentsAdmin, provider:selectionValidation, approver:policyValidation
                        │
   pure AgentAggregate.Handle(ActivateAgent) ─┘  ComputeActivationBlockers(... hasContentSafetyPolicy: state.ContentSafety is not null)
```

Why no trusted envelope extension (unlike 1.4 `party:linkValidation` / 1.5 `provider:selectionValidation` / 1.6 `approver:policyValidation`): those gates depend on *external* state (Parties / catalog / Tenants+Conversations) that the pure aggregate cannot read, so the server resolves them and feeds a trusted verdict the aggregate independently fails closed on. Content safety is *internal* Agent configuration — the aggregate already holds it in rehydrated state. There is nothing to resolve and nothing to spoof; the gate reads `state.ContentSafety is not null` directly. This makes the content-safety gate strictly *stronger* than a verdict gate (it can never be bypassed by omitting a verdict on a direct command). [Source: ARCHITECTURE-SPINE.md#AD-3; #AD-12; 1-6-configure-response-mode-and-approver-policy.md#Design-Where-Each-Responsibility-Lives]

### Current Code State To Preserve

Read these completely before editing — they are the exact patterns to extend (do not reshape 1.3–1.6 events or contracts):

- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentAggregate.cs` — `[EventStoreDomain("agent")]`, static `Handle(command, AgentState?, CommandEnvelope) → DomainResult`; the guard cascade (`IsAgentAdmin`/`Denied`/not-found/`Invalid`); the `ValidateAndNormalizeApproverPolicy` helper is the exact template for `ValidateAndNormalizeContentSafety`; `Handle(ConfigureAgentApproverPolicy)` is the template for the new config handler; `Handle(ActivateAgent)` calls `ComputeActivationBlockers(...)` with the gate inputs — add `hasContentSafetyPolicy`. **Content safety needs NO new extension-key const and NO new `Read…Validation` helper** (no verdict).
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentState.cs` — replay state; `Apply(success)` mutates under `if (!IsCreated) return;`, `Apply(rejection)` is a no-op via `MarkReplayOnlyEventHandled()`; `ResponseMode`/`ApproverPolicySources`/`ApproverPolicyVersion` are the field template. Add `ContentSafety` + `ContentSafetyPolicyVersion` + one `Apply` overload.
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentConfigurationPolicy.cs` — `ComputeActivationBlockers(displayName, instructions, hasPartyIdentity, hasProviderSelection, selectedProviderReady, responseMode, hasApproverPolicy, approverPolicyResolved)`; centralizes the gate so the read path and the activation path stay in lock-step. Append `hasContentSafetyPolicy` + the `MissingContentSafetyPolicy` blocker last.
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentInspection.cs` — pure read → `AgentStatusView`; `GetStatus` fails closed (`NotAuthorized`/`AgentNotFound`); `ToView` builds the view and calls `ComputeActivationBlockers` with `selectedProviderReady: true`/`approverPolicyResolved: true` (the purity boundary comment). Add the four new view fields + the `hasContentSafetyPolicy: state.ContentSafety is not null` input (note: content safety is surfaced *live/accurate* here — no trust assumption — because it is internal state).
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentActivationBlocker.cs` (`Unknown=0 … ApproverPolicyUnresolvable=9`) and `AgentStatusView.cs` (trailing `IReadOnlyList<AgentActivationBlocker> ActivationBlockers`) — the exact enum/record shapes to extend additively (preserve ordinals; append fields, keep `ActivationBlockers` last).
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/{ApproverPolicyBasisDisclosure,ApproverPolicyValidationStatus}.cs` — the `[JsonStringEnumConverter]` + `Unknown = 0` sentinel enum template to mirror for `ContentSafetyFailureHandling`/`ContentSafetyAuditTreatment`. `AgentApproverPolicy.cs`/`ApproverPolicySource.cs` are the value-object template for `AgentContentSafetyConfiguration`/`AgentContentSafetyPolicy`.
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/Commands/ConfigureAgentApproverPolicy.cs`, `Events/AgentApproverPolicyConfigured.cs` — bare-record + `IEventPayload` marker style, no wall-clock fields; the value-object-carrying command/event template to mirror.
- `Hexalith.Agents/src/Hexalith.Agents.Server/{Program.cs, Application/Agents/{AgentResponseModeOrchestrator,AgentResponseModeRequest}.cs}` — the host scans the two marker assemblies so the new aggregate `Handle` auto-registers (no wiring). `AgentResponseModeOrchestrator` (a config orchestration with **no dependency verdict**) is the exact template for `AgentContentSafetyPolicyOrchestrator`; `AgentActivationProviderRevalidation` is **untouched** by this story.
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentTestData.cs` — `Envelope<T>(...)`, `ActivateEnvelope(...)`, `StateWith*` builders (esp. `StateWithSelectedProvider`/`StateConfirmationReady` — the "readiness-cleared" states to extend with content safety), `ApplyAll` dispatch switch, `ProcessAndApplyAsync`. Extend with content-safety constants/helpers + the new `ApplyAll` case.

What must be preserved: `.slnx` only, `net10.0`, C# 14, nullable, implicit usings, warnings-as-errors, Central Package Management (no inline versions), provider-SDK-free + secret-value-free + Party-PII-free public contracts, pure replay-safe aggregates, and the **no-`UtcNow`-in-aggregates** convention (occurrence time from EventStore metadata; actor from `envelope.UserId`). [Source: ARCHITECTURE-SPINE.md#Stack; #Consistency-Conventions; 1-6-configure-response-mode-and-approver-policy.md#Current-Code-State-To-Preserve]

### Content Safety Policy Field Mapping (AC1)

| FR-26 / AC1 field | Contract member | Type / shape | Notes |
|---|---|---|---|
| prompt constraints | `AgentContentSafetyPolicy.PromptConstraints` | `IReadOnlyList<string>` | safe governance descriptors; kept off status/logs (AD-14); taxonomy deferred (OQ-9) |
| blocked output categories | `AgentContentSafetyPolicy.BlockedOutputCategories` | `IReadOnlyList<string>` | safe category labels; kept off status/logs |
| restricted output categories | `AgentContentSafetyPolicy.RestrictedOutputCategories` | `IReadOnlyList<string>` | safe category labels; kept off status/logs |
| safety failure handling | `AgentContentSafetyPolicy.FailureHandling` | `ContentSafetyFailureHandling` enum | `BlockAndAudit` / `BlockWithAuditableOverride`; `Unknown` rejected; enforcement Epic 2/3 |
| audit treatment | `AgentContentSafetyPolicy.AuditTreatment` | `ContentSafetyAuditTreatment` enum | `MetadataOnly` / `RedactedExcerpt`; `Unknown` rejected; enforcement Epic 2/4 |
| policy version | aggregate-assigned `ContentSafetyPolicyVersion` | `int` on event/state/view | monotonic; bumped on each accepted change; never caller-supplied |
| mode-specific stricter policy (AC3) | `AgentContentSafetyConfiguration.{AutomaticModePolicy,ConfirmationModePolicy}` | `AgentContentSafetyPolicy?` | optional override per mode; null = use active; surfaced as the two status booleans |

[Source: prd.md#3-glossary (Content Safety Policy); prd.md#4-10 (FR-26); epics.md#Story-1.7 AC1/AC3]

### Readiness / UX Context (AC2, AC3, AC4) — contracts only; no UI in this story

- The `agent-readiness-badge` "combines Agent lifecycle, Party identity, provider/model readiness, instructions validity, response mode, and approver policy completeness into a readable readiness indicator … Use `status-success` only when all required readiness gates pass" and "must explain blockers, not hide them." Content safety is a required gate of that composite — this story contributes the `MissingContentSafetyPolicy` blocker input and the `HasContentSafetyPolicy`/`ContentSafetyPolicyVersion`/`HasAutomaticContentSafetyOverride`/`HasConfirmationContentSafetyOverride` status-view fields the 1.8 badge/overview will consume (the EXPERIENCE badge spec's gate list omits content safety, a minor doc gap the badge must still honor per FR-26/27). [Source: DESIGN.md#agent-readiness-badge; EXPERIENCE.md#agent-readiness]
- A missing required configuration maps to the canonical readiness vocabulary `invalid configuration` ("Required Agent fields, instructions, response mode, or policy missing"); blocked/unavailable dependency uses `status-severe`. Keep this story's contracts as enum blockers + safe booleans/version (no prose, no policy content) so 1.8 maps them to **whole localizable strings with named placeholders** — never runtime-assembled sentence fragments (UX-DR14), and never the policy content itself (AC2). The `agent-config-form` renders activation blockers inline; activation is a distinct action after validity is visible. [Source: DESIGN.md#agent-config-form; DESIGN.md#colors (status-severe); EXPERIENCE.md#agent-readiness; DESIGN.md#localization (UX-DR14)]
- UJ-1 step 8: "She reviews readiness blockers and activates `hexa`"; climax: "`hexa` becomes active and callable only after every required gate is valid." This story is the gate that makes that climax true for content safety. UI is **Story 1.8** — this story ships only the contracts those surfaces consume. [Source: EXPERIENCE.md#uj-1---nora-configures-hexa-for-a-tenant-launch]

### Sensitive-Data Handling (AD-9 / AD-14 / FR-7, FR-26, FR-27)

- `ContentSafetyFailureHandling`, `ContentSafetyAuditTreatment`, the `ContentSafetyPolicyVersion`, and the `HasContentSafetyPolicy`/`HasAutomaticContentSafetyOverride`/`HasConfirmationContentSafetyOverride` booleans are **safe** — store and carry them freely on commands/events/state/status.
- The **policy content** — `PromptConstraints`, `BlockedOutputCategories`, `RestrictedOutputCategories` — is policy/governance content that AC2 forbids exposing in status ("identifies Content Safety Policy as a blocker without exposing unsafe policy content"). It lives on the durable event + state + the configuration read path (`GetAgentConfigurationQuery`, deferred read-model), and is **never** placed on the compact `AgentStatusView`, on any rejection (incl. activation-blocked and administration-denied), or in logs/telemetry/audit summaries (AD-14). Treat it exactly like the Agent Instructions text: durable source of truth, kept off the status surface; adopt EventStore payload-protection/redaction conventions before production use if the policy text is deemed sensitive (the event keeps plaintext for local/dev only, inventing no bespoke encryption here).
- No Party display name / contact / personal-data object, no tenant membership PII, no provider secret/SDK type, and no raw conversation content may enter Agents events, state, status, logs, telemetry, or audit summaries (AD-7, AD-9, AD-14). The Story 1.1 secret-non-disclosure guard (forbidden member tokens `Secret`/`ApiKey`/`Credential`/`Password`/`ConnectionString`) and the contracts-test PII tokens still apply — none are needed here; keep new member names clear of them and do not weaken the guards. [Source: ARCHITECTURE-SPINE.md#AD-14-Sensitive-Content-And-Secret-Safety; #AD-7; prd.md#4-10 (FR-27); epics.md#Story-1.7 AC2; 1-6-configure-response-mode-and-approver-policy.md#Sensitive-Data-Handling]

### Idempotency (AD-13)

- Re-applying an equal Content Safety configuration via `ConfigureAgentContentSafetyPolicy` is a deterministic `NoOp()` — no duplicate event, no version bump. Equality is **by value**: the active policy and both mode overrides must match (sequence-equal `PromptConstraints`/`BlockedOutputCategories`/`RestrictedOutputCategories` lists + equal `FailureHandling`/`AuditTreatment` enums + matching null/non-null overrides). Because record value-equality does not deep-compare `IReadOnlyList<string>` members by element, compare the lists explicitly (mirror the `SequenceEqual` idempotency check in `Handle(ConfigureAgentApproverPolicy)`).
- A genuine policy change emits exactly one new event and bumps both `ContentSafetyPolicyVersion` and `ConfigurationVersion` by one. [Source: ARCHITECTURE-SPINE.md#AD-13-Idempotent-External-Effects; 1-6-configure-response-mode-and-approver-policy.md (approver SequenceEqual idempotency)]

### Latest Technical Information

- **No new references or NuGet packages this story.** Content-safety configuration is self-contained Agent state — no Parties/Tenants/Conversations/provider read, no resolver, no verdict, and no activation-revalidation change. The single thin config orchestration dispatches through the already-deferred `IAgentCommandDispatcher` (`DeferredAgentCommandDispatcher`), mirroring 1.2/1.4/1.5/1.6. NSubstitute `5.3.0` is already centralized for the orchestration unit test. Do NOT add Agent Framework, any provider/safety-filter SDK, Dapr-runtime, Tenants/Conversations clients, or UI packages. [Source: ARCHITECTURE-SPINE.md#Stack; Hexalith.Agents/Directory.Packages.props; Program.cs]
- Stack baseline unchanged: .NET `10.0.300`–`10.0.301`, `net10.0`, `.slnx`, Central Package Management, xUnit v3 `3.2.2`, Shouldly `4.3.0`, NSubstitute `5.3.0`, warnings-as-errors. The **safety-filter/content-policy provider** and the **exact category/filter/override taxonomy** are explicitly deferred (ARCHITECTURE-SPINE "Deferred"; PRD OQ-9) — model the policy *structure* with safe string lists + governance enums and do not couple to any provider taxonomy. **Launch-readiness metric/latency/cost gates (FR-28)** and **safety enforcement at generation/approval time (FR-27)** are out of scope here. [Source: ARCHITECTURE-SPINE.md#Stack; #Deferred; prd.md#12-open-questions (OQ-9); prd.md#4-10 (FR-27, FR-28)]

### Testing Requirements

- Aggregate (content safety config): configure success (records active policy + version, bumps `ContentSafetyPolicyVersion` + `ConfigurationVersion`, lifecycle unchanged) / configure-with-mode-override success / structural rejects → `InvalidAgentConfigurationRejection` (null config, null active policy, `Unknown` failure handling, `Unknown` audit treatment, empty policy with no constraint/category, invalid mode override) / list normalization (trim/dedupe blanks) / idempotent identical `NoOp` / changed policy → new event + bumped policy version + prior preserved (future-only) / not-found / unauthorized / replay.
- Activation gate: blocked-by-`MissingContentSafetyPolicy` (Automatic + Confirmation, otherwise ready); fully-configured Automatic activatable; fully-configured Confirmation activatable; the gate is a pure state check (no verdict can bypass it — `MissingContentSafetyPolicy` appears regardless of/without any envelope verdict); `MissingContentSafetyPolicy` appended **last** in the documented blocker order (fresh draft → `[MissingPartyIdentity, MissingProviderSelection, MissingResponseMode, MissingContentSafetyPolicy]`). **Plus** the prior-activation-test updates (1.3–1.6 + E2E) to configure a content-safety policy before activating and to append the new blocker where a state lacks one.
- Contracts: marker interface; JSON round-trip for the new event + nested `AgentContentSafetyConfiguration`/`AgentContentSafetyPolicy` (string lists + optional overrides) + extended `AgentStatusView`; the two new enums + the new blocker serialize by name; unknown/absent → sentinel; existing blocker ordinals preserved and `MissingContentSafetyPolicy == 10`; new members are id-reference/enum/version/safe-string only (no secret/PII member); status view carries the booleans/version but **not** the policy lists; secret/PII/boundary guards green.
- Server: `AgentContentSafetyPolicyOrchestrator` authorizes (fail-closed) + strips reserved keys + dispatches `ConfigureAgentContentSafetyPolicy` with server-populated `actor:agentsAdmin`; structural/boundary guards green.
- Build/test commands (run from `Hexalith.Agents/`):
  - `dotnet restore Hexalith.Agents.slnx`
  - `dotnet build Hexalith.Agents.slnx --configuration Release` (0 warnings / 0 errors, warnings-as-errors)
  - `dotnet test tests/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj --configuration Release`
  - `dotnet test tests/Hexalith.Agents.Contracts.Tests/Hexalith.Agents.Contracts.Tests.csproj --configuration Release`
  - `dotnet test tests/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj --configuration Release`

### Project Structure Notes

- New/changed code:
  - `Hexalith.Agents.Contracts/Agent/`: `ContentSafetyFailureHandling.cs`; `ContentSafetyAuditTreatment.cs`; `AgentContentSafetyPolicy.cs`; `AgentContentSafetyConfiguration.cs`; `Commands/ConfigureAgentContentSafetyPolicy.cs`; `Events/AgentContentSafetyPolicyConfigured.cs`; edits to `AgentActivationBlocker.cs` (+`MissingContentSafetyPolicy = 10`) and `AgentStatusView.cs` (+`HasContentSafetyPolicy`, +`ContentSafetyPolicyVersion`, +`HasAutomaticContentSafetyOverride`, +`HasConfirmationContentSafetyOverride`).
  - `Hexalith.Agents/Agent/`: edits to `AgentState.cs` (+2 fields, +1 `Apply`), `AgentAggregate.cs` (+1 config handler, +`ValidateAndNormalizeContentSafety`/`ValidateAndNormalizePolicy` helpers, +content-safety input in `Handle(ActivateAgent)`), `AgentConfigurationPolicy.cs` (+1 param/blocker), `AgentInspection.cs` (+4 view fields + gate input).
  - `Hexalith.Agents.Server/`: `Application/Agents/{AgentContentSafetyPolicyOrchestrator,AgentContentSafetyPolicyRequest}.cs`; edit to `Program.cs` (register the orchestration). **No** new port and **no** edit to `AgentActivationProviderRevalidation.cs`/`AgentActivationRevalidationRequest.cs` (content safety needs no resolver/verdict).
  - Tests across `Hexalith.Agents.Tests` (content-safety config + activation-gate + updated prior activation tests), `Hexalith.Agents.Contracts.Tests`, `Hexalith.Agents.Server.Tests`.
- Discovery loaded: root `epics.md` (Epic 1, Story 1.7 + cross-stories 1.6/1.8/2.4/3.5/4.2 + UX badge/config-form/colors rules), PRD (FR-26 store + FR-27 enforce + NFR-7 + FR-24 audit + FR-28 launch readiness + non-goals + OQ-9 deferred taxonomy), architecture spine (AD-2/AD-3/AD-4/AD-12/AD-13/AD-14/AD-17 + Stack + Consistency Conventions + Deferred "Safety filters/content policy provider"), UX DESIGN/EXPERIENCE (agent-readiness-badge, agent-config-form, canonical readiness states, colors, localization UX-DR14, UJ-1), the implementation-readiness report (FR-26/FR-27 coverage; safety-policy categories an explicit downstream blocker), and the as-built Story 1.1–1.6 Agent module code (aggregate/state/policy/inspection/contracts + Server orchestrations/ports + test fixtures). No root `project-context.md` exists for `agents`; sibling-module `project-context.md` files supply carry-forward rules (aggregate purity, no-`UtcNow`-in-aggregates, FrontComposer/Fluent inherited UI, deferred read-path/dispatch bindings).

### References

- [Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-1.7-Configure-Content-Safety-Policy-And-Activation-Gate]
- [Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-1.6-Configure-Response-Mode-And-Approver-Policy]
- [Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-1.8-Admin-Setup-UI-And-Readiness-Overview]
- [Source: _bmad-output/initiative-agents/archive-v6/epics.md#Story-2.4-Generate-And-Safety-Check-Agent-Output]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#3-glossary (Content Safety Policy)]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#4-10-content-safety-and-launch-readiness (FR-26, FR-27, FR-28, NFR-7)]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#4-9-audit-evidence-and-operational-visibility (FR-24)]
- [Source: _bmad-output/initiative-agents/prd-agents-2026-06-23/prd-agents-2026-06-23.md#12-open-questions-and-deferred-decisions (OQ-9)]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-2-Aggregate-Boundaries]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-3-Pure-Aggregates-Side-Effects-Outside]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-4-Interaction-Snapshot]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-12-Authorization-And-Dependency-Uncertainty]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-13-Idempotent-External-Effects]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-14-Sensitive-Content-And-Secret-Safety]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#AD-17-Contract-And-Test-Gates]
- [Source: _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#Deferred (Safety filters/content policy provider)]
- [Source: _bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md#agent-readiness-badge]
- [Source: _bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md#agent-config-form]
- [Source: _bmad-output/initiative-agents/ux-agents-2026-06-23/EXPERIENCE.md#uj-1---nora-configures-hexa-for-a-tenant-launch]
- [Source: _bmad-output/initiative-agents/tickets/epic-tenant-agent-setup-and-governance/tickets/story-configure-response-mode-and-approver-policy-plan.md#Design-Where-Each-Responsibility-Lives]
- [Source: _bmad-output/initiative-agents/tickets/epic-tenant-agent-setup-and-governance/tickets/story-select-provider-and-model-for-hexa-plan.md#Current-Code-State-To-Preserve]
- [Source: Hexalith.Agents/src/Hexalith.Agents/Agent/AgentAggregate.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents/Agent/AgentState.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents/Agent/AgentConfigurationPolicy.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents/Agent/AgentInspection.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentActivationBlocker.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentStatusView.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentApproverPolicy.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/Commands/ConfigureAgentApproverPolicy.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/Events/AgentApproverPolicyConfigured.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Application/Agents/AgentResponseModeOrchestrator.cs]
- [Source: Hexalith.Agents/src/Hexalith.Agents.Server/Program.cs]

## Dev Agent Record

### Agent Model Used

Claude Opus 4.8 (1M context) — `claude-opus-4-8[1m]`

### Debug Log References

- `dotnet restore Hexalith.Agents.slnx` → up to date.
- `dotnet build Hexalith.Agents.slnx --configuration Release` → **0 Warning(s) / 0 Error(s)** (warnings-as-errors).
- `dotnet test tests/Hexalith.Agents.Tests` → **262 passed**, 0 failed (after extending the readiness-cleared helpers + the prior activation tests for the new gate, and the QA gap-fill cases).
- `dotnet test tests/Hexalith.Agents.Contracts.Tests` → **81 passed**, 0 failed.
- `dotnet test tests/Hexalith.Agents.Server.Tests` → **93 passed**, 0 failed.
- Intermediate red→green: three pre-existing activation journeys (`AgentAggregateTests.ProcessAsync_create_activate_disable…`, `AgentPartyIdentityTests.Activation_is_blocked_by_missing_party_identity…`, `…ProcessAndApply_link_then_activate_then_replace…`) failed first as the correct consequence of the new gate, then went green once a `ConfigureAgentContentSafetyPolicy` step (or a recorded policy in the fixture) was added before activation.

### Completion Notes List

- **Scope held exactly to Story 1.7:** Content Safety Policy *configuration* onto the existing `Agent` aggregate + the content-safety *activation gate* (the final Epic 1 readiness gate). No safety enforcement (FR-27 → Epic 2/3), no setup UI/readiness-badge rendering (1.8), no audit-query surfacing (4.2), no concrete safety-filter provider / category taxonomy (deferred, OQ-9), and no live dispatch/read-model/AppHost wiring.
- **Purest gate yet (AD-3):** the aggregate makes no dependency reads — content safety is self-contained Agent state. No resolver port, no verdict evaluator, and no trusted envelope extension were added; the activation gate is a pure `state.ContentSafety is not null` check, so a direct-gateway `ActivateAgent` cannot bypass it (no verdict to omit/forge). `AgentActivationProviderRevalidation` is untouched.
- **Validation/normalization (AC1):** `ValidateAndNormalizeContentSafety` requires a non-null config + active policy; `ValidateAndNormalizePolicy` rejects `Unknown` failure-handling/audit-treatment sentinels, trims + blank-drops + ordinally de-duplicates each descriptor/category list (explicit trim because `NormalizeOptionalText` does not trim), and requires ≥1 constraint or category so an empty policy can never satisfy the gate. Each configured mode override must itself be a valid policy. Reasons are safe classifications — never echo configured content (AD-14).
- **Idempotency (AD-13):** a re-asserted equal configuration is a `NoOp` via an explicit by-value compare (`SequenceEqual` on the string lists + equal enums + matching null/non-null overrides), since record equality does not deep-compare the list members. A genuine change bumps both `ContentSafetyPolicyVersion` (AC1) and `ConfigurationVersion` (AD-4), future-only.
- **Sensitive-content (AC2; AD-14):** policy content (prompt constraints, blocked/restricted categories) lives only on the durable event + state; the compact `AgentStatusView` exposes only `HasContentSafetyPolicy`, `ContentSafetyPolicyVersion`, and the two mode-override booleans (AC3) — never the lists. The Story 1.1 secret/PII guards stay green and unweakened.
- **Activation gate ordering (AC4 capstone):** `MissingContentSafetyPolicy = 10` is appended last (existing ordinals preserved); deterministic order is now display name → instructions → party identity → provider selection → provider unavailable → response mode → approver policy missing → approver policy unresolvable → content safety policy missing.
- **Regression updates (as 1.5/1.6 did):** `StateWithSelectedProvider` and `StateConfirmationReady` now also record a content-safety policy (each terminal `ConfigurationVersion` +1, `ContentSafetyPolicyVersion = 1`); exact-blocker-list assertions for policy-less states gained `MissingContentSafetyPolicy` last; the E2E journeys (`AgentLifecycleE2ETests`) gained a `ConfigureAgentContentSafetyPolicy` step and shifted `ConfigurationVersion` assertions (disable journey 4→5, replay journey 5→6).
- **Authorization:** the "release operator" actor (AC1/AC2) is, in V1, folded under the same transitional, server-populated `actor:agentsAdmin` gate every other config command uses; the distinct release-operator role is documented as Epic 4 work. No second transitional extension key was introduced.

### Change Log

| Date | Change |
|---|---|
| 2026-06-24 | Implemented Story 1.7 — Content Safety Policy configuration + the final Epic 1 content-safety activation gate. Added contracts (`ContentSafetyFailureHandling`, `ContentSafetyAuditTreatment`, `AgentContentSafetyPolicy`, `AgentContentSafetyConfiguration`, `ConfigureAgentContentSafetyPolicy`, `AgentContentSafetyPolicyConfigured`; extended `AgentActivationBlocker` (+`MissingContentSafetyPolicy=10`) and `AgentStatusView` (+4 safe fields)); extended `AgentState`, `AgentAggregate` (handler + validation/normalization + activation gate), `AgentConfigurationPolicy`, `AgentInspection`; added the `AgentContentSafetyPolicyOrchestrator` (+request/outcome) and registered it. Added domain/contracts/server tests and updated prior activation tests + fixtures. Build 0/0; tests 262 + 81 + 93 passing. Status → review. |
| 2026-06-24 | Senior Developer Review (AI) — adversarial review of Story 1.7. Build re-verified 0W/0E; all tests re-run green (262 + 81 + 93). AC1–AC4 confirmed implemented; fail-closed/AD-14 non-disclosure, no-verdict-bypass, idempotency, normalization, and regression-test integrity all verified. Corrected stale Debug Log test counts and File List. Outcome: **Approved**. Status → done. |

### File List

**Added (production):**
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/ContentSafetyFailureHandling.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/ContentSafetyAuditTreatment.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentContentSafetyPolicy.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentContentSafetyConfiguration.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/Commands/ConfigureAgentContentSafetyPolicy.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/Events/AgentContentSafetyPolicyConfigured.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Server/Application/Agents/AgentContentSafetyPolicyOrchestrator.cs`
- `Hexalith.Agents/src/Hexalith.Agents.Server/Application/Agents/AgentContentSafetyPolicyRequest.cs`

**Modified (production):**
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentActivationBlocker.cs` (+`MissingContentSafetyPolicy = 10`)
- `Hexalith.Agents/src/Hexalith.Agents.Contracts/Agent/AgentStatusView.cs` (+4 safe content-safety fields, `ActivationBlockers` still last)
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentState.cs` (+`ContentSafety`/`ContentSafetyPolicyVersion` fields, +`Apply`)
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentAggregate.cs` (+`Handle(ConfigureAgentContentSafetyPolicy)`, +validation/normalization/equality helpers, +content-safety input to `Handle(ActivateAgent)`)
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentConfigurationPolicy.cs` (+`hasContentSafetyPolicy` param + `MissingContentSafetyPolicy` blocker, appended last)
- `Hexalith.Agents/src/Hexalith.Agents/Agent/AgentInspection.cs` (+4 view fields + gate input)
- `Hexalith.Agents/src/Hexalith.Agents.Server/Program.cs` (register `AgentContentSafetyPolicyOrchestrator` — Story 1.7 block)

**Added (tests):**
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentContentSafetyPolicyTests.cs`
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentContentSafetyActivationTests.cs`
- `Hexalith.Agents/tests/Hexalith.Agents.Contracts.Tests/AgentContentSafetyPolicyContractsTests.cs`
- `Hexalith.Agents/tests/Hexalith.Agents.Server.Tests/AgentContentSafetyPolicyOrchestratorTests.cs`

**Modified (tests):**
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentTestData.cs` (sample policy/config + `StateWithContentSafety`; extended `StateWithSelectedProvider`/`StateConfirmationReady`; +`ApplyAll` case)
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentResponseApproverActivationTests.cs` (blocker-list updates)
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentPartyIdentityTests.cs` (blocker-list updates + journey content-safety step)
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentProviderSelectionTests.cs` (blocker-list update)
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentAggregateTests.cs` (journey content-safety step)
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentInspectionTests.cs` (content-safety view-field assertions)
- `Hexalith.Agents/tests/Hexalith.Agents.Tests/AgentLifecycleE2ETests.cs` (content-safety step + blocker-list + version-delta updates)
- `Hexalith.Agents/tests/Hexalith.Agents.Contracts.Tests/AgentContractsRoundTripTests.cs` (extended `AgentStatusView` constructor + assertions)

**Added (test documentation):**
- `_bmad-output/implementation-artifacts/tests/1-7-test-summary.md` (generated test summary)

## Senior Developer Review (AI)

**Reviewer:** Administrator · **Date:** 2026-06-24 · **Outcome:** ✅ Approved (status → done)

Adversarial review of the implementation against story claims and the live codebase.

**Verification performed**
- `dotnet build Hexalith.Agents.slnx --configuration Release` → **0 Warning(s) / 0 Error(s)** (warnings-as-errors).
- `dotnet test` (all three projects, `--no-build`) → **262 + 81 + 93 passed**, 0 failed.
- Git File List cross-checked against `git status` — all production/test changes accounted for.

**Acceptance Criteria**
- **AC1 (record fields + version, auditable, future-only):** ✅ `AgentContentSafetyPolicy` records prompt constraints + blocked/restricted categories + failure-handling + audit-treatment; `AgentContentSafetyPolicyConfigured` is the append-only audit evidence; `ContentSafetyPolicyVersion` is aggregate-assigned/monotonic; changed policy emits a new event and never rewrites priors.
- **AC2 (fail-closed, no content exposure):** ✅ `MissingContentSafetyPolicy` blocks activation when `state.ContentSafety is null`; status view exposes only presence/version/override booleans; the rejection-reason test proves no configured content is echoed; the assembly-wide `ContractsSecretNonDisclosureTests` auto-covers the new types and stays green.
- **AC3 (shared active policy + visible mode overrides):** ✅ `ActivePolicy` default with optional stricter `Automatic/ConfirmationModePolicy`; `HasAutomatic/ConfirmationContentSafetyOverride` surface which mode overrides without content.
- **AC4 (full activation gate complete):** ✅ Deterministic blocker order ends with content safety; the gate is a pure state check no envelope verdict can bypass; a fully-configured agent activates.

**Code quality / security**
- Aggregate stays pure (no I/O, time, randomness); content safety needs no resolver/verdict — strictly stronger than a verdict gate (cannot be omitted on a direct-gateway command).
- Validation/normalization rejects `Unknown` sentinels, trims/blank-drops/ordinally de-duplicates lists, and requires ≥1 constraint/category; normalization precedes the by-value idempotency compare (`SequenceEqual` + ordinal), tested.
- Server orchestrator mirrors `AgentResponseModeOrchestrator`: fail-closed authorize, strips reserved keys (incl. forged `actor:agentsAdmin` and smuggled verdict keys), repopulates only trusted admin — covered by tests.

**Findings (all LOW, fixed in this review)**
1. Debug Log test counts were stale (256/80 → corrected to 262/81; server 93 unchanged). The extra cases are the "QA gap-fill" tests added after the log entry.
2. The generated `../../../../implementation-artifacts/tests/1-7-test-summary.md` artifact was missing from the File List — now listed.

No Critical/High/Medium issues found; the regression-test updates were verified to strengthen (exact blocker-list assertions in documented order), not weaken, prior coverage.

## v7 requirement trace

- R8 (FR-26) — Configure Content Safety And Prompt Policy; see the imported criteria and governing epic.

## v6 epic acceptance and dependencies

As an Agent Administrator or release operator,
I want to configure the active Content Safety and prompt policy for `hexa`,
So that production or production-like enablement cannot proceed without explicit safety rules.

**Acceptance Criteria:**

**Given** `hexa` has identity, Provider/model, response mode, and policy configuration
**When** an authorized administrator or release operator defines Content Safety Policy
**Then** the policy records prompt constraints, blocked or restricted output categories, safety failure handling, audit treatment, and policy version
**And** changes are auditable and affect only future Agent Calls.

**Given** no active Content Safety Policy exists
**When** an administrator attempts to activate `hexa` for production or production-like launch validation
**Then** activation is rejected
**And** status identifies Content Safety Policy as a blocker without exposing unsafe policy content.

**Given** both Automatic Response Mode and Confirmation Response Mode are available
**When** Content Safety Policy is evaluated during setup
**Then** both modes use the same active policy unless a stricter mode-specific policy is configured
**And** mode-specific differences are visible in safe setup status.

**Given** Agent readiness is evaluated
**When** identity, Provider/model, response mode, approver policy where applicable, lifecycle, and Content Safety Policy are all valid
**Then** `hexa` can be marked active and callable in setup readiness
**And** any missing, stale, ambiguous, disabled, or unavailable dependency blocks activation.
