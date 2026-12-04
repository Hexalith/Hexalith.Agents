---
title: '5.2 Normalize Live Setup Idempotency and Enum Contracts'
type: "bugfix"
created: '2026-09-22'
status: "done"
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: '13857fd86e9fda7e2ba0f4017aadb042750e4284'
context:
  - '_bmad-output/initiative-agents/archive-v6/epic-5-context.md'
  - '_bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md'
  - 'references/Hexalith.AI.Tools/hexalith-llm-instructions.md'
  - 'references/Hexalith.AI.Tools/hexalith-state-instructions.md'
ticket: 2
baseline_revision: "13857fd86e9fda7e2ba0f4017aadb042750e4284"
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** A retried live setup command can conflict when its JSON spelling changes but its declared meaning does not, and shipped enum contracts still depend on implicit ordinals or a converter that cannot read every valid numeric token.

**Approach:** Hash setup idempotency from the declared command semantics. Fail closed when an in-flight key's stored canonical bytes differ. Pin the current ordinal of every shipped setup enum, and make the tolerant converter return `Unknown` for numeric tokens it cannot represent.

**Decisions:** Do not renumber any shipped enum value. Activation identity stays target, semantic payload, administrator authorization, and expected configuration version; provider and approver verdicts stay out. A whitespace-padded app id and a second `AddAgentsEventStore` registration stay out of scope.

## Boundaries & Constraints

**Always:** Keep admission in the EventStore gateway. Authorize before mutation. Preserve `Unknown = 0`, name-based writes, and numeric legacy reads. A changed canonical form for an already-admitted key conflicts and must not append a second event.

**Never:** Do not add an Agents retry store, AppHost, or dynamic plugin load. Do not change Party identity, ProvisionHexa, or Story 5.6 host composition. Do not change CI, release workflows, Dependabot, or the Builds gitlink in this slice. Do not trim app ids or reject a second gateway registration.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Equivalent setup JSON | Same key, target, authorization, and version; payload differs only by JSON spelling or key order | One admission and one replay | A semantic payload change conflicts |
| In-flight key | Stored canonical bytes came from the previous encoder | Retry conflicts | Never double-apply |
| Non-agent domain | Setup adapter receives another domain | No intent is created | Typed argument failure |
| Activation-only key | Create, disable, or response-mode command carries a provider verdict or expected version | Policy rejects the key | No admission |
| Mixed Dapr identity | Caller claim contains the allow-listed app id and another app id | Policy rejects the caller | Fail closed |
| Wide enum token | Valid `long` or `ulong` ordinal outside `Int32` | Read degrades to `Unknown` | No throw and no truncated value |
| Domain host | Host composition is built without gateway registration | Setup adapters are absent | A source-text scan is not the proof |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs` — `CreateIntent` still hashes `command.Payload`. `RetentionTier` is `Mutation`. Reuse `CanonicalIdempotencyIntentEncoder` for syntax canonicalization only.
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteEffect.cs`, `Operations/AgentOperationStatus.cs`, `Operations/AgentOperationErrorCode.cs` — `Unknown = 0`; later members are implicit. `AgentSetupTruthState` already pins its ordinals.
- `src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs` — numeric reads use `TryGetInt32` only. Tests live in `test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs`.
- `src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs` and `test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs` — theories miss `"false"`, `"0"`, create/disable/response-mode activation keys, a mixed app-id claim, and a non-agent domain on the adapter.
- `test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs` — `ServerHostShouldDelegateTheStatusReaderFallbackToSetupComposition` only scans `Program.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs` -- hash the declared command semantics, and test non-agent domain, retention tier, and canonical bytes through the existing gateway HTTP path -- equivalent spelling replays and a stored-byte mismatch conflicts.
- [x] `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteEffect.cs`, `src/Hexalith.Agents.Contracts/Operations/AgentOperationStatus.cs`, `src/Hexalith.Agents.Contracts/Operations/AgentOperationErrorCode.cs`, `src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs` -- pin current ordinals and degrade unrepresentable numeric tokens to `Unknown` -- shipped values stay stable.
- [x] `test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs` -- extend the accept, claims, and identity theories -- activation-only keys, `"false"`, `"0"`, a mixed app-id claim, and a non-agent domain are pinned.
- [x] `test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs` -- prove by composition that the domain host does not register gateway adapters -- replace the source-text scan as the proof.

**Acceptance Criteria:**
- Given one setup key and equivalent command JSON, when the second submission is admitted, then EventStore replays the original outcome and a semantically different payload conflicts without a second event.
- Given current enum ordinals and a numeric token outside `Int32`, when the tolerant converter reads it, then every shipped ordinal is unchanged and the value is `Unknown`.
- Given a create, disable, or response-mode command, when it carries an activation-only extension or a mixed Dapr app-id claim, then the trusted policy rejects it before admission.

### Review Findings

- [x] [Review][Patch] Unpinned setup-surface enums can still be renumbered [src/Hexalith.Agents.Contracts/Agent/ApproverPolicyBasisDisclosure.cs:24]
- [x] [Review][Patch] Create canonical intent is not asserted [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:205]
- [x] [Review][Patch] A payload that is not the declared command is untested [src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs:69]

**Rejected**

- Composition proof never builds `Program.cs` — `false`. `ServerHostShouldDelegateTheStatusReaderFallbackToSetupComposition` builds `AgentDomainHostComposition` and asserts both adapter collections are empty. Removing `Configure` from `Program.cs` leaves those collections empty too, and `GetServices` still sees a registration when `ValidateOnBuild` is false.
- Empty configuration hides a live adapter registration — `false`. The `Agents:EventStore:BaseUrl` branch registers a gateway client and dispatcher, not `IIdempotencyIntentAdapter` or `ITrustedCommandExtensionPolicy`.
- Verification commands pass `--filter-class` — rejected. The only correction is editing this spec.
- The Code Map and open triage rows disagree with `status: done` — rejected. The only correction is editing this spec.
- Duplicate `Mode` and `mode` keys collapse to the last value — `low`. `JsonSerializerDefaults.Web` keeps the last value (`AllowDuplicateProperties=True`), which is the declared bind. Rejecting both spellings needs a new guard, and everyday clients do not send both.
- A whitespace-padded enum name shares an intent — `false`. `FromName` trims by design, so the padded token is that declared member. The padded display-name assertion covers a free-text field.
- In-flight create and update payloads that omitted nulls are unseeded — `low`. Re-serialization writes those nulls (`DefaultIgnoreCondition=Never`), and the spec wants that byte mismatch to conflict. The shared HTTP conflict test already requires a mismatch to return 409.
- New deferred-work bullets hide the payload-tenant hash and have no status — `false` for the hash claim. The bullet names `CreateAgent.TenantId` and says this slice hashes the declared payload. Neighboring bullets in that section also omit `status`, and `source_spec` names this story.

### Review Findings

- [x] [Review][Patch] A permanent payload or domain defect is reported as a retryable outage [references/Hexalith.EventStore/src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs:87]
- [x] [Review][Patch] Wide tokens that truncate to a declared ordinal are untested [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:50]
- [x] [Review][Patch] The unsigned-enum test never reads a positive in-range ordinal [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:526]
- [x] [Review][Patch] The numeric gateway replay does not require the original receipt [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:402]
- [x] [Review][Patch] Declared-command collapse for unknown mode tokens and omitted nulls is unasserted [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:228]
- [x] [Review][Defer] A create payload tenant can disagree with the envelope tenant [src/Hexalith.Agents/Agent/AgentAggregate.cs:118] — deferred: pre-existing. The aggregate stores `CreateAgent.TenantId` while idempotency scopes the target by the envelope tenant, and this spec forbids changing Party identity.

**Rejected**

- Plus-prefixed and over-long integer strings fall through to `Enum.TryParse` — `false`. Those strings do reach `TryParse`, and it returns false, so `"+9223372036854775808"`, a 30-digit string, and `"+18446744073709551615"` still deserialize to `Unknown`.
- `1.0` and `1e1` collapse to the zero sentinel — `false`. They are not integer ordinal tokens. `TryGetInt32`, `TryGetInt64`, and `TryGetUInt64` all fail, and the converter returns `Unknown`. Bare `1` still reads as `Automatic`.
- Composition proof never boots `Program.cs` and ignores the `BaseUrl` branch — `low`. `AddAgentSetupServices` registers a gateway client and dispatcher on that branch, not admission adapters, and the spec's proof is the composed graph the test already builds. An executable host harness is more than a direct correction.
- Spec verification commands, the empty change log, and `review_loop_iteration: 0` disagree with `status: done` — rejected. The only correction is editing this spec.
- The Code Map still describes the pre-change converter and theories — rejected. The only correction is editing this spec.
- The CI deferred bullet leaves the unpublished-release signal undecided — `low`. This slice is forbidden to change CI, and the choice is already recorded in `../../../deferred-work.md`. Closing it is a workflow policy change, not a direct correction of this diff.

### Review Findings (2026-09-23)

- [x] [Review][Patch] The production `Program.cs` call to `AgentDomainHostComposition.Configure` is unguarded after the test refactor [test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs:42] — patched: the host topology test now checks the entrypoint call alongside the composed service graph.
- [x] [Review][Defer] CI does not run the Story 5.2 focused verifier [.github/workflows/ci.yml:64] — deferred: pre-existing. The policy job invokes only `-PackageFloorOnly` and the Story 5.1 floor; a missing 5.2 class can remain above those broad counts. The existing CI evidence row tracks this gap.
- [x] [Review][Defer] The Story 5.2 regression lane accepts skipped or undiscovered tests [eng/verify-story-5.2.ps1:357] — deferred: pre-existing. Unlike the focused lane, its project-level `dotnet test` calls have neither `--fail-skips on` nor a minimum count; the existing CI evidence row tracks the verifier gap.
- [x] [Review][Defer] A trusted create payload can store a tenant different from its envelope tenant [src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs:52] — deferred: pre-existing. `AgentAggregate.Handle(CreateAgent)` stores the payload tenant while admission scopes the target by the envelope tenant; this is already recorded in deferred work.
- [x] [Review][Defer] Domain rejection remains unverifiable while the command-status reader is deferred [src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs:204] — deferred: pre-existing. The moved registration still installs `DeferredAgentCommandStatusReader`; DW-7, DW-12, DW-19, DW-24, and DW-25 cover the live binding and terminal mapping.
- [x] [Review][Defer] A missing inspection status can deserialize as `Success` [src/Hexalith.Agents.Contracts/Agent/AgentInspectionStatus.cs:11] — deferred: pre-existing. `Success = 0` remains the positional-record default, so a malformed response can report success status with no setup payload; the existing enum-compatibility ledger records the deliberate exclusion.
- [x] [Review][Defer] Six public operation enums retain implicit numeric ordinals [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:384] — deferred: pre-existing. Their numeric readers can reinterpret a shipped value after a future member insertion; the 5.2 pin test covers setup enums only, and this gap is already recorded in deferred work.

**Rejected**

- `AgentSetupWriteStatus.Submitted = 0` can arise from a missing wire field — `false`. Current setup and provider-catalog gateways construct this UI result in process; no current reader deserializes a missing `Status` into it. DW-11 already tracks migration if it becomes a wire contract.
- A future optional command property makes today's normalization wrong — `false`. No such property is added in this diff; the approved contract intentionally conflicts with prior canonical bytes, and any later schema change needs its own identity decision.
- The gateway replay test must persist and reload admission state — `low`, rejected. This focused test exercises HTTP admission semantics with an in-memory ledger; live persistence and restart evidence belong to the separately deferred integration tier, so adding that harness is disproportionate to this normalization change.
- Gateway registration violates this follow-up's scope — `false`. The spec's File List explicitly attributes the padded-ID and different-app-ID guards to separate work in the baseline range; repeated registration with the same ID is still accepted.
- CI, release, Dependabot, and Builds changes violate this follow-up's scope — `false`. The spec's File List explicitly identifies those paths as separate work included by the shared baseline range.

### Review Findings (2026-09-23, re-review of `13857fd..0a77c73`)

- [x] [Review][Decision] A non-declared setup payload's permanent 400 rejection is unverified on the Agents gateway and absent from released EventStore — resolved 2026-09-23: option (a), with a mode-aware gateway assertion; converted to the patch below. Original detail: `NormalizeDeclaredPayload` throws `ArgumentException` for `null`, `[]`, or malformed payloads, and only EventStore submodule commit `42a7ff05` maps it to 400 / `retryable: false` / `correct_request`. No tag contains that commit: `v3.106.0` and `v3.107.0` still map every admission exception to 503 / `retry_later`, and the catalog and verifier floor stay at `3.106.0`. In package mode, which the Release and CI lanes use, a permanently invalid setup payload is reported as retryable. `A_non_agent_domain_fails_on_the_gateway_before_execution` asserts only `IsSuccessStatusCode == false`, so it passes on either mapping, and `null` / `[]` are exercised only at `registry.Resolve`. Adding a gateway assertion for 400 / `retryable: false` / `correct_request` fails in package mode until an EventStore release carries the catch and the Builds catalog moves, which this slice may not change. Options: (a) add the assertion scoped to source mode now and defer the floor raise to the EventStore release; (b) defer both until the release, recording it in deferred work; (c) publish EventStore first, then raise the catalog and floor and add the assertion in the dependency-maintenance work.
- [x] [Review][Patch] The gateway test does not pin the admission-rejection contract: assert 400 / `retryable: false` / `correct_request` against source-mode EventStore, and the published 503 / `retry_later` behavior against package mode, for a non-agent domain plus `null` and `[]` payloads [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:513]
- [x] [Review][Patch] AC3's mixed Dapr app-id rejection is asserted only for `ActivateAgent` [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:656]
- [x] [Review][Patch] The signed 64-bit wrap guard in `FromUnsignedOrdinal` is untested — `9223372036854775808` would decode as `WideSignedToleranceStatus.Minimum` if `<= long.MaxValue` were dropped [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:572]
- [x] [Review][Defer] Moved host-composition comments still say live command dispatch "stays deferred behind DeferredAgentCommandDispatcher" [src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs:72] — deferred: pre-existing. The comments moved verbatim from `Program.cs`, and they contradict the Story 5.2 `Agents:EventStore:BaseUrl` block in the same method.

**Rejected**

- A key completed before deployment conflicts on retry instead of replaying — `false` as a defect. The Always constraint requires that "a changed canonical form for an already-admitted key conflicts", and completed keys are admitted keys. Replaying instead would require renegotiating the frozen spec.
- A version-skewed gateway collapses new enum values or new fields into one intent — `false`. This was already adjudicated in BH-03, BH-04, and "a future optional property": declared-contract normalization is the approved design, and a later schema change needs its own identity decision.
- `catch (ArgumentException)` in `SubmitCommandHandler` also catches guard-clause failures that come from defects — `low`. The only other `ArgumentException` sources on the admission path are null/whitespace guard clauses that internal defects reach, and those deterministic failures would not succeed on retry either. A dedicated exception type adds public EventStore surface across repositories.
- Dependabot `gitsubmodule` bumps fail the literal Builds SHA check — already deferred ("Define the coupled update path for Dependabot proposals that advance the Builds gitlink").
- Public operation enums keep implicit ordinals, and provider and approver verdicts feed the activation intent — already deferred for the enums. The activation claim is `false`: `ActivationSemanticExtensionKeys` hashes only the administrator flag and the expected configuration version.
- CI does not run the Story 5.2 focused gates, and the job timeout rose to 90 minutes — already deferred. The timeout change names no harm.
- The status-reader timeout test throws synchronously, so the awaited path is untested — `false`. At `EventStoreAgentAdministrationOperations.cs:374-386`, both the invocation and the `await` sit inside the same `try`, so the two paths are handled identically.
- The composition test covers only the unconfigured path — `low`, previously rejected. The `BaseUrl` branch registers a gateway client and dispatcher, not admission adapters.
- The conflicting-registration check misses factory or type registrations — `false`. `AgentsTrustedCommandExtensionPolicy` is `internal` and is registered only as an instance by `AddAgentsEventStore`.
- A keyed `ITrustedCommandExtensionPolicy` descriptor makes `ImplementationInstance` throw — `low`. Nothing registers a keyed policy; EventStore resolves the policies unkeyed, and the fix is a new guard.
- Normalization catches only `JsonException`, and the domain executes raw bytes — `false`. Payload-driven failures for these fixed contract types surface as `JsonException`, and the domain binds with the same `EventStorePayloadSerialization.Options` (BH-03).
- The retired `AgentLifecycleStateAlreadySetRejection` is not `[Obsolete]` — `false`. No aggregate path emits it; it is kept for `AgentState.Apply` replay, and the finding names no harm.
- CI, release, Dependabot, and Builds changes violate the Never constraint — `false`. They come from spec -2 review commit `1d1aaff`, which falls inside the baseline range, and the File List attributes them to separate work.
- The padded or conflicting app-id guards violate the Never constraint — `false`, for the same reason. Previously rejected.
- Correlation tests, verifier regrouping, and doc rewrites are outside this spec's tasks — `false`. They come from spec -2 follow-up commits `db88b0f` and `1d1aaff` in the shared range.
- The removed `ShouldNotContain("AddAgentsEventStore(")` leaves `Program.cs` unguarded — `false`. `Hexalith.Agents.Server` does not reference `Hexalith.Agents.EventStore`, so `Program.cs` cannot call that registration.
- The in-flight conflict is proven only against the admission test double — `false`. The real actor's digest conflict is covered by EventStore's `AdmitAsync_LiveDifferentIntent_ReturnsConflictWithoutMutation` (BH2-07).
- `AgentSetupWriteStatus.Submitted = 0` and `AgentInspectionStatus.Success = 0` are frozen by the pin test — already deferred (DW-11, DW-13). Pinning current ordinals is exactly what the spec asks for.

## Implementation Notes

- Setup adapters now pass the declared command type into `AgentSetupIdempotencyIntentAdapter`, which deserializes the payload with `EventStorePayloadSerialization.Options` and re-serializes that contract before the existing canonical encoder. Equivalent spelling and key order share one intent. An in-flight digest built from the previous raw payload conflicts on the gateway HTTP path and does not execute.
- `AgentSetupWriteEffect`, `AgentOperationStatus`, and `AgentOperationErrorCode` pin their existing ordinals. `UnknownFallbackEnumConverter` reads `long` and `ulong` tokens that do not fit `Int32` and returns `Unknown` without casting them down.
- The complete setup-view enum graph now has pinned ordinal assertions, including explicit `ApproverPolicyBasisDisclosure` values. Create-command normalization and incompatible payload rejection are covered directly at the adapter registry boundary.
- Domain-host registration moved unchanged into `AgentDomainHostComposition`. `ServerHostShouldDelegateTheStatusReaderFallbackToSetupComposition` builds that graph and asserts no idempotency adapters or trusted-extension policies are registered.
- Verification results are recorded in the generated test-evidence block under the Dev Agent Record.

## Spec Change Log

- 2026-09-23 resumed review: retained all semantic-normalization and enum behavior. Corrected the package-count assertion for CRLF checkouts and moved the unsigned test enum into its own documented file. The existing host-entrypoint assertion was preserved. Full Debug/source verification passed; frozen intent is unchanged.

## Review Triage Log

| ID | Verdict | Evidence | Route |
| --- | --- | --- | --- |
| BH-01 | false | `ActivateAgent` and `DisableAgent` declare no properties, so undeclared JSON is one declared command. Shared intent is the specified semantic hash; the removed `{"value":2}` row asserted raw JSON identity. | reject |
| BH-02 | false | `EventStorePayloadSerialization.Options` uses web defaults and leaves `RespectRequiredConstructorParameters` false, so missing arguments bind as defaults. That object is the declared command this spec hashes, and a later different payload conflicts. | reject |
| BH-03 | false | Dropping unmapped members is declared-contract normalization. Web defaults set `AllowDuplicateProperties` true, so the last duplicate is the value the shared reader and this hash both bind. | reject |
| BH-04 | false | `AgentResponseMode` uses `UnknownFallbackEnumConverter`, so `"nope"`, `9999`, and `"Unknown"` are one declared value. A later `Automatic` payload is a different command and conflicts, which the spec requires. | reject |
| BH-05 | medium | `Automatic` and `Confirmation` are still implicit while the new gateway test treats JSON `1` as `Automatic`. Inserting a member would change that idempotency identity without failing the pin test. | patch |
| BH-06 | medium | `AgentLifecycleStatus`, `AgentSetupWriteStatus`, `AgentActivationBlocker`, and `AgentLaunchReadinessBlocker` still leave members after the first explicit value implicit. The approved approach pins every shipped setup enum. | patch |
| BH-07 | false | The deferred-work entry is the approved split of CI and release honesty out of this spec. The Never section is why that slice is not in this diff. | reject |
| BH-08 | false | The proposed fix rewrites this build's spec. The Code Map is historical planning context, and the tasks already record the completed work. | reject |
| BH-09 | low | `AddAgentSetupServices` never registers gateway adapters, with or without `BaseUrl`. `Program.cs` only calls `Configure`, which the composition test builds. Restoring a source scan contradicts the spec. | reject |
| BH-10 | false | `A_non_agent_domain_fails_on_the_gateway_before_execution` asserts a non-success status, zero domain executions, and zero ledger executions. `Registry().Resolve` asserts `ArgumentException`. The spec does not require HTTP 503 or a problem body. | reject |
| BH-11 | defer | `AgentAggregate` already stores `CreateAgent.TenantId` from the payload rather than the envelope. This adapter does not choose that tenant, and the spec forbids changing Party identity. The missing numeric `MessageId` and omitted-description assertions do not show a wrong outcome. | defer |
| BH-12 | false | A signed or plus-prefixed value that fits in `long` returns `Unknown` before `Enum.TryParse`. A longer digit string makes `Enum.TryParse` return false, and the name check would still reject a numeric spelling that is not the member name. | reject |
| ECH-01 | false | Same duplicate-property claim as BH-03. A probe of `JsonSerializerDefaults.Web` on this SDK kept the last value (`AllowDuplicateProperties=True`), which is the declared bind. | reject |
| ECH-02 | medium | Same unpinned `AgentResponseMode` and `AgentLifecycleStatus` ordinals as BH-05 and BH-06. Numeric `1` is now part of setup idempotency identity. | patch |
| VG-01 | medium | Pre-verified. Nothing asserts that `{"value":1}` and `{"value":2}` share one activation or disable intent, or that the second activation HTTP submit replays with one execution. Restoring a raw payload hash would leave the remaining activation checks green. | patch |
| VG2-01 | low | Pre-verified: the composition test calls `AgentDomainHostComposition.Configure` directly, so deleting the production call would not fail this focused test. The approved proof target is the composed domain graph rather than executable-entrypoint bootstrapping, and adding a second host harness is disproportionate to this hypothetical regression. | reject |
| ECH2-01 | defer | carried: `CreateAgent.TenantId` can differ from the envelope tenant, as already recorded by BH-11 and the existing deferred-work entry; this slice deliberately does not choose event tenant identity. | defer |
| ECH2-02 | medium | `FromOrdinal(-1)` can create a declared `ulong.MaxValue` member and then throw from `Convert.ToInt64`, violating the converter's total fallback contract. | patch |
| ECH2-03 | low | The test builds the extracted composition directly and therefore would not detect deletion of the call in `Program.cs`. That is a hypothetical entrypoint-wiring regression outside the approved composed-graph isolation proof, and an executable host harness is not a proportionate patch here. | reject |
| BH2-01 | false | `DescriptorVersion` versions the descriptor field schema, which is unchanged; declared-command normalization changes the semantic payload value while intentionally preserving the same operation identity so prior admitted keys conflict. | reject |
| BH2-02 | false | The frozen intent explicitly hashes declared command semantics, not the aggregate's later storage normalization. Prior BH-02 also records that default-bound command values remain part of that declared object identity. | reject |
| BH2-03 | defer | carried: the payload/envelope tenant mismatch is the same claim already recorded by BH-11 and the existing deferred-work entry. | defer |
| BH2-04 | false | The cited `null` and array payloads are rejected as HTTP 400 before mediation because `SubmitCommandRequestValidator` requires an object payload; the direct adapter tests intentionally verify its typed fail-closed boundary. | reject |
| BH2-05 | false | The gateway assertion proves the coordinator received the digest derived from the resolved descriptor. Exact encoder bytes are not this operation's contract and intentionally changed in this story. | reject |
| BH2-06 | low | Rebuilding old raw-payload bytes with the shared syntax encoder does not freeze a historical byte fixture, but the required behavior is the raw-versus-declared digest mismatch and conflict; a literal encoder snapshot would add brittle duplication without changing that proof. | reject |
| BH2-07 | false | EventStore's `AdmitAsync_LiveDifferentIntent_ReturnsConflictWithoutMutation` already covers a terminal admission with a different digest, while this integration test proves the prior Agents encoder produces that different digest. The actor compares intent before replay state. | reject |
| BH2-08 | low | The focused composition test would stay green if `Program.cs` stopped calling the helper, but executable-entrypoint bootstrapping is not the approved isolation proof and no current wiring is missing. | reject |
| BH2-09 | low | The diff moves the full registration block unchanged and the focused test verifies the story-relevant absence/presence seams. No omitted registration was identified; full graph parity would be a broad hypothetical regression harness. | reject |
| BH2-10 | medium | `AgentInspectionStatus` is shipped directly by `AgentSetupResult` yet leaves its nonzero ordinals implicit, contrary to the approved requirement to pin every shipped setup enum. | patch |
| BH2-11 | medium | The hand-maintained ordinal assertions do not prove that every enum discovered through the setup-contract graph is included, so another setup enum can be added without entering the pin guard. | patch |
| BH2-12 | false | `Claims` has one command-independent non-activation branch: all activation-only keys are rejected for every non-`ActivateAgent` command before key-specific parsing. Existing rows exercise every command and the distinct branch, so the omitted Cartesian pairs add no behavior. | reject |
| BH2-13 | medium | The same unsigned-backing defect as ECH2-02 lets a negative ordinal reach a declared `ulong.MaxValue` and overflow instead of returning `Unknown`. | patch |
| BH2-14 | false | carried: as BH-08 records, the Code Map is historical pre-change planning context; the completed tasks and Implementation Notes are the artifact's implementation account. | reject |

| BH3-01 | medium | The new package-count regex anchors digits directly to `$`, so a valid CRLF workflow fails on Windows. Accepting an optional carriage return is a direct test correction. | patch |
| BH3-02 | medium | CI invokes the package-floor-only mode and broad Story 5.1 counts, not the Story 5.2 focused class checks. This predates this resumed normalization follow-up and belongs to the separately split CI work. | defer |
| BH3-03 | medium | The verifier regression loop omits skip rejection and minimum counts; only focused classes enforce them. This inherited verification gap predates the normalization follow-up. | defer |
| BH3-04 | false | Commit `2e3fd00ccc07f88e00824e5dfbca059e452af6a0` deliberately removes the readiness gate and its override as separate work. No active gate invocation remains in the loaded workflow; historical evidence text does not restore the removed requirement. | reject |
| BH3-05 | medium | A Builds gitlink-only Dependabot proposal fails the literal workflow/test SHA checks until the coupled pins are updated. The gate correctly refuses inconsistent pins, but dependency maintenance needs a documented/manual or automated coupled-update path; this is inherited CI work. | defer |
| BH3-06 | low | The HTTP fixture proves one gateway dispatch and receipt replay, but uses a simulated ledger rather than persisted events. A durable runtime harness is the separately deferred live-integration tier; introducing that harness is more than a direct correction to this normalization follow-up. | reject |
| BH3-07 | false | `SubmitCommandHandlerIdempotencyAdmissionTests.Handle_PermanentAdmissionRejectionIsNotRetryable` at lines 512–531 explicitly makes descriptor resolution throw `ArgumentException` and asserts HTTP 400, `Retryable=false`, and `correct_request`. The Agents adapter tests pin that exception boundary; the claimed absence of mapping regression coverage is disproved by the platform test. | reject |
| BH3-08 | false | carried: the configured `AddAgentSetupServices` branch registers the live dispatcher and operations, not admission adapters, and `AgentSetupCompositionTests.A_configured_gateway_resolves_the_live_dispatcher_and_administration_operations` resolves both. The moved host composition adds no configured admission branch. | reject |
| BH3-09 | low | The newly added unsigned test enum is nested in a second type's file despite the explicit single-type-per-file rule. Moving it to a named file is a direct correction with no behavior change. | patch |
| BH3-10 | false | The deferred ledger is append-only in this workflow, and its older undecided-publication wording records the state when that work was split. Later CI changes are explicitly recorded as separate baseline work; rewriting or consolidating those historical entries would violate this workflow. | reject |
| ECH3-01 | medium | Same demonstrated CRLF package-count failure as BH3-01; group with that direct correction. | patch |
| VG3-01 | medium | Pre-verified: no executable regression test exercises the focused runner's skip/non-discovery failure behavior. This runner hardening is separately split CI/tooling work that predates the normalization follow-up; add fixture-based verification in that workstream. | defer |

## Design Notes

Semantic identity is the command after declared-contract normalization, then the existing syntax canonicalizer. Key order is already canonical. Property spelling is not. Observe retention tier and canonical bytes on the existing gateway HTTP path; do not add a store.

## Verification

**Executed verification (2026-09-23):**
- `dotnet build Hexalith.Agents.slnx -c Debug -m:1 -p:UseHexalithProjectReferences=true --nologo` — passed with zero warnings/errors.
- Each root test project was run individually through `dotnet test/<project>/bin/Debug/net10.0/<project>.dll -noLogo -noColor -failSkips -ctrf <report>` after that build. CTRF summaries and individual test statuses were checked: no failures, skips, pending, or unrun tests.
- Focused xUnit classes were also run directly with `-class` for `AgentsEventStoreGatewayIntegrationTests`, `AppHostSecurityTopologyTests`, and `AgentOperationContractsTests`. The CRLF correction passed both LF/CRLF theory cases; unsigned-enum tests passed after relocation.
- Initial source build with `--no-restore` encountered stale Conversations contract references. A normal restore/build resolved it; final solution verification has no build blocker.
- Local validation uses Debug and source references. The earlier Release/package evidence is historical; no new Release/package run or live-platform test is claimed.

**Matrix audit:** every covering test below appears as passed in the current CTRF output.

| Matrix row | Covering test(s) |
| --- | --- |
| Equivalent setup JSON | `Equivalent_setup_spelling_replays_on_the_gateway_and_a_semantic_change_does_not_append_again`; `Declared_command_spelling_shares_one_canonical_intent_and_a_semantic_change_does_not` |
| In-flight key | `An_in_flight_key_from_the_previous_encoder_conflicts_without_a_second_execution` |
| Non-agent domain | `A_non_agent_domain_is_rejected_by_the_setup_adapter`; `A_non_agent_domain_fails_on_the_gateway_before_execution` |
| Activation-only key | `Reserved_extension_policy_accepts_only_the_exact_Dapr_identity_command_key_and_value` create/disable/response-mode rows |
| Mixed Dapr identity | `Reserved_extension_policy_rejects_missing_duplicate_or_foreign_identity_claims` |
| Wide enum token | `UnrecognizedOperationEnumValuesDegradeToUnknownInsteadOfThrowing`; `ShippedSetupEnumsKeepTheirPinnedOrdinals`; signed/unsigned wide-ordinal theories |
| Domain host | `ServerHostShouldDelegateTheStatusReaderFallbackToSetupComposition` |

Review: three independent layers completed. BH3-01/ECH3-01 and BH3-09 are patched; CI/verifier and coupled dependency-update follow-ups are recorded in deferred work. External Platform registration, tenant-scoped command-status binding, and immutable provisioning remain broader Story 5.2 promotion prerequisites.

## Dev Agent Record

<!-- dev-agent-test-evidence:start -->
### Latest Debug Source Test Evidence

Run (UTC): 2026-09-23T12:39:56.614394+00:00

| Test project | Total | Passed | Failed | Skipped | Pending | Other |
|---|---:|---:|---:|---:|---:|---:|
| Hexalith.Agents.Client.Tests | 6 | 6 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Contracts.Tests | 687 | 687 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Server.Tests | 639 | 639 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Tests | 805 | 805 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.UI.Tests | 1099 | 1099 | 0 | 0 | 0 | 0 |
| **Total** | 3236 | 3236 | 0 | 0 | 0 | 0 |

Result: PASS
<!-- dev-agent-test-evidence:end -->
### File List

#### Follow-up -3 paths

These paths contain follow-up -3 work. `../../../deferred-work.md` and the EventStore gitlink also have changes from other work in the baseline range; the gate compares whole paths.

- `_bmad-output/initiative-agents/deferred-work.md`
- `_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-configure-hexa-through-live-eventstore-operations-plan.md`
- `src/Hexalith.Agents.Contracts/Agent/ApproverPolicyBasisDisclosure.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentInspectionStatus.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentActivationBlocker.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentLaunchReadinessBlocker.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentLifecycleStatus.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentResponseMode.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteEffect.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationErrorCode.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationStatus.cs`
- `src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs`
- `src/Hexalith.Agents.EventStore/ActivateAgentIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/ConfigureAgentResponseModeIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/CreateAgentIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/DisableAgentIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/UpdateAgentConfigurationIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs`
- `src/Hexalith.Agents.Server/Program.cs`
- `test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs`
- `test/Hexalith.Agents.Contracts.Tests/WideSignedToleranceStatus.cs`
- `test/Hexalith.Agents.Contracts.Tests/UnsignedBackedToleranceStatus.cs`
- `test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs`
- `test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs`
- `references/Hexalith.EventStore`

#### Other paths required by the baseline, outside follow-up -3

These paths were changed by CI/release, submodule-pointer, follow-up -2, or later registration-policy work. They are included only for the gate's path reconciliation and are not claimed as follow-up -3 work. The registration-policy changes add whitespace rejection and duplicate-registration checks, which the frozen intent excludes.

- `.github/dependabot.yml`
- `.github/workflows/ci.yml`
- `.github/workflows/release.yml`
- `_bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md`
- `eng/verify-story-5.2.ps1`
- `references/Hexalith.Builds`
- `references/Hexalith.Conversations`
- `references/Hexalith.FrontComposer`
- `references/Hexalith.Memories`
- `references/Hexalith.Tenants`
- `src/Hexalith.Agents.EventStore/AgentsEventStoreServiceCollectionExtensions.cs`
- `src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs`
- `test/Hexalith.Agents.Server.Tests/PackageInventoryTests.cs`

#### Additional baseline paths from separate completed work

These existing baseline changes are preserved and are not introduced by this resumed normalization follow-up. Deleted readiness tooling belongs to the separately committed removal of that gate.

- `_bmad-output/initiative-agents/archive-v6/sprint-status.yaml`
- `_bmad/custom/bmad-code-review.toml` (deleted)
- `src/Hexalith.Agents.Contracts/Agent/Events/Rejections/AgentLifecycleStateAlreadySetRejection.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentActivationProviderRevalidation.cs`
- `test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs`
- `tests/tooling/story_review_readiness/__init__.py` (deleted)
- `tests/tooling/story_review_readiness/story_review_readiness_test.py` (deleted)
- `tools/check-story-review-readiness.py` (deleted)

## v7 requirement trace

- R1 (FR-1) — Configure `hexa`; see the imported criteria and governing epic.
- R3 (FR-3) — Manage Agent Lifecycle; see the imported criteria and governing epic.
- R6 (FR-6) — Configure Response Mode; see the imported criteria and governing epic.
- R8 (FR-19) — Enforce Tenant Isolation; see the imported criteria and governing epic.
- R9 (FR-20) — Enforce Role And Policy Authorization; see the imported criteria and governing epic.
- R10 (FR-21) — Fail Closed On Dependency Uncertainty; see the imported criteria and governing epic.
- R11 (FR-22) — Provide Admin UI; see the imported criteria and governing epic.
- R12 (FR-23) — Provide API And Client Contracts; see the imported criteria and governing epic.
- R13 (FR-24) — Capture Agent Audit Evidence; see the imported criteria and governing epic.
- R14 (FR-25) — Expose Operational Status; see the imported criteria and governing epic.
- R16 (FR-29) — Distinguish Accepted Configuration From Confirmed Configuration; see the imported criteria and governing epic.

## v6 epic acceptance and dependencies

As an Agent Administrator,
I want to configure **hexa** through authorized live commands and queries,
So that the durable Agent state I see is replayable, current, and safe to automate.

**Primary Demonstrable Outcome:** An authorized administrator changes one Agent configuration and sees the same current state through public API/client and FrontComposer surfaces after EventStore replay.

**Dependencies:**

- **Prior stories:** 5.1.
- **External:** The Parties owner committed Branch B for `EXT-PARTIES-1`. The create-only provisioner uses the immutable tenant-scoped Party ID. Launch qualification requires the exact-target owner command to pass and the register to record `Available`.
- **Forward dependencies:** None; activation and integrated identity readiness are not claimed by this story.

**Package promotion evidence:** The `>=3.105.0` EventStore floor is satisfied only by the effective value imported from Hexalith.Builds. The September completion used published `3.106.0`. The parent-recorded catalog at `412528e` selects `5.4.0`. An Agents-local version property or `PackageVersion` item fails this check.

**Acceptance Criteria:**

**Given** an authorized tenant administrator and a valid configure, response-mode, or lifecycle command
**When** the public client/API dispatches the command through the DomainService boundary
**Then** EventStore persists the resulting Agent events and replay reconstructs identical Agent state, configuration versions, safe change evidence, and future-only policy effect
**And** the command returns a structured accepted identity rather than stream, aggregate, workflow, or Provider SDK details.

**Given** Agent events have been accepted
**When** the Agent setup query and UI load
**Then** the authoritative Agent read model exposes current identity reference, display metadata, instructions version, lifecycle, response mode, approver-policy reference, configuration version, projection version, and freshness
**And** the FrontComposer view distinguishes submitted, authoritative pending, and projection-confirmed terminal state without treating lifecycle active as callable.

**Given** duplicate commands, stale expected revisions, invalid fields, or replayed projection deliveries
**When** focused tests execute
**Then** exact duplicates are idempotent, conflicts and validation failures are typed, prior state is not overwritten, and the persisted read-model end state remains deterministic
**And** no partial configuration or optimistic UI success is accepted as evidence.

**Given** an accepted Agent configuration or lifecycle write
**When** `ConfigureAgent`, `ActivateAgent`, or `DisableAgent` appends its event
**Then** `ConfigurationVersion` increments exactly once and the evolved `AgentActivated`/`AgentDisabled` schemas carry the new version
**And** legacy lifecycle events replay deterministically, exact duplicate commands do not increment, and a later interaction snapshots the updated version. This closes DW-4.

**Given** a Party-link or Party-replacement wire member is presented after `hexa` has been provisioned
**When** any old or current client, migration, replay, API/client, UI, or direct command path handles it
**Then** the member remains declared and deserializable but obsolete and every request is server-rejected with a typed reason
**And** FR-1 provisioning remains the only identity creation/link path, no tenant role can change the immutable Party identity, identity-by-id is required under both `EXT-PARTIES-1` branches, and AI Party-type creation/verification is required only under selected Branch A.

**Given** a caller from another tenant or without Agent-administration authority
**When** the caller commands or queries Agent configuration
**Then** authorization denies before mutation or disclosure and produces no Provider, Party, Conversation, or secret side effect
**And** response bodies, counts, diagnostics, accessible names, and audit summaries reveal no target-tenant existence or sensitive instructions.

**Evidence Manifest:**

| Field | Story 5.2 evidence |
| --- | --- |
| Requirements | FR1, FR3, FR6, FR19-FR25; OQ-25, OQ-28; NFR1-NFR5; UX-DR1-UX-DR3, UX-DR11-UX-DR17, UX-DR20, UX-DR23, UX-DR25, UX-DR30, UX-DR41, UX-DR50; AD-1-AD-5, AD-12, AD-15, AD-17; EXT-PARTIES-1 |
| OwnedClauses | FR1.live-configure-and-query; FR1.immutable-provisioned-party-identity; FR3.lifecycle-preserves-history; FR6.future-only-response-mode; FR19.agent-config-isolation; FR20.admin-authorization; FR23.structured-public-result; FR23.party-link-replace-deprecate-and-reject; FR24.configuration-change-evidence; FR25.setup-status; NFR1.authorization-before-mutation; NFR3.replay-determinism; NFR4.current-status; NFR5.safe-change-audit; UX-DR20.lifecycle-not-callability; UX-DR50.command-truth-flow; AD-3.pure-aggregate; AD-4.lifecycle-configuration-version; AD-15.api-ui-parity; DW-4 |
| Dependencies | Story 5.1; `EXT-PARTIES-1` selected branch for launch evidence, with Branch-B-compatible identity-by-id development allowed while Uncommitted |
| EvidenceLevel | Levels 2 and 4: aggregate/replay behavior plus live EventStore command-query-projection path |
| TestOrArtifact | AgentConfigurationAggregateTests; AgentLifecycleConfigurationVersionTests; AgentConfigurationEventStoreIntegrationTests; AgentSetupQueryTests; AgentConfigurationUiTests; persisted read-model fixture |
| VerificationCommand | pwsh ./eng/verify-story-5.2.ps1 |
| NegativeEvidence | AgentConfigurationAuthorizationTests.CrossTenantCommandIsDeniedBeforeMutation; AgentConfigurationAuthorizationTests.CrossTenantQueryDisclosesNothing; duplicate/conflict/replay cases |
| Result | Done under the recorded September review. Platform composition and immutable provisioning follow-up remain tracked. Branch B is Committed and requires exact-target availability for live use. |

## Prior builds

### spec-5-2-configure-hexa-through-live-eventstore-operations-2

Original record: _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

##### Intent

**Problem:** Story 5.2 must correlate every setup write with its exact EventStore outcome, but the current plan installs idempotency adapters in the Agents domain process while admission runs in the separate gateway process. It also revalidates activation against a projected configuration without fencing the aggregate version, so a concurrent setup change can invalidate the verdicts before execution.

**Approach:** Keep authorization, admission, and replay in the central EventStore gateway. Ship a small packable `Hexalith.Agents.EventStore` integration that a platform-owned gateway explicitly registers for Agents intent adapters and reserved-extension trust, then preserve the canonical receipt/result through the existing Agents API and UI. Activation carries the projected configuration version in the retained retry options. An exact-version projection gets live dependency revalidation; a newer same-Agent projection takes a dependency-free, fail-closed replay lane through EventStore; and the aggregate independently rejects every stale first execution.

**Decisions (2026-09-15):** Use explicit composition, not dynamic discovery: the platform gateway loads the Agents integration package, while the Agents domain host remains independently deployed. Use the existing allow-listed Dapr internal identity to accept the exact Agents reserved metadata keys only from the configured Agents app; public JWT callers, other Dapr callers, and missing policy registrations fail closed. An activation retry reuses its original ULID, payload, and expected configuration version; an already-admitted attempt replays, while a stale command with no matching admission conflicts and requires reload/new intent. Deliver the integration package and a split-provider topology test here, while the external Platform host change and EventStore package publication remain promotion prerequisites.

**Decision (2026-09-16, review iteration 8):** Dependency verdicts are trusted execution evidence, not semantic idempotency identity. Activation intent remains bound to target, payload, administrator authorization, and expected configuration version N, while provider/approver verdicts are excluded from its canonical intent. An exact identity/version-N projection is revalidated normally. An absent, not-created, foreign, or older projection reports `Unavailable` without dependency reads or dispatch. A newer same-Agent projection performs no dependency reads and submits the retained key/payload/N with canonical fail-closed dependency verdicts: EventStore replays an already-admitted equivalent outcome before routing, while a never-admitted command reaches the aggregate and is rejected by the N fence or dependency gates. Do not add a public lookup, retry store, fingerprint, or remote aggregate read.

**Decision (2026-09-14):** Deliver exact write/outcome/projection correlation as the current slice. Defer `ProvisionHexa` and legacy Party link/replace retirement together until Platform authority and `EXT-PARTIES-1` are concrete; do not retire the only current identity path before its replacement exists.

##### Boundaries & Constraints

**Always:** Authorize before dispatch/read access; use canonical uppercase ULIDs and the EventStore receipt/result; bind idempotency to target, semantic payload, administrator authorization, and applicable concurrency metadata; keep transient dependency verdicts outside activation's canonical intent; keep adapters and reserved-extension authorization in the gateway service provider; accept colon-namespaced metadata only through an exact registered policy and the authenticated configured Dapr caller; read dependencies only from an exact identity/version-N activation projection; make the newer-projection replay lane fail closed without dependency reads; keep aggregates pure and reads behind `IReadModelStore`; preserve API/client/UI parity, the 250 ms / 8 s catch-up contract, tolerant `Unknown = 0` contracts, English/French whole strings, and lifecycle-versus-callability separation. Missing or ambiguous evidence is unverifiable.

**Never:** Register admission adapters only in `Hexalith.Agents.Server`; trust a header without Dapr authentication and allow-list validation; let public callers supply `actor:agentsAdmin`, dependency verdicts, or the internal activation-version extension (the public expected-version precondition is allowed and must be validated); compute activation dependency verdicts from an absent, foreign, older, or newer projection; dispatch an absent, not-created, foreign, or older projection; dynamically load plugins, call a remote canonicalizer, move admission out of EventStore, add an Agents retry store, or add an Agents-owned AppHost; collapse gateway and domain service into one DI container in the decisive test; confirm from a locally predicted version; mint a new key or change the activation precondition while an outcome is unresolved; change Party identity behavior; initialize nested submodules.

##### I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Eventful write | Canonical receipt carries `Applied` and target version | Poll until the projection reaches that version | Missing/malformed payload is `UnableToVerify` |
| No-op | Receipt carries `AlreadyApplied` and unchanged version | Stop and render localized no-change outcome | Never poll for an unreachable version |
| Domain rejection | EventStore returns a typed rejection | Preserve prior setup and show the safe mapped failure | Never render Submitted or Success |
| Lost acknowledgement | UI retains one key and payload | Retry only that pair for idempotent replay | Block different submission until resolved/abandoned |
| Concurrent write | Another command advances projection | Confirm only against the original command-derived target | Local N+1 is forbidden |
| Trusted metadata | Agents BFF invokes gateway through allow-listed Dapr identity | Exact registered Agents keys reach admission and the aggregate | JWT callers, other callers, unknown colon keys, or absent policy are rejected |
| Activation fence | UI activates projected version N | Exact N revalidates dependencies; newer same-Agent state attempts admission replay with fail-closed verdicts; the aggregate executes activation only while state is N with valid gates | Absent/not-created/foreign/older reports `Unavailable`; never-admitted newer state is rejected; admitted newer state replays; retry retains N |
| Catch-up exhaustion | Target absent after 8 seconds | Keep attempt; show `awaiting projection` and refresh/retry | Never imply Success |

</frozen-after-approval>

##### Code Map

- `references/Hexalith.EventStore/src/Hexalith.EventStore.Gateway` source-linked controller/validation code -- add a small generic trusted-command-extension policy seam; sanitizer permits colon syntax, but the controller rejects every colon key unless exactly one registered policy accepts the authenticated caller, command, key, and value. Preserve gateway-owned `actor:globalAdmin` minting.
- `references/Hexalith.EventStore/tests/Hexalith.EventStore.Server.Tests` -- prove public/other-Dapr forgery, missing policy, overlapping policy, malformed value, and legitimate internal passage without logging values.
- `src/Hexalith.Agents.EventStore/` (new packable project) -- implement all live setup `IIdempotencyIntentAdapter`s, the exact Agents reserved-extension policy, and the public registration extension used as the package-consumer marker. Activation canonical intent includes administrator authorization and expected version but excludes provider/approver execution evidence. Reference Agents contracts and reusable EventStore gateway packages; do not reference the Agents server.
- `src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs` -- route live command traffic through `AddEventStoreDaprServiceInvocation`; do not install gateway adapters here. Missing Dapr app-id/configuration leaves writes fail-closed.
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationOptions.cs` and `src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs` -- add the optional positive activation expected-version precondition and its activation-only HTTP header without changing existing constructor calls.
- `src/Hexalith.Agents.Server/Application/Agents/{EventStoreAgentAdministrationOperations,AgentActivationRevalidationRequest,AgentActivationProviderRevalidation}.cs` -- capture/retain expected version N; reject absent/not-created/foreign/older projections; revalidate dependencies only at exact N; and for newer same-Agent projections dispatch a replay-only envelope with canonical fail-closed verdicts and retained N, without dependency reads. Reuse envelope sanitization and dispatch rather than adding a public API.
- `src/Hexalith.Agents/Agent/AgentAggregate.cs` -- require and strictly parse the expected version for activation, then compare it to rehydrated state before evaluating dependency gates.
- `src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor` and `State/AgentSetupAttempt.cs` -- snapshot the displayed positive version at activation click and retain it with the existing exact retry attempt.
- `Hexalith.Agents.slnx`, `eng/release-packages.json`, package validators, project-reference guards, and inventory tests -- publish and validate the integration package in source and package modes.
- `test/Hexalith.Agents.EventStore.Tests` or the nearest existing server test project -- build distinct gateway and Agents service providers and send the command through the real gateway HTTP/admission path; prove replay/conflict and prove removing gateway registration fails closed.
- Preserve the already-reviewed receipt/result, tolerant enum, UI recovery, status validation, and readiness changes identified by the round-5 KEEP list; reapply only those task-owned patches, not the obsolete Agents-server adapter registration.

##### Tasks & Acceptance

**Execution:**
- [x] Restore the round-5 KEEP implementation -- retain the exact result payload, canonical receipt/ULID validation, fail-closed status handling, tolerant contracts, accessible retained-attempt UI, and hardened verification without restoring obsolete server-local adapters.
- [x] `references/Hexalith.EventStore` -- add and verify the fail-closed generic reserved-extension policy seam, alongside the previously required no-op/status package changes.
- [x] `src/Hexalith.Agents.EventStore/` and packaging manifests -- provide explicit gateway registration for setup adapters and the Agents Dapr extension policy.
- [x] `src/Hexalith.Agents.Server/Composition/` and activation orchestration -- require internal Dapr invocation for live writes and propagate the pinned activation version as server-controlled metadata.
- [x] `src/Hexalith.Agents/Agent/AgentAggregate.cs` and unit tests -- reject missing, malformed, non-canonical, stale, and future activation versions; execute only an exact match.
- [x] `src/Hexalith.Agents.UI/` and tests -- retain the activation version with the existing ULID/payload attempt and disable mutable inputs while unresolved.
- [x] `src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs` and admission tests -- keep activation intent bound to administrator authorization and expected version, exclude transient provider/approver verdicts, prove verdict changes replay while payload/version changes conflict, and preserve the pre-release adapter descriptor.
- [x] `src/Hexalith.Agents.Server/Application/Agents/{EventStoreAgentAdministrationOperations,AgentActivationProviderRevalidation}.cs` and focused tests -- keep absent/not-created/foreign/older projections authorized/not-dispatched; revalidate exact N normally; dispatch newer same-Agent projections with retained identity/N and fail-closed verdicts without dependency reads.
- [x] Split-provider HTTP/admission and aggregate tests plus `eng/verify-story-5.2.ps1` -- prove normal execution, `Valid`-to-fail-closed verdict replay with one domain execution, changed payload/version conflict, never-admitted stale rejection, direct forgery rejection, missing composition failure, and the full matrix.

**Acceptance Criteria:**
- Given the platform gateway explicitly registers `Hexalith.Agents.EventStore`, when the allow-listed Agents Dapr caller submits a live keyed setup command, then central admission resolves exactly one adapter before the independently composed Agents domain endpoint executes it.
- Given the same key, target, semantic payload, administrator authorization, and activation version, when a submission is retried with different live dependency evidence, then EventStore replays the original outcome; changing payload or activation version conflicts and no second event is persisted.
- Given an applied/no-op/rejected/unverifiable result or projection lag, when the Agents API and UI handle it, then the canonical receipt-derived outcome follows the matrix without false confirmation or infrastructure disclosure.
- Given activation from projected version N, when aggregate state is not N, then activation does not occur; an unresolved retry continues to use N until the user abandons it.
- Given the integration registration or authenticated Agents Dapr identity is absent, when a reserved-key setup command is submitted, then it fails closed before domain execution.
- Given activation retains projected version N, when revalidation loads no projection or a not-created, foreign, or older projection, then no dependency resolver or dispatcher is called and `Unavailable` retains the exact retry attempt.
- Given activation retains projected version N and the same-Agent projection is newer, when the exact attempt is retried, then no dependency resolver is called and a fail-closed envelope with the retained key/payload/N reaches EventStore; an admitted equivalent replays its original receipt without a second domain execution, while a never-admitted command cannot activate.

###### Review Findings

Code review of Group 1 (Domain + Contracts), 2026-09-14. Four layers, none failed.

**Decision needed**

- [x] [Review][Decision] No-op `ResultPayload` is dropped by `AggregateActor`, so `AlreadyApplied` is unreachable end to end — `AgentSetupDomainResult.AlreadyApplied` always passes `[]`, so `DomainResult.IsNoOp` (`DomainResult.cs:54`) is true and `AggregateActor.cs:1082` calls `CompleteTerminalAsync` without the optional `resultPayload:` argument that the eventful branch at `:1358` does pass. `TryParseSetupResult` then fails and every no-op returns `UnableToVerify`. Worse, the idempotency record stores the null payload, so the exact-key retry the UI is built around replays that null forever and can never resolve. All four review layers found this independently. Defeats the frozen matrix no-op row and AC2. The fix belongs in `references/Hexalith.EventStore`, a separate repository boundary, so it cannot land in this story's commit.
- [x] [Review][Decision] A domain rejection cannot be distinguished from a missing payload — `SubmitCommandResponse` carries only `CorrelationId`, `ResultPayload` and `MessageId`; rejection detail lives in `CommandStatusRecord.RejectionEventType`, which Agents never reads. `EventStoreAgentAdministrationOperations.cs:320` has no rejection branch, so a rejected `ActivateAgent` or duplicate `CreateAgent` surfaces as retryable `UnableToVerify` instead of the terminal mapped failure the frozen matrix requires. The only conflict test (`EventStoreAgentAdministrationOperationsTests.cs:272`) simulates an HTTP-level `EventStoreGatewayException(409)`, not a domain rejection, so nothing covers this seam. Resolution depends on the intended EventStore rejection contract.
- [x] [Review][Decision] Every accepted write now reports `AuthoritativePending`, including no-ops — baseline `599208d` returned `AgentSetupTruthState.Submitted` at this call site; HEAD returns `AuthoritativePending` for all accepted writes (`EventStoreAgentAdministrationOperations.cs:337`). The enum's own doc defines that as "the projected read model has not caught up", which is false for a no-op where no event was appended. This changes the value of an existing V1 field rather than only adding fields, and no contract test pins it. The correct value for the no-op case is a product call.
- [x] [Review][Decision] `AgentCommandAcceptance` ships two enum encodings in one JSON object — `AgentSetupWriteEffect` carries `[JsonConverter(typeof(JsonStringEnumConverter))]`; `AgentSetupTruthState` does not. The diff's own tests prove it: `AgentOperationContractsTests.cs:83` serializes with no options, and the legacy fixture at `:92` pins `"TruthState":1` while `Effect` serializes as `"Applied"`. Both fields cross the HTTP boundary in the same packable record. Either fix changes the wire format for deployed clients.
- [x] [Review][Decision] `AgentSetupWriteResult.Submitted(acceptance)` accepts unverified evidence, and a supported path reaches it — the diff's own `LegacyAgentCommandAcceptanceDeserializesWithUnknownEffectAndNoTargetVersion` test establishes `Effect = Unknown, TargetConfigurationVersion = null` as a supported deserialization outcome, and `AgentsClientSetupGateway.WriteAsync` calls `Submitted(acceptance)` on any `IsSuccess` without checking either field. It is rescued only downstream in one consumer (`AgentConfiguration.razor:392`), so the contract-level invariant lives in exactly one caller and a second will diverge. This supersedes the two prior triage rows that rejected it as reachable only by "a custom gateway bypassing the trusted boundary" — that refutation is contradicted by the new test.
- [x] [Review][Decision] New members on string-serialized enums break older deployed clients — `AgentOperationErrorCode.UnableToVerify` and the new `AgentOperationStatus` member are added to enums using a plain `JsonStringEnumConverter`, which throws `JsonException` on an unrecognized name instead of degrading to the documented `Unknown = 0` sentinel. This is the compatibility guarantee the spec names under **Always**. A tolerant converter is a public contract change.

**Patch**

- [x] [Review][Patch] No test drives the result payload through a real command pipeline [test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs:38]
- [x] [Review][Patch] Result-payload wire format is duplicated across assemblies with no shared constant or round-trip test [src/Hexalith.Agents/Agent/AgentSetupDomainResult.cs:23]
- [x] [Review][Patch] Stale `<param name="status">The non-submitted outcome.</param>` doc after three non-submitted statuses became legal [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteResult.cs:52]
- [x] [Review][Patch] Table tests assert inside `foreach`, so the first failing command hides the rest; use `[Theory]` with `MemberData` [test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs:38]
- [x] [Review][Patch] `using System.Text.Json.Serialization;` ordered after a project using, violating `.editorconfig:49`; plus a redundant `using System.Collections.Generic;` under `ImplicitUsings` [src/Hexalith.Agents.Contracts/Operations/AgentCommandAcceptance.cs:1]

**Deferred**

- [x] [Review][Defer] Eventful payload is dropped whenever the advisory status read is not `Completed` [references/Hexalith.EventStore/src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs:538] — deferred: pre-existing, deliberate and separately tested EventStore gating, in a different repository boundary. This story's fail-closed correlation is what makes it operator-visible: a write that genuinely appended its event is reported as `UnableToVerify` when the advisory status write has not landed by the time it is read.

**Rejected**

- `AgentOperationOptions` documents a ULID requirement no code enforces — `false`. The guard exists immediately after the cited line: `EventStoreAgentAdministrationOperations.cs:281` runs `IsCanonicalUlid(messageId)` and returns `ValidationFailed`, with `:272` doing the same for the correlation id. Tests at `:359-391` cover both, including parseable-but-non-canonical values.
- `AgentsClientProviderCatalogGateway.ToWriteStatus` mislabels `UnableToVerify` as `Unavailable` — `false`. `ProviderCatalogAdministrationOrchestrator` never produces `UnableToVerify`, so that status cannot reach the catalog mapping. Raised by two layers and refuted by a third; the latent divergence only matters if catalog writes later adopt the same correlation.
- `AgentSetupWriteResult.Failed` accepts `Submitted`/`AlreadyApplied`/`AwaitingProjection` — `low`. No production caller passes a success-like status to `Failed`, and the fix adds an invariant branch for a path the implementation never exercises. Consistent with the two prior triage rows.
- `AgentSetupDomainResult.Applied` drops the empty-events guard and does not validate the version — `low`. Every current caller supplies a non-empty event list and a positive version, and the fix adds guards to an internal factory for a case not reachable today.
- `AlreadyApplied` returned while the projection still lags renders stale setup as confirmed — `false` in the sense that matters: the frozen I/O matrix explicitly requires a no-op to complete without polling ("Never poll for an unreachable version"). Changing it means editing the approved intent, which triage does not do.

---

Code review of Group 2 (Contracts + Domain, `599208d..eeb4f8f`), 2026-09-14, round 2. Four layers, none failed. The readiness gate passed for every selected project and File List path.

**Patch**

- [x] [Review][Patch] `UnknownFallbackEnumConverter` is bypassed wherever the server builds its own `JsonSerializerOptions` — STJ resolves `options.Converters` *before* a type-level `[JsonConverter]`, verified empirically on .NET 10 (`"Nope"` degrades to `Unknown` with the attribute alone, throws `JsonException` when `JsonStringEnumConverter` is in `Converters`). `AgentSetupView.TruthState` — the read model this story adds — round-trips through `AgentSetupQueryHandlerBase._jsonOptions` and `AgentSetupProjectionFold._jsonOptions`, both of which register `new JsonStringEnumConverter()`. The `Unknown = 0` degradation adopted to resolve the round-1 decision row therefore does not apply where the setup read model is actually deserialized. Same for `ProviderCatalogQueryHandlerBase.cs:32`, `ProviderCatalogProjectionFold.cs:30`, `AgentInteractionAuditQueryHandlerBase.cs:21`. [src/Hexalith.Agents.Server/Application/Queries/AgentSetupQueryHandlerBase.cs:39]
- [x] [Review][Patch] Five sibling public operation enums keep the throwing converter the change replaced — `AgentReadinessStatus`, `ProviderModelReadinessStatus`, `AgentCallOperationStatus`, `ProposalOperationStatus`, `AuditAvailabilityStatus` all document `Unknown = 0`, are each the `T` of an `AgentOperationResult<T>` on the same endpoints, and still throw on an unrecognized name. `UnrecognizedOperationEnumValuesDegradeToUnknownInsteadOfThrowing` asserts degradation for four types only and does not iterate the `enumTypes` array the sibling test uses. Exclude `AgentInspectionStatus` — its zero is `Success = 0`, so the fallback would fail open. [src/Hexalith.Agents.Contracts/Operations/AgentReadinessStatus.cs:6]
- [x] [Review][Patch] The new converter is more permissive than the reader written beside it in the same change — `Enum.TryParse` accepts comma-delimited name lists on a non-Flags enum, so `"Applied, AlreadyApplied"` yields undefined ordinal 3 (verified). `TryParseSetupResult` already guards exactly this with an `Enum.GetName(effect) == effectName` round-trip; the converter does not. Also: object/array/bool tokens still throw `JsonException` despite the type's summary promising degradation (verified), and `"1"` degrades while a bare `1` is accepted. [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:32]
- [x] [Review][Patch] Case-sensitivity narrowing on two already-shipped enums — `AgentOperationStatus` and `AgentOperationErrorCode` moved from the case-insensitive `JsonStringEnumConverter` to `ignoreCase: false`, so a differently-cased name now degrades to `Unknown` instead of parsing (verified both behaviors). It fails closed, but it is an unannounced narrowing shipped under a compatibility change and no test covers either direction. [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:39]
- [x] [Review][Patch] `AgentSetupTruthState`'s own XML doc contradicts the approved no-op mapping — the enum states `ProjectionConfirmed` "means the projected read model has caught up" and that it is the only evidence "that the durable read model reflects the change", while the approved behaviour maps an `AlreadyApplied` receipt to `ProjectionConfirmed` without reading the projection. The behaviour is settled by the frozen matrix; the doc in the packable assembly is not. [src/Hexalith.Agents.Contracts/Agent/AgentSetupTruthState.cs:15]
- [x] [Review][Patch] `AgentSetupWriteResult.Submitted`'s doc is stale after the factory gained a second outcome — it can now return `AgentSetupWriteStatus.AlreadyApplied` while `<returns>A submitted result.</returns>` is unchanged, and the record summary claims these outcomes "retain verified acceptance evidence" although the factory verifies nothing (the guard is in `AgentsClientSetupGateway.WriteAsync`). [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteResult.cs:30]
- [x] [Review][Patch] Redundant usings reintroduced under `ImplicitUsings` — the same round's patch list removed exactly this defect from `AgentCommandAcceptance.cs`. [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:1], [test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs:1]
- [x] [Review][Patch] The new `UnableToVerify` error message is executed but never asserted — deleting the arm makes every unverifiable write fall to the generic "The operation failed." with no test failing; the server tests read `.Code`, never `.Message`, and `Operation_error_factory_uses_safe_messages` covers `Unavailable` alone. [src/Hexalith.Agents.Contracts/Operations/AgentOperationError.cs:34]
- [x] [Review][Patch] New contract tests pin a serialization shape that is not the transport shape — they use default options (PascalCase) while the route uses `JsonSerializerDefaults.Web` (camelCase), so "the legacy payload still round-trips" is proven against a fixture no deployed peer emits. [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:83]
- [x] [Review][Patch] The round-trip half of round-1's shared-constant patch is still open — `AgentSetupResultPayload` landed, but `AssertPayload` asserts the literals `"effect"`/`"configurationVersion"` and the server tests hand-build `new { effect, configurationVersion }`; no test feeds a real `AgentSetupDomainResult.ResultPayload` into `TryParseSetupResult`. [test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs:302]

**Deferred**

- [x] [Review][Defer] The idempotency key is not bound to the payload it was first used with [src/Hexalith.Agents.Contracts/Operations/AgentOperationOptions.cs:17] — deferred: maybe-false, would be medium if true. `AgentOperationOptions` documents "An exact retry must reuse the same correlation ID, idempotency key, and payload", but nothing in this chunk enforces the payload half; a retry with the same key and a changed payload could be shown the first command's effect and version. Settled by inspecting EventStore's idempotency-record handling in `references/Hexalith.EventStore` for whether a replayed key with a different payload is rejected.
- [x] [Review][Defer] Caller-supplied `CorrelationId` is echoed on read paths without canonical-ULID validation [src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs:210] — deferred: maybe-false, would be medium if true. The write paths validate via `IsCanonicalUlid`; the cited read paths are outside this chunk. Settled by the Group 3 (Server) chunk review.
- [x] [Review][Defer] `AgentSetupWriteStatus` reserves zero for `Submitted` rather than `Unknown` [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteStatus.cs:8] — deferred: pre-existing. `Submitted = 0` was already declared inside `AgentSetupWriteResult.cs` at `baseline_commit`; this round only split the enum into its own file (per the one-type-per-file rule) and appended three members. It is UI-internal — the client gateway maps into it and it never crosses HTTP — so the fail-open default is not currently reachable from a wire payload.

**Rejected**

- `AgentSetupTruthState`'s ordinal-to-name wire change is an unflagged V1 break — previously decided. The break is real (verified: no global enum converter is registered for HTTP, so it previously emitted `2`), but round 1's decision row "AgentCommandAcceptance ships two enum encodings in one JSON object" was resolved by adopting one name-based encoding. Reverting it would undo an approved decision.
- `AlreadyApplied` renders a possibly-stale projection as confirmed — `false` in the sense that matters. The frozen I/O matrix's no-op row requires "Stop and render localized no-change outcome / Never poll for an unreachable version". Fixing it means editing the approved intent. Raised and rejected on these grounds in both prior rounds; the documentation half is kept as a patch above.
- `AgentsClientProviderCatalogGateway.ToWriteStatus` mislabels `UnableToVerify` as `Unavailable` — `false`. Verified: `EventStoreProviderCatalogOperations` returns only `NotAuthorized`, `Unavailable`, `ValidationFailed` and `Conflict`, so the arm is unreachable. The three `Agents.ProviderCatalog.Write.Status.*` strings added in en and fr exist only to satisfy a pre-existing test loop over every non-`Submitted` member. Carries round 1's identical refutation.
- `AgentSetupDomainResult.Applied` accepts an empty event list or a non-positive version — `low`. All 12 internal callers supply a non-empty list and a positive version, and `EveryEventfulSetupHandlerCarriesAppliedEffectAndItsEmittedVersion` pins both for every one of them. Rejected on the same grounds in the two prior rounds.
- `AgentSetupWriteResult.Submitted`/`Failed` accept states their docs forbid — `low`. `AgentsClientSetupGateway.WriteAsync` converts `Effect = Unknown` or a null target to `UnableToVerify` before constructing the result, verified at the only caller. The fix adds invariant branches for public-factory misuse no production path performs. Rejected in both prior rounds; the stale-doc half is kept as a patch above.
- Repeating `state.ConfigurationVersion + 1` at 12 call sites duplicates the version source of truth — `low`. The drift risk is real, but `EveryEventfulSetupHandlerCarriesAppliedEffectAndItsEmittedVersion` asserts payload version equals emitted event version for all 12 handlers, so drift in any existing handler fails the suite. Removing the duplication needs an event-level version interface — more than a direct correction.
- `AgentCommandAcceptance`'s non-disclosure summary is contradicted by `TargetConfigurationVersion` — `false`. `AgentSetupView.ConfigurationVersion` already exposes the same domain value publicly, from the same assembly, on the same endpoints; the summary's "revision" refers to the EventStore stream revision, which a domain configuration version is not.
- The converter loses round-trip fidelity for relayed unknown ordinals — `false`. Agents produces these values; no path re-emits a deserialized third-party status.
- `UnknownFallbackEnumConverter` lacks `ReadAsPropertyName`/`WriteAsPropertyName`, ignores `options`, and can emit JSON `null` — `low`. Verified that no enum-keyed dictionary exists for these types and that every one of them has a named zero member, so the null-write path is unreachable. The fix adds overrides for unused paths.
- Deferred gateways returning `Unavailable` now under-claim, since its doc no longer promises "nothing was mutated" — `low`. The weakened wording errs fail-closed; a distinct `NotBound` status adds public surface for no user-visible gain.
- `ProviderCatalogWriteResult`'s docs assert an invariant the shared enum no longer carries — `low`. The doc remains accurate for `ProviderCatalogWriteResult` itself, whose `Submitted` factory only ever yields `Submitted`; only the shared enum widened, and the fix edits a Story 5.3 type outside this chunk.
- `AgentSetupResultPayload` adds public API outside the spec's Code Map — `low`, and it is the accepted resolution of round 1's shared-constant patch; the fix would edit the spec under review.

---

Code review of the whole story (`599208d..HEAD`, plus EventStore submodule commit `555c9047`), 2026-09-15, round 4. Sixteen layer runs across four file groups (Contracts, Domain+Server+EventStore, UI, tooling+docs); none failed.

**Decision needed — all five resolved by the product owner, 2026-09-15**

| Finding | Resolution |
| --- | --- |
| EventStore no-op `ResultPayload` fix absent from the shipped package | Add a version floor **and** the missing ledger row. A fail-closed check must assert `HexalithEventStoreVersion` is at least the release containing the `AggregateActor` forwarding fix, so the story stays red until the package ships — matching how the domain-rejection reader is already handled. Routed to `patch`. |
| ULID-only identity rule is an undeclared breaking change | Accept the break — it is what `hexalith-state-instructions.md` mandates — but declare it: endpoint metadata / problem-detail shape so a caller learns why, plus a migration note for identities already in flight. Routed to `patch`. |
| A no-op claims `ProjectionConfirmed` with no read performed | Keep as approved. The frozen matrix requires the no-op to terminate without polling, and `AgentSetupTruthState`'s remarks already carry the caveat that the stage is not, on its own, proof a read was performed. The concurrency window is narrow and documented. Rejected — no change. |
| Two unexplained submodule bumps and a permanent `NuGetAudit=false` pin | Both intended. Keep them and record the rationale (FrontComposer is tied to the `bunit` 2.10.3 → 2.11.3 move) plus the specific NuGet advisory being suppressed, as `hexalith-llm-instructions.md:264-268` requires. Routed to `patch`. |
| The command-status seam may be unreachable through the live gateway | Defer pending a production-like topology run. The seam is already deferred-unbound, so nothing ships either way; decide once Story 5.6's host fixture exists. Routed to `defer`, recorded unverified at `medium`. |

**Patch (from resolved decisions)**

- [x] [Review][Patch] Gate the story on an EventStore package version floor, and record the no-op payload dependency — assert `HexalithEventStoreVersion` is at least the release containing `AggregateActor`'s no-op `resultPayload:` forwarding (a Server test or an `eng/verify-story-5.2.ps1` tripwire, in the style of the existing `$liveBindings` checks), and add the matching `../../../deferred-work.md` row. Today the ledger discloses the package-release dependency for `IEventStoreGatewayClient.GetCommandStatusAsync` only, and the sprint-status note presents the no-op fix as landed. [references/Hexalith.Builds/Props/Directory.Packages.props:8]
- [x] [Review][Patch] Declare the canonical-ULID requirement at the public boundary — add endpoint metadata and a problem-detail shape so a caller that sends a GUID-shaped `Idempotency-Key` or `X-Correlation-ID` learns why it was refused, and record a migration note for identities minted by the previous `Guid.ToString("n")` factory that may still be in flight. [src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs:65]
- [x] [Review][Patch] Record the ride-along rationale — document why `references/Hexalith.Conversations` and `references/Hexalith.FrontComposer` advance in this story's commit (the latter tied to `bunit` 2.10.3 → 2.11.3 in `Directory.Packages.props`), and name the specific NuGet advisory that `-p:NuGetAudit=false` suppresses in both recorded verification lanes. [Directory.Packages.props:1]

**Decision-needed items originally filed**

- [x] [Review][Decision] The EventStore no-op `ResultPayload` fix is absent from every build that ships — 28 pins `HexalithEventStoreVersion` at `3.104.0`, while the submodule pointer `555c9047` is `v3.104.0-11-g555c9047`, i.e. eleven commits past that release. Every CI job and the Release lane build with `-p:UseHexalithProjectReferences=false`, so they consume package `3.104.0`, whose `AggregateActor` no-op branch still omits `resultPayload:`. In the shipped artifact `receipt.ResultPayload` is null, `TryParseSetupResult` fails, and every no-op setup write reports `UnableToVerify` — the round-1 blocker this story records as resolved, and the frozen matrix's entire no-op row. The then-current suite passed because tests reaching that path supplied the payload from an NSubstitute fake gateway; no test drove the real actor. `../../../deferred-work.md` recorded the package-release dependency for the domain-rejection reader only, and the sprint-status note presented the no-op fix as landed. Choose: gate the story on a version floor, add the missing ledger row, or hold the story until the package ships.
- [x] [Review][Decision] The ULID-only identity rule is an undeclared breaking change for callers — `EventStoreAgentAdministrationOperations.WriteAsync` now returns `ValidationFailed` for any `Idempotency-Key` or `X-Correlation-ID` that is not a canonical 26-character ULID, including GUID-shaped keys and the `Guid.ToString("n")` ids the previous `AgentCommandIdentityFactory` itself minted. Nothing at the endpoint declares the constraint (no OpenAPI metadata, no problem detail), and there is no migration note for identities already in flight. Accept the hard break or add a compatibility window.
- [x] [Review][Decision] A no-op claims `ProjectionConfirmed` with no read performed — `EventStoreAgentAdministrationOperations.cs:356-357` maps `AlreadyApplied` to `ProjectionConfirmed`. The version an `AlreadyApplied` receipt reports is the aggregate's *current* version, which a concurrent `Applied` write may have produced and the projection may not have reached; the UI then stops polling and renders the pre-write projection under a confirmed label. Round 1 approved this mapping and `AgentSetupTruthState`'s remarks carry the caveat, so reversing it is the owner's call: keep as approved, or confirm the reported version against the read model before claiming the stronger stage.
- [x] [Review][Decision] Two submodule pointers move with no accounting, and `NuGetAudit` is disabled in both recorded verification lanes — 30 advances nine commits (including a `feat/story-7-1-release-owner-authority-v2` merge) and `references/Hexalith.FrontComposer` three; only the EventStore bump is explained anywhere. Separately, `-p:NuGetAudit=false` is now baked into both documented acceptance commands, while `hexalith-llm-instructions.md:264-268` sanctions that pin only as a triage-time fallback with the blocker recorded separately — no document records which advisory is suppressed. Confirm both are intended, or revert.
- [x] [Review][Decision] The command-status seam may be unreachable through the live gateway — `SubmitCommandHandler` calls `ThrowDeterministicFailure` for every `!Accepted` result, so a domain rejection throws `DomainCommandRejectedException` (HTTP 409 or 422) and is already mapped by the existing dispatch `try/catch` to `Conflict`/`ValidationFailed`; an accepted-but-payload-less receipt may therefore never carry a rejection. The new test fabricates that shape rather than producing it. If confirmed, `IAgentCommandStatusReader`, `GetCommandStatusAsync` and the `Rejected` branch are public surface added to a shared technical module for a path the pipeline never produces — against the frozen **Never** ("add command-status/sequence machinery when existing result-payload/idempotency facilities suffice"). Settling it needs a production-like topology run.

**Patch**

- [x] [Review][Patch] The deferred status reader can never be replaced in the shipped host — `Program.cs:51` registers it with `AddSingleton`, and `AddAgentSetupServices` (called at `Program.cs:211`) uses `TryAddSingleton`, so the `TryAdd` is a permanent no-op and a live reader added there the same way would silently lose to the deferred one. The comment claims the inverse, and the dispatcher in the same method already uses the pattern that works (`RemoveAll` then `AddSingleton`). The documented "going live is a single registration change" is false as written. [src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs:51]
- [x] [Review][Patch] The status read sits outside the dispatch `try`/`catch` and escapes as an unhandled exception — the `catch (Exception ...) => AgentCommandDispatchFailure.Map(exception)` block closes at `:311`; the `await _statusReader.WasRejectedAsync(...)` call is not covered by it and nothing at the call site catches. The documented live binding wraps `EventStoreGatewayClient.GetCommandStatusAsync`, which throws `EventStoreGatewayException` on a non-success response and `ArgumentException` on a blank id, turning a merely-unverifiable write into a 500 instead of failing closed. The adjacent `TryParseSetupResult` comment reasons about this exact hazard for JSON parsing one line below. No test stubs the reader to throw. [src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs:339]
- [x] [Review][Patch] `AgentSetupWriteEffect` — the story's own new wire enum — is outside every compatibility guard — `DiscoverPublicUnknownSentinelEnums` seeds `typeof(AgentSetupResult)` plus enums in `...Contracts.Operations`; `AgentSetupWriteEffect` lives in `...Contracts.Agent` and is reachable only through `AgentCommandAcceptance`, a record that is never enqueued. The discovered set excluded it, so none of the degradation/ordinal/case theories ran on it. Demonstrated: replacing its attribute with the throwing `JsonStringEnumConverter` left the entire suite passing. The file's own comment at `:254` names its members, so the suite reads as if it covers it. Seed the walk with `AgentCommandAcceptance`. [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:117]
- [x] [Review][Patch] The guard's documented namespace exclusion never runs — `_publicOperationEnumTypes` (`:97`) initializes before `_deferredEnumNamespaces` (`:102`), and C# runs static field initializers in textual order, so `DiscoverPublicUnknownSentinelEnums` reads `null`; `string[].Contains` binds to the span overload and a null array becomes an empty span, so the exclusion silently does nothing. Harmless today, but one field-type change (`List<string>`, `ImmutableArray<string>`) turns it into a type-initializer throw that fails the whole Contracts suite. Move the declaration above. [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:97]
- [x] [Review][Patch] Nothing enforces the converter's own stated precondition — `UnknownFallbackEnumConverter<TEnum>` documents "Its zero value must be the `Unknown` sentinel" but constrains only `where TEnum : struct, Enum` and returns bare `default` on every unrecognized token, and the factory never checks that the attribute's generic argument names its own declaring enum. Applied to an enum whose zero is `Success` (the spec names `AgentInspectionStatus` for exactly this reason) every unrecognized value would degrade to *success* — fail open — and the discovery filter's `"Unknown"`-zero test would hide it. An assembly-wide fact (every enum declaring the converter has zero named `Unknown`, and `T` equals the declaring type) is a few lines and passes today. [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:20]
- [x] [Review][Patch] The readiness gate's baseline half is author-declared with no ancestry check — `resolve_baseline_commit` verifies only that the value resolves to *a* commit, never that it is an ancestor of HEAD or that it precedes the story's work, and a missing key silently falls back to the old git-status-only comparison. Demonstrated on this repo: declaring `baseline_commit: 9b0fb51` shrinks the change set from 90 paths to 36, and a File List trimmed to those 36 passes with exact bidirectional equality. This contradicts the change's own "no exclusions, no bypass" claim, on the gate that blocks every code review in the repo. Add a `git merge-base --is-ancestor` check. [tools/check-story-review-readiness.py:748]
- [x] [Review][Patch] The verifier's zero-test guard is per-gate, not per-class, and swallows failure output — `Invoke-TestClasses` sums every `Total:\s*(\d+)` match across the whole run into one `$executed` and requires only `> 0`, but four of six gates pass multiple `-class` selectors (3, 5, 2, 2), so renaming or deleting one class still leaves the summary non-zero and the gate passes — the silent-no-op the change claims to close. Only the two single-class gates get the protection that was probed. Separately, with `$ErrorActionPreference = 'Stop'` and `$PSNativeCommandUseErrorActionPreference = $true` (`:25-26`), `$output = & dotnet @arguments` throws at the assignment on a non-zero exit, so the echo loop and the `throw "Gate '...' failed"` message never run: a failing focused suite now prints nothing where `Invoke-Gate` streamed live. Also note `Total:` includes skipped and not-run tests. [eng/verify-story-5.2.ps1:156]
- [x] [Review][Patch] The new readiness-gate tooling tests are executed by nothing — 34 adds 51 passing tests, but no CI job, no `eng/*.ps1`, and not this story's own `## Verification` commands invoke them (the gate's original spec does list the command). Deleting the `changed |= git_diff_paths(...)` union or restoring three-dot semantics keeps CI green, keeps all three verifiers green, and keeps the pre-review gate green — so the fail-closed File-List gate can regress to fail-open with no automated signal. Add a `tooling-tests` job. [.github/workflows/ci.yml:1]
- [x] [Review][Patch] The write-recovery live region is created together with its first message and wraps its own buttons — the whole `role="status" aria-live="polite"` container sits inside `@if (_pendingWrite is { } pending)`, so the region is inserted at the same render as its content and is routinely not announced; it omits `aria-atomic`, and Refresh/Retry/Abandon sit inside it, so every status change re-announces the button labels. The repo's own `ProposalTransitionAnnouncer.razor` does it correctly: a persistent `<section role aria-live aria-atomic="true">` with only the message conditional. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:27]
- [x] [Review][Patch] A catch-up read that returns no `Setup` strands the attempt on transient copy and hides Refresh — when `RefreshAfterWriteAsync` returns `Unknown` (the read produced `NotAuthorized`/`NotFound`/`Unavailable`), `ExecuteAttemptAsync` handles only `ProjectionConfirmed` and `AuthoritativePending`, so `_pendingWrite` stays the original `Submitted` result and the page keeps showing "Change submitted. Re-reading the projected setup to confirm it." for a re-read that has stopped. The markup gates Refresh on `pending.Status == AwaitingProjection`, so it is hidden even though the acceptance and target version are both present — a *thrown* read keeps Refresh via `RetainedAwaitingProjection`, a *failed-result* read does not. The code comment at `:477-480` says Refresh "is gated on a known target version"; the markup gates it on status. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:386]
- [x] [Review][Patch] `SubmitConfigurationAsync` destroys the instructions draft before the submit can be refused — `_instructionsDraft = string.Empty;` runs before `SubmitAsync`, which has a second early-return (`_activeAttempt is not null`); on that path the typed instructions are discarded with no write attempted and no message. After any terminal failure the attempt is cleared, the draft is empty, and the Submit button is disabled by `string.IsNullOrWhiteSpace(_instructionsDraft)`, so the administrator must retype the whole instruction text. Abandon is lossy the same way — the exact payload exists only inside the attempt closure. Clear the draft only once `SubmitAsync` has taken ownership. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:315]
- [x] [Review][Patch] Five verification gaps where deleting the guard leaves every test green — (a) dropping `identityVerified &&` from the status-read branch passes everything, because the two identity-mismatch cases leave `_statusReader` unstubbed (NSubstitute returns `null`) and the two stubbed cases already match; this guard is also what keeps the `receipt!.MessageId!` force-unwrap safe. (b) Only `DisableAsync` asserts option forwarding; changing `UpdateConfigurationAsync` to pass a fresh `AgentOperationOptions` passes the whole suite and silently removes the exact-retry guarantee for the highest-stakes write. (c) Deleting `role`/`aria-live` from the recovery region leaves all 1067 UI tests green. (d) Removing the `IsTerminalWriteFailure` branch passes both tests that drive a terminal rejection — they assert only the status text, never that the page is usable again. (e) `GetCommandStatusAsync`, `CommandStatusPath` and `CommandStatusQueryResponse.IsRejected` ship with no executing test in either repository. [test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs:430]
- [x] [Review][Patch] `ServerSerializationConformanceTests` is narrower than its own remarks claim — it scans only static fields of the Server assembly, so an options bag built inline, held in an instance field, or living in Contracts/Client/UI escapes it, yet the remarks assert it "covers options bags added after this story as well". It is also purely structural: nothing asserts that an unrecognized enum string actually degrades to `Unknown` through one of the five bags, so a regression inside `UnknownFallbackEnumConverterFactory.DeclaredConverterType` keeps it green. [test/Hexalith.Agents.Server.Tests/ServerSerializationConformanceTests.cs:36]
- [x] [Review][Patch] Read paths echo unvalidated caller-supplied correlation ids, including to unauthorized callers — `ReadSetupAsync` passes `options?.CorrelationId` verbatim into every return including the `NotAuthorized` branch, and `OutOfScope` does the same, while the write path in the same class was hardened this round and nulls a non-canonical value on denial (pinned by `Authorization_precedes_even_invalid_caller_metadata`). This is the round-2 deferred row explicitly routed to "the Group 3 (Server) chunk review" and it is still open. [src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs:222]
- [x] [Review][Patch] The new deferred-work entries use a third, key-less format the sweep cannot close — the two `## Deferred from: code review …` sections are free-prose bullets with no `source_spec:`, no `summary:`/`evidence:`, and no `status:`, unlike the five `### DW-N:` blocks and the existing `- source_spec:` bullets. `bmad-loop-sweep` keys on `status: open`, so these entries — including the domain-rejection binding row that the `Rejected` mapping depends on — can never be swept, closed, or referenced. [_bmad-output/initiative-agents/deferred-work.md:108]
- [x] [Review][Patch] The ledger names an enum that round 3 already fixed — the entry says "`OperationalStatusInspectionStatus` still declares the throwing `JsonStringEnumConverter`", but the type now declares `UnknownFallbackEnumConverter<OperationalStatusInspectionStatus>`. A future sweep would fix a solved enum and miss the ones that still throw. [_bmad-output/initiative-agents/deferred-work.md:166]
- [x] [Review][Patch] `AgentSetupDomainResult` bypasses the invariants `DomainResult` enforces — it calls `base(events)` directly, skipping `DomainResult.Success`'s "requires at least one event" guard, and neither factory validates `configurationVersion`. The boundary reader fails closed on `configurationVersion <= 0` and on an `Applied` result with no events, so a mis-constructed result degrades every write to `UnableToVerify` at run time with nothing at the point of construction to catch it. [src/Hexalith.Agents/Agent/AgentSetupDomainResult.cs:36]
- [x] [Review][Patch] `AgentsClientProviderCatalogGateway.ToWriteStatus` never got the `UnableToVerify` arm its sibling received — an unverifiable catalog write would render as "the catalog write path is unavailable", whose contract text is "nothing was mutated", the exact false claim `UnableToVerify` was introduced to avoid. Latent today (catalog operations emit only `NotAuthorized`/`Unavailable`), which is also why the three new `Agents.ProviderCatalog.Write.Status.*` strings are unreachable. [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientProviderCatalogGateway.cs:84]
- [x] [Review][Patch] Documentation contradicted by the code beside it, plus three mechanical slips — (a) `AgentSetupWriteResult.TruthState`'s summary still says "(never a projection claim)" while `Submitted(...)` now returns an `AlreadyApplied` result whose acceptance carries `ProjectionConfirmed`. (b) `RefreshAfterWriteAsync`'s `applyAuthoritativeDrafts = true` default is never taken by either call site and is the opposite of actual behaviour. (c) `UnknownFallbackEnumConverter.FromName`'s remark claims parity with "the result-payload reader at the operations boundary", but that reader uses `ignoreCase: false`/`Ordinal` while the converter uses `ignoreCase: true`/`OrdinalIgnoreCase`. (d) `IAgentCommandStatusReader.cs` and `DeferredAgentCommandStatusReader.cs` reintroduce `using System.Threading;`/`System.Threading.Tasks;` under `ImplicitUsings` — the defect round 2 removed twice, while this same diff removes `using System;` from a sibling for that reason. (e) `FakeEventStoreGatewayClient.CommandStatus` shadows the `CommandStatus` enum in scope, so `CommandStatus.Rejected` inside that class binds to the property. [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteResult.cs:22]
- [x] [Review][Patch] Two small test-infrastructure hazards — `nonZeroNames[0]`/`[1]` are indexed unguarded, so the first `Unknown`-plus-one-member enum added to either walk root turns the MemberData provider into an `IndexOutOfRangeException` rather than a test failure; and `unmanaged_count_claims` scans only within `## Dev Agent Record`, so hand-written counts placed in `### Review Findings` evade the anti-drift rule the gate exists to enforce. [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:261]
- [x] [Review][Patch] The `Unknown = 0` guarantee is prospective only and says so nowhere — `AgentOperationStatus.UnableToVerify` and `AgentOperationErrorCode.UnableToVerify` are appended in the same version that swaps those enums to `UnknownFallbackEnumConverter`, so a consumer compiled against the previous Contracts package still carries the throwing converter and fails wholesale on the first response carrying `"UnableToVerify"`. Record the limitation in the converter's remarks. [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:8]

**Deferred**

- [x] [Review][Defer] `Rejected`/`Blocked` map to `Unavailable` in the UI gateway and are not terminal, so a rejected write offers an infinite retry of the same idempotency key [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientSetupGateway.cs:138] — deferred: already recorded in `../../../deferred-work.md` and correctly tied to the single registration change that binds the live reader.
- [x] [Review][Defer] Provider-catalog writes keep the old unverifiable acceptance shape and skip ULID validation [src/Hexalith.Agents.Server/Application/Agents/EventStoreProviderCatalogOperations.cs:199] — deferred: `ProviderCatalogAdministrationOrchestrator` now carries the receipt but the operations layer discards it, reports `Submitted` with no effect or version, never verifies receipt identity, and accepts any caller string as the command message id. Completing it is Story 5.3's slice.
- [x] [Review][Defer] `eng/verify-story-5.3.ps1` still selects its focused and composition gates with `--filter`, which exits 0 on zero matches [eng/verify-story-5.3.ps1:36] — deferred: pre-existing, in a script this change did not touch; probed directly (`--filter 'FullyQualifiedName~NoSuchThingAtAll'` prints "No test matches" and exits 0).
- [x] [Review][Defer] Every write outcome code returns HTTP 200 with a failure body, and `SendWriteAsync` only calls `EnsureSuccessStatusCode()` [src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs:65] — deferred: pre-existing module-wide pattern, not introduced here.
- [x] [Review][Defer] After a write, authoritative drafts are never re-applied, so a concurrent administrator's `DisplayName`/`Description` change never surfaces while the page renders `ProjectionConfirmed` [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:375] — deferred: `maybe-false` at `medium`; whether a draft-divergence signal is wanted is a UX decision, and the change deliberately switched both call sites to `applyAuthoritativeDrafts: false`. What would settle it: a product call on draft-versus-authority precedence.
- [x] [Review][Defer] `AgentSetupWriteStatus` keeps a fail-open `Submitted = 0` with no fallback converter [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteStatus.cs:9] — deferred: already recorded in `../../../deferred-work.md`; confirmed the type is UI-internal and never crosses HTTP, so the fail-open default is unreachable from a wire payload.
- [x] [Review][Defer] The page renders ten sibling titled sections without a `FluentAccordion`, against `hexalith-ux-instructions.md` [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:1] — deferred: pre-existing; this change adds no titled section (the recovery region is an untitled `FluentStack`).
- [x] [Review][Defer] The command-status seam may be unreachable through the live gateway [src/Hexalith.Agents.Server/Ports/IAgentCommandStatusReader.cs:12] — deferred: unverified at `medium` by product-owner decision. `SubmitCommandHandler` calls `ThrowDeterministicFailure` for every `!Accepted` result, so a rejection may never reach Agents as an accepted, payload-less receipt; the payload is also dropped when the advisory status read is not `Completed`, which produces that same shape for a success. What would settle it: a production-like EventStore run establishing whether an accepted, payload-less receipt can ever correspond to a rejection. Story 5.6's host fixture.
- [x] [Review][Defer] `default_runner` can hang for its full 900 s because `subprocess.run(capture_output=True)` waits for stdout EOF rather than child exit [tools/check-story-review-readiness.py:1] — deferred: already in the ledger with the named fix (`MSBUILDDISABLENODEREUSE=1`); the file was edited this round without applying it.

**Rejected**

- `AgentSetupWriteEffect` declares the throwing `JsonStringEnumConverter` — `false`. Both the working tree and the diff that created the file show `[JsonConverter(typeof(UnknownFallbackEnumConverter<AgentSetupWriteEffect>))]`. The real defect is its absence from the *test* discovery walk, filed as a patch above.
- `AgentInspectionStatus` fails open because its zero is `Success` and it carries no fallback converter — `false` as a defect. The exclusion is deliberate, documented in the test file's own comment and in the ledger, precisely because the fallback *would* fail open there.
- `reader.Skip()` throws on a non-final-block streamed payload — `false`. `UnrecognizedEnumPayloads` already covers `{}` and `[]` and passes, and `JsonSerializer` buffers the complete value before invoking a custom converter in streaming mode.
- Seven agent write endpoints never bind `Idempotency-Key`/`X-Correlation-ID` — `false`. Those routes are the `OutOfScope` handlers that return `Unavailable` without dispatching; binding retry headers there would carry no meaning.
- A retry returning `ValidationFailed`/`Conflict` overwrites a retained acceptance — `maybe-false` at `low`. `_pendingWrite = writeResult` is indeed unconditional, but exact-terminal-duplicate replay returns the same terminal result for the same key, so a previously accepted command should replay as accepted. What would settle it: a live-gateway test replaying an accepted key.
- The Implementation Notes misstate the commit range ("committed between `599208d` and `e5857a7`" — 29 of the 90 paths are first touched only in `9b0fb51`/`44d5990`), `review_loop_iteration: 1` contradicts three recorded rounds, round 3 has no `### Review Findings` subsection, and a blank line at `:240` splits the triage log into a headerless second table — all `low`, and every fix edits the spec under review.
- `AgentSetupFreshness` changed its wire encoding from ordinal to name undisclosed — `low`. Real, but the same response already breaks a V1 consumer through the `AgentSetupTruthState` change the spec adjudicated and approved by name, so incremental harm is nil and the fix is a spec edit.
- The story frontmatter says `done` while `../../../archive-v6/sprint-status.yaml` says `review` — not a finding: this workflow's own final step sets both.

###### Review Findings

Code review of the whole story (`599208d..HEAD` working tree, plus EventStore submodule `e8886ec4..ba7ac196` narrowed to the Story 5.2 seam), 2026-09-19, round 9. Twenty layer runs across five file groups (A Contracts, B Domain+Server+EventStore, C UI+Client, D tooling+docs, E EventStore submodule); none failed. The generated readiness evidence passed and the File List was reconciled.

- [x] [Review][Patch] Pull the Provider-Catalog write surface back to its deferred implementation (resolved decision, option B, 2026-09-19) — remove `services.AddScoped<IProviderCatalogOperations, EventStoreProviderCatalogOperations>()` from the gateway-bound block so catalog writes answer `Unavailable` via the existing `UnavailableProviderCatalogOperations` default, and keep `ProjectedProviderCatalogReader` for reads. Rationale: `actor:agentsProviderAdmin` is a colon key no registered policy claims (`AgentsTrustedCommandExtensionPolicy` requires domain `agent` plus one of five setup commands) and the dispatcher always sets `IdempotencyKey`, so `IdempotencyIntentAdapterRegistry.Resolve` finds no adapter for the four catalog commands — the composition would fail with a misattributable gateway 400 the moment Story 5.6 configures a host. Widening the policy and adding catalog adapters is Story 5.3's slice and would commit packable public surface against AD-2's still-unreconciled platform/tenant catalog split (NC-5.3-PLATFORM-CATALOG-SCOPE). Confirm the default `AgentsClient` factory resolves the unavailable catalog ops once the explicit registration is gone. [src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs:82]
- [x] [Review][Patch] Strip colon-namespaced extension keys before a replayed command is re-submitted (resolved decision, option B, 2026-09-19) — filter `archived.Extensions` in `ArchivedCommandExtensions.ToSubmitCommand` so a replay can never carry more authority than an unauthenticated submission, matching how `actor:globalAdmin` is already dropped at the submit boundary. Add a `ReplayControllerTests` case seeding a colon-namespaced key; every existing replay fixture passes `Extensions: null`, which is why this went unnoticed. Re-running the full trust gate on replay was rejected because the replaying principal is a tenant admin over JWT and never the Agents Dapr app, so the Agents policy could never accept and every such command would become permanently un-replayable behind an unexplained 400. NOTE: this lands in the `references/Hexalith.EventStore` submodule — separate commit plus a pointer bump here. Tightening replay authorization itself is recorded as the durable platform design. [references/Hexalith.EventStore/src/Hexalith.EventStore.Server/Commands/ArchivedCommandExtensions.cs:79]
- [x] [Review][Patch] `AgentActivationConfigurationVersionMismatchRejection` has no `Apply` overload, so a persisted stale-activation rejection permanently breaks that aggregate's rehydration — all eleven sibling rejections declare a no-op `Apply` in `AgentState` (lines 332-412) and the class doc states they exist precisely "so a persisted rejection never breaks rehydration". The new one does not. `DomainProcessorStateRehydrator` throws `MissingApplyMethodException` when no Apply resolves (line 257), and `AgentTestData.ApplyAll`'s `default:` arm throws `InvalidOperationException`. The rejection is emitted by `DomainResult.Rejection` on the story's own AC4/AC7 fence path, so the primary new failure mode is the one that bricks the aggregate. [src/Hexalith.Agents/Agent/AgentState.cs:412]
- [x] [Review][Patch] The EventStore package floor is one release below the capability the gate's own message asserts — `$minimumVersion = [Version]'3.105.0'` with the throw text "must include no-op result-payload forwarding, command-status reads, and trusted-extension admission". Verified in the submodule: `src/Hexalith.EventStore/Authorization/ITrustedCommandExtensionPolicy.cs` does not exist in `v3.105.0` and first appears in `v3.106.0`. A catalog regression to `3.105.x` passes the gate whose stated purpose is to stop exactly that. [eng/verify-story-5.2.ps1:41]
- [x] [Review][Patch] The command-status client rejects two 200-OK shapes the gateway is built and tested to return — `IsValidCommandStatus` requires a non-blank `MessageId` ordinally equal to the requested id, but `CommandStatusQueryResponse`'s own param doc says `MessageId` is "null for a legacy record", and `CommandStatusController` deliberately resolves a correlation id to a different message id. Both cases throw `EventStoreGatewayException` (constructed with status code 200). Also: `IsRejected` is documented as the domain-rejected state but `CommandStatus.Rejected` also covers infrastructure rejections, and the contract drops `FailureReason`/`Retryable`. [references/Hexalith.EventStore/src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs:129]
- [x] [Review][Patch] The readiness gate's unmanaged-count detection was narrowed in the same change that hardened its baseline half — the suite-count rule fired only when two bare suite-count lines were exactly adjacent, so blank-line-separated and lone suite-count claims passed; and the ratio pattern required digits adjacent to the word, so a prose-prefixed pass/total ratio no longer matched. Both were reproduced by executing the shipped functions. The new tests had covered only the adjacent forms. [tools/check-story-review-readiness.py:428]
- [x] [Review][Patch] CI delegates the whole build/test/consumer gate to an unpinned ref and cancels its own main runs — `uses: Hexalith/Hexalith.Builds/.github/workflows/domain-ci.yml@main` sits beside SHA/tag-pinned actions, and `release.yml` pins the sibling workflow by SHA; an upstream default-branch change silently changes this repo's gates. `concurrency.cancel-in-progress: true` applies to `push: [main]`, so a merged commit can end with no completed CI run. [.github/workflows/ci.yml:10]
- [x] [Review][Patch] Six guards added to the server write/read path ship with no test pinning them (filed pre-verified by the verification-gap layer) — (a) the cross-tenant/cross-agent read-model identity check; (b) `TryGetUniqueProperty`'s duplicate-property rejection; (c) the status-reader exception handling; (d) the `if (identityVerified)` gate before the status read; (e) `CanonicalTarget`'s tenant/aggregate scoping, whose removal would collapse two Agents' writes onto one idempotency key; (f) the read path's non-canonical correlation rejection. Each was demonstrated removable with the suite still green. [src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs:263]
- [x] [Review][Patch] The decisive split-provider test's isolation assertions are vacuous and its admission path is substituted — `agentsServices` is a bare `ServiceCollection` that nothing composes, so `GetServices<IIdempotencyIntentAdapter>().ShouldBeEmpty()` holds for any implementation, including restoring the obsolete Agents-server adapter registration the round-6 note forbids. `IIdempotencyAdmissionCoordinator` is an NSubstitute stub delegating to `InMemoryAdmissionLedger`, so the production coordinator's replay/conflict decision never runs in the test that AC2 rests on. [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:45]
- [x] [Review][Patch] The internal activation-version reserved key is stripped at only 3 of 8 orchestration entry points — added to `_reservedExtensionKeys` in `AgentAdministrationOrchestrator`, `AgentResponseModeOrchestrator` and `AgentActivationProviderRevalidation`, absent from `AgentApproverPolicyOrchestrator`, `AgentContentSafetyPolicyOrchestrator`, `AgentProviderSelectionOrchestrator`, `AgentPartyIdentityOrchestrator` and `ProviderCatalogAdministrationOrchestrator`, all of which pass unlisted `ClientSuppliedExtensions` through. Latent today, but the invariant those files' own "stripped at this entry point" remarks assert is now false at five of them. [src/Hexalith.Agents.Server/Application/Agents/AgentProviderSelectionOrchestrator.cs:45]
- [x] [Review][Patch] The activation route's version parse is a null-forgiving deref that disagrees with its own validator — `int.Parse(expectedConfigurationVersion!, CultureInfo.InvariantCulture)` depends entirely on `AgentSetupCommandHeadersFilter.ForActivation()` having run first; reorder or drop the filter and a declared 400 becomes an unhandled exception. The filter validates with `NumberStyles.None` plus a round-trip check while this parse uses the default `NumberStyles.Integer`, so the two sites disagree about what "canonical" means. [src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs:120]
- [x] [Review][Patch] The write-status live region announces the pending state and then falls silent on success, and its placement is unpinned — the region renders text only while `_pendingWrite` is non-null, and the confirmed path sets it to null, so an assistive-technology user hears "pending" then nothing; there is no `Agents.Config.Write.Confirmed` string in either resx. `Write_status_live_region_is_persistent_atomic_and_excludes_recovery_controls` renders with no pending write at all, so both its exclusion assertion and the notice's containment are vacuous. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:33]
- [x] [Review][Patch] Two recovery paths lose or misreport a recorded acceptance — `IsTerminalWriteFailure` → `ReleaseAttempt(restoreInstructionsDraft: true)` ignores whether `_pendingWrite` already carried an `Acceptance`, so a retry that returns `Conflict`/`ValidationFailed` renders "Nothing was changed." for a command that was demonstrably accepted; and Retry offered while `AwaitingProjection` replays to `AlreadyApplied`, which releases the attempt and claims "No change was needed" while removing the Refresh action the administrator still needs. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:413]
- [x] [Review][Patch] The exact-options forwarding guarantee is pinned for one of four gateway writes — only `A_write_forwards_the_exact_correlation_and_idempotency_options` asserts `ReferenceEquals`, and it exercises `DisableAsync`; the update, response-mode and activate tests match `Arg.Any<AgentOperationOptions?>()`. Dropping the argument on activate compiles and keeps the suite green while making activation permanently `ValidationFailed` server-side; dropping it on update/response-mode silently mints a new message id per retry. [test/Hexalith.Agents.UI.Tests/AgentsClientSetupGatewayTests.cs:179]
- [x] [Review][Patch] "Refresh projected setup" is an eight-second form-wide lock that can also be a silent no-op — `RefreshPendingAsync` re-enters the full `RefreshAfterWriteAsync` polling loop under `_busy`, disabling Retry, Abandon and Refresh itself with no cancel affordance; and when the catch-up read yields `Unknown` (the shape a live `NotAuthorized`/`NotFound`/`Unavailable` read produces, since `AgentsClientSetupGateway.GetSetupAsync` maps failures to a result rather than throwing) neither branch fires and the click produces no visible change. The only failing-refresh test makes the read throw, exercising the catch arm instead. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:446]
- [x] [Review][Patch] A throwing trusted-extension policy returns 500 instead of failing closed, and every policy sees every integration's reserved values — `trustedExtensionPolicies?.Count(policy => policy.Accepts(...))` is unguarded, so an escaping exception skips both the `ReservedExtensionMetadataRejected` security log and the 400; `ITrustedCommandExtensionPolicy` is public and third-party implementable, and the Agents implementation itself opens with `ArgumentNullException.ThrowIfNull`. `Count(...)` never short-circuits, so each registered policy receives the key *and value* of every colon-namespaced extension on every command. [references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/CommandsController.cs:210]
- [x] [Review][Patch] The Activate button stays enabled while its handler silently does nothing at a non-positive version — `ActivateAsync` returns `Task.CompletedTask` unless `ConfigurationVersion is > 0`, but `Disabled` is gated only on `_busy || HasUnresolvedAttempt || Lifecycle == Active`. No write, no status, no live-region text. The sibling `SubmitConfigurationAsync` has a matching `Disabled` predicate. Version 0 is not demonstrably reachable today, so this is graded `low`; the fix is adding the same condition to `Disabled`. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:242]
- [x] [Review][Patch] `UnknownFallbackEnumConverter.FromOrdinal` throws for any enum that is not `int`-backed — `Enum.IsDefined(typeof(TEnum), ordinal)` with a boxed `int` against a `byte`/`short`/`long`-backed enum throws `ArgumentException`, including for a valid ordinal; the constraint is only `struct, Enum` and the factory attaches to anything declaring the attribute. No Contracts enum declares an explicit underlying type today, so this is latent and graded `low`, but the type's remarks promise reading is "tolerant and total". Fix: `Enum.ToObject` before `IsDefined`, plus a `: byte` enum in the converter's own tests. [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:60]
- [x] [Review][Patch] `../../../archive-v6/sprint-status.yaml` contradicts itself in one commit — the mirrored header comment says `# last_updated: 2026-09-15` while the data key says `last_updated: 2026-09-19`. [_bmad-output/initiative-agents/archive-v6/sprint-status.yaml:2]
- [x] [Review][Patch] The deferred-work ledger reintroduces the key-less entry form this story already patched away, and leaves DW-8 open although the same diff resolves it — the tail bullet ("GlobalJsonShouldPinTheSdk does not assert `test.runner` …") carries no `source_spec:`, `summary:`, `evidence:` or `status:`, and the three new `- source_spec:` bullets carry no `status:`; `bmad-loop-sweep` keys on `status: open`, so none can be swept. Separately DW-8 asks for `MSBUILDDISABLENODEREUSE` to be set inside the runner, which `tools/check-story-review-readiness.py:134` now does unconditionally, pinned by a new test, while the entry still reads `status: open`. [_bmad-output/initiative-agents/deferred-work.md:248]
- [x] [Review][Patch] The new `AgentSetupTrustedExtensions` constants were adopted at some call sites and not others — `AgentAggregate` still declares `party:linkValidation` and `audit:governanceResolved` as raw literals, `AgentPartyIdentityOrchestrator` redeclares `actor:agentsAdmin`, and the `AgentInteraction*Orchestrator` reserved-key arrays hardcode all three strings. The duplication the constants class exists to remove still exists for the untouched keys. [src/Hexalith.Agents.Server/Application/Agents/AgentPartyIdentityOrchestrator.cs:36]
- [x] [Review][Patch] Several comments now assert the opposite of the code beneath them, and one parameter is dead — (a) the page comment says the instructions field "is cleared after every submit" while `ReleaseAttempt(restoreInstructionsDraft: true)` repopulates it on terminal failure and abandon; (b) the exhaustion comment names the `Submitted` notice that both callers now replace with `AwaitingProjection`; (c) `IAgentSetupGateway`'s remark requires a re-read at the accepted version, which the `AlreadyApplied` path deliberately skips; (d) `RefreshAfterWriteAsync`'s `applyAuthoritativeDrafts` can no longer be `true` at any call site. [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:113]
- [x] [Review][Patch] `eng/verify-story-5.2.ps1` hygiene — the script is asserted by `PackageInventoryTests` to appear in `ci.yml` but is absent from that test's own `requiredFiles` list, so deleting it leaves the inventory green and breaks CI at run time; `$focusedSuites`/`$compositionSuites` hardcode `bin/Debug/net10.0` assembly paths with no `Test-Path` guard; `Assert-EventStorePackageFloor` merges stderr into the stream it parses as JSON (`2>&1` then `ConvertFrom-Json`); `[Version]::TryParse` hard-fails any SemVer-2 prerelease pin, so a *newer* version fails the floor; and the comment-based help documents neither `-PackageFloorOnly` nor `-PackageFloorProjectPath`. [eng/verify-story-5.2.ps1:220]
- [x] [Review][Patch] Extension keys are now colon-bearing but are still never scanned for injection, and `actor:globalAdmin` flipped from 400 to 202 unpinned — `ExtensionMetadataSanitizer` matches `XssPattern`/`SqlInjectionPattern`/`LdapInjectionPattern`/`PathTraversalPattern` against values only, so `javascript:alert` now passes key validation; and the reserved-key `continue` runs before the colon gate, so a submission carrying `actor:globalAdmin` is accepted with the key silently dropped where it was previously rejected. Neither the old 400 nor the new 202 is asserted anywhere. The key pattern also anchors only the start, admitting `provider:`, `a:::b` and trailing-colon keys. [references/Hexalith.EventStore/src/Hexalith.EventStore/Validation/ExtensionMetadataSanitizer.cs:100]
- [x] [Review][Patch] Style and hygiene drift introduced by this change — PascalCase test names in `EventStoreAgentAdministrationOperationsTests` and all of `AgentSetupDomainResultTests` against the file's `Sentence_case_with_underscores` convention; double blank lines at `EventStoreAgentAdministrationOperations.cs:262` and in `AgentTestData.cs`; two new component tests fire-and-forget `cut.InvokeAsync(...)` where neighbours await it; `AgentOperationContractsTests.cs` adds four usings inside the file-scoped namespace against `.editorconfig`'s `outside_namespace:warning`; `ITrustedCommandExtensionPolicy.cs` and `CommandStatusQueryResponse.cs` use Allman braces against the whole EventStore tree's end-of-line style; and `AgentsEventStoreAssemblyMarker` is public API in a packable assembly that nothing references. [test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs:1]
- [x] [Review][Defer] The `Unknown = 0` tolerance migration is incomplete and its guard cannot see the gap [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:108] — deferred: pre-existing migration scope, filed `defer` by the verification-gap layer. Eight sibling `Hexalith.Agents.Contracts.Agent` enums (`ContentSafetyFailureHandling`, `ContentSafetyAuditTreatment`, `ApproverPolicySourceKind`, `ApproverPolicyValidationStatus`, `CostControlPosture`, `LaunchMetricClassification`, `PartyLinkValidationStatus`, `ProviderSelectionValidationStatus`) keep the throwing converter and escape the walk only incidentally, and the Operations side is enumerated by namespace rather than traversed, so an `Unknown = 0` enum reaching the wire through an Operations record (e.g. `ContentSafetyAuditTreatment` on `AgentAuditGovernanceReadiness`) is invisible to it despite the comment's "covered without editing this file". DW-13 is worded by namespace and does not name these. Tracked as DW-23.
- [x] [Review][Defer] `Rejected` and `Blocked` still map to retryable `Unavailable` in the UI [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientSetupGateway.cs:146] — deferred: carried, owned by DW-12. Verified the `_ => AgentSetupWriteStatus.Unavailable` fall-through is unchanged and `IsTerminalWriteFailure` excludes `Unavailable`, so a rejected write would render as a transient outage with a Retry that replays the same rejected key. Unreachable in every composition that exists, and coupled to the deliberately deferred live status reader.
- [x] [Review][Defer] `Unavailable` conflates "write path not bound" with "unreachable mid-flight", locking the page [src/Hexalith.Agents.UI/Services/Gateways/DeferredAgentSetupGateway.cs:1] — deferred: carried, round 2 rejected the same root cause. `DeferredAgentSetupGateway` returns `Unavailable` unconditionally because the path is *not bound*, yet `ExecuteAttemptAsync` treats it as non-terminal, so one click retains the attempt and disables every control until Abandon. A distinct `NotBound` status adds public surface, and the deferred gateway resolves only when no Agent target is named.
- [x] [Review][Defer] The gateway command-status read cannot authorize the Dapr principal this story mandates [references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/CommandStatusController.cs:89] — deferred: pre-existing tenant-claim contract, owned by DW-19/Story 5.6. `GetStatus` returns 403 without an `eventstore:tenant` claim and has no global-admin bypass, while `DaprInternalAuthenticationHandler` issues no tenant claim; the submit path works only because `ClaimsTenantValidator` short-circuits for global admins. The documented "single registration change" to go live would therefore yield 403 → `UnableToVerify`, never `Rejected`. Tracked as DW-24.

- [x] [Review][Defer] `-p:NuGetAudit=false` is a permanent pin across all three story verifiers [eng/verify-story.ps1:128] — deferred: pre-existing repo-wide convention, not introduced by this change. The pin also sits in `eng/verify-story.ps1` (4 sites) and `eng/verify-story-5.3.ps1`, so it predates and outlives this story. Round 4 already adjudicated the 5.2 half (triage row at `:183` → patch at `:176`, marked done: keep the pin, record the advisory). New fact for the ledger: the advisory it was scoped to, `GHSA-pgww-w46g-26qg`, is now remediated in the shared catalog (`AngleSharp 1.8.2`), so the suppression is merely unnecessary rather than concealing a known blocker — revisit repo-wide rather than in this story. Tracked as DW-27.

###### Rejected

- Only 5 of 12 setup write routes carry retry identities — `false`, and round 2's refutation stands. Verified this round: `EventStoreAgentAdministrationOperations` maps all seven remaining write operations (lines 183-209) to `OutOfScope`, which returns `AgentOperationResult.Unavailable(...)` without dispatching anything. The aggregate answering those commands is irrelevant because the operations surface never reaches it, so binding `Idempotency-Key`/`X-Correlation-ID` to those routes would carry no meaning. I filed this as a decision in error; withdrawn.


- Broken/headerless Review Triage Log tables at `:416` and `:443`, the Implementation Notes' stale EventStore pointer and commit range, `Directory.Packages.props` filed under "Story 5.2 files" when its net change is Story 5.1 package-authority work, and the undocumented bunit/test-stack major bumps — all real, all `low`, and every fix edits the spec under review.
- The `frozen-after-approval` block was rewritten in this diff — not a defect to patch: the Spec Change Log records owner-approved replans (2026-09-15 round 6, 2026-09-16 iteration 8) and DW-21 files the approved replan. Surfaced here so a human confirms the renegotiation rather than the file self-certifying it; any fix would edit the spec under review.
- `AgentSetupWriteResult.Failed` accepts `Submitted`/`AlreadyApplied`/`AwaitingProjection`, and `Submitted(...)` accepts an `Unknown` effect or missing target — `low`, carried from rounds 1 and 2. Production validates receipt identity, effect and target in `AgentsClientSetupGateway.WriteAsync` before construction; guarding the public factories adds invariant branches for a path only a custom gateway bypassing the trusted boundary can reach.
- `AgentSetupWriteResult.AwaitingProjection` accepts a null `TargetConfigurationVersion` — `low`. The factory is new, but every caller gates on a non-null target and the markup gates Refresh on `TargetConfigurationVersion is not null`, so no caller can reach the shape; the fix adds a guard for a state never demonstrated.
- `ConfigurationVersion + 1` can overflow at `int.MaxValue`, and `AgentSetupDomainResult.Applied` accepts an empty event list — `low`, carried rejections. The overflow predates the story and needs more than two billion setup mutations; the empty-list guard protects hypothetical misuse of an internal factory that the full handler matrix already disproves.
- `AgentSetupWriteStatus.Submitted = 0` is a fail-open zero on an enum this diff widens by three members — `low`, carried defer. Confirmed UI-internal: `ToWriteStatus` owns the mapping and the type is not wire-deserialized, and it is outside the discovery walk's graph.
- `AddAgentsEventStore` silently retains only the first app id when re-registered with a different one — `low`. `TryAddEnumerable` de-duplicates by implementation type, but the extension explicitly documents one Agents application and guarantees idempotence for repeated identical composition; supporting multi-app registration adds state for a configuration misuse not demonstrated in the owned host path.
- The `Rejected` branch and `IAgentCommandStatusReader` are dead in every composition, and a live reader that throws escapes — `false`/`low`, carried. The absence is explicitly disclosed in the Implementation Notes and the ledger; the seam's contract already makes translating read failures the implementation's job, and the caller now wraps the read in its own try/catch.
- `AgentSetupTrustedExtensions` and `AgentSetupResultPayload` add public API outside the Code Map — `low`, and Contracts is the only assembly shared by `Hexalith.Agents`, `Hexalith.Agents.Server` and `Hexalith.Agents.EventStore`, so the placement is the one that avoids duplicating the key strings. Enforcement correctly lives in `AgentsTrustedCommandExtensionPolicy`.
- `AgentCommandIdentityFactory` dropped its "no tenant, user, or timing information" guarantee by moving to ULIDs — `low`, carried and already resolved in round 4 by restating the trade in `<remarks>`. Canonical ULIDs are mandated by the frozen Boundaries, the timestamp is the caller's own submission time, and no tenant or user information is derivable.
- The default `GetCommandStatusAsync` interface body returns `null` and calls itself "fails closed" — `low`. `null` is also "not written yet", so the wording overclaims, but the only consumer (`DeferredAgentCommandStatusReader`) returns `null` unconditionally anyway; changing it to throw would break the compatibility-preserving default the same review round asked for.
- The `AlreadyApplied` → `ProjectionConfirmed` pairing claims a stage the projection may not have reached — `false`, carried. No-op termination without polling is the explicit frozen matrix behavior because the command appended nothing; reversing it edits the approved intent.
- Navigating away or reloading discards the retained attempt — `maybe-false` at `low`, carried from round 2. The component-lifetime retention boundary is not in the approved intent; settling it needs a product/UX state-lifetime decision rather than a patch.
- `ProjectionPollingTimeout` moved 5 s → 8 s undocumented — `false`. The frozen Boundaries mandate "the 250 ms / 8 s catch-up contract" and the matrix's exhaustion row names 8 seconds; the value is required by the approved intent.
- The `AgentSetupResultPayload` wire-name constants are not pinned by a literal assertion — `low`. Both writer and reader bind the same symbols, so a value change is caught by the round-trip tests that already exercise the real payload; a literal assertion adds a second source of truth for the same strings.
- `UnrecognizedEnumPayloads()` throws from a `MemberData` generator for an enum with fewer than two non-zero members — `low`. No such enum exists in the discovered set, and the generator's hard failure is a loud, correct signal rather than a silent skip.
- `UnknownFallbackEnumConverterFactory` never checks the declared generic argument, ignores `JsonNamingPolicy`, and lacks `ReadAsPropertyName`/`WriteAsPropertyName` — `low`/`false`, carried. System.Text.Json rejects a mismatched converter either way; all current options bags use a bare `JsonStringEnumConverter`; and no guarded enum is used as a dictionary key.
- The recovery live region wraps its own action buttons — `false`, carried. The region deliberately announces the write state together with the recovery actions, which is what AC3's accessible recovery asks for.
- Seven agent write endpoints never bind retry headers — superseded: re-filed above as a `decision-needed` item rather than carrying round 2's `false`, because the aggregate now answers those commands with `Applied`/`AlreadyApplied`.
- `ServerSerializationConformanceTests` scans only static fields of one assembly while its remark claims broader cover — `low`, carried from round 4 where the runtime-degradation half was applied and the documentation half was not; the remaining fix is a comment edit.
- The `-class` zero-test guard is backed only by a manual probe — `low`. Independently re-verified during this review (`-class` with a non-existent name prints `Total: 0` and exits `0`, and `Invoke-TestClasses` throws on it), so the guard demonstrably works; adding a fixture seam for it is new test infrastructure, not a direct correction.
- `Invoke-TestClasses` accepts an all-skipped class because it sums `Total:` rather than `Passed:` — `low`. Real, but no Story 5.2 suite is skipped or trait-gated, so the evasion is not reachable without a separate deliberate change.
- The EventStore submodule pointer is 19 commits past `v3.106.0`, carrying unrelated Story 8.3/4.15 work — `low`. Confirmed (`v3.106.0-19-gba7ac196`), but the ride-along commits are in a separate repository's own reviewed history and the accounting fix edits the spec under review.
- `AggregateActor`'s no-op `resultPayload` forwarding is untested and unbounded — `false`/`low`. `ProcessCommand_NoOp_WithResultPayload_PreservesTerminalPayload` exists in `StateMachineIntegrationTests` outside the narrowed diff, and the payload is the aggregate's own two-field JSON.
- `AgentSetupDomainResult.Validate` throws from inside `Handle` when `ConfigurationVersion` is 0 — `maybe-false` at `low`. No handler reaches a no-op on a zero-version aggregate in any demonstrated path, and the no-op factories are only called after a create has advanced the version.

###### Review Findings

Code review of Story 5.2 **chunk 1** (production source only: `src/Hexalith.Agents*`, UI, and submodule gitlinks) against `baseline_commit` `599208d`, 2026-09-20. Four layers, none failed. Tests, tooling, and nested EventStore content were out of this pass.

**Patch**

- [x] [Review][Patch] Localization guard misses the new write-announcement keys [test/Hexalith.Agents.UI.Tests/LocalizationResourceTests.cs:113]
- [x] [Review][Patch] Activate and Disable already-set still emit a domain rejection instead of AlreadyApplied [src/Hexalith.Agents/Agent/AgentAggregate.cs:249]
- [x] [Review][Patch] Program.cs pins the deferred status reader so TryAdd cannot be overridden [src/Hexalith.Agents.Server/Program.cs:51]

**Deferred**

- [x] [Review][Defer] Domain rejection stays unverifiable: no live status reader, and Rejected/Blocked map to retryable Unavailable [src/Hexalith.Agents.Server/Ports/DeferredAgentCommandStatusReader.cs:16] — deferred: pre-existing, carried. The identity-verified payload-less receipt consults `WasRejectedAsync`, which the registered reader always answers `null`, so AC3's typed rejection is `UnableToVerify`. `ToWriteStatus` still falls through `Rejected`/`Blocked` to `Unavailable`, which `IsTerminalWriteFailure` excludes. Unreachable until the live reader binds; owned by DW-7, DW-12, DW-19, DW-24, and DW-25.
- [x] [Review][Defer] A failed catch-up read aborts polling and replaces the configuration form [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:577] — deferred: pre-existing product choice, owned by DW-5. `RefreshAfterWriteAsync` returns on the first non-`AuthoritativePending` truth, including `Unavailable`/`NotFound` with a null `Setup`, and `LoadAsync` always overwrites `_result`, so the markup switches to `AgentSurfaceKind.Unavailable` or Empty while the attempt is still retained.
- [x] [Review][Defer] `Unknown = 0` tolerance is incomplete and `AgentSetupWriteStatus` still uses `Submitted = 0` [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteStatus.cs:9] — deferred: pre-existing migration scope, owned by DW-11 and DW-23. Sibling contract enums still use throwing `JsonStringEnumConverter`; the UI-internal write-status zero is fail-open if it ever becomes a wire contract.
- [x] [Review][Defer] Provider-catalog writes lack the configuration page's retained-attempt and exact-retry path [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientProviderCatalogGateway.cs:84] — deferred: pre-existing, owned by DW-14 / Story 5.3. Catalog resources gained copy for the new statuses, but writes were not given the header, retry, or catch-up options path.

**Rejected**

- Trusted policy claims reserved colon keys only for the five setup commands, so Party/provider/approver commands would fail closed — `false`. Live `EventStoreAgentAdministrationOperations` maps those seven writes to `OutOfScope` and returns `Unavailable` without dispatch; Program.cs documents that they stay unavailable until their own stories supply dependency verdicts.
- `PartyLinkValidation` and `AuditGovernanceResolved` are never claimed by the Agents policy — `false`. Same live path: those keys are not submitted on in-scope setup commands, and out-of-scope commands never reach EventStore admission from this host.
- Interaction orchestrators omit `ActivationExpectedConfigurationVersion` from reserved-key stripping — `false`. Interaction operations stay on the Unavailable client in this composition, so the key cannot reach EventStore; an unclaimed colon key would fail closed rather than forge trust.
- `UnknownFallbackEnumConverterFactory` is missing from HTTP JSON options — `false`. `MapAgentsOperationEndpoints` does not register a competing `JsonStringEnumConverter`; type-level converters apply. The factory is required only on the five query/projection bags that do mix converters, which already register it.
- Retry of an accepted write never runs catch-up and rewrites the result to `AwaitingProjection` — `false`. Spec recovery is Refresh plus exact Retry; the page keeps the original acceptance and exposes Refresh. Auto-polling on retry would change the approved exhaustion UX.
- `IAgentSetupGateway` default options overloads return `Unavailable` — `false`. Both production implementers (`AgentsClientSetupGateway` and `DeferredAgentSetupGateway`) override every overload; no shipped caller uses the defaults.
- `AbandonAttempt` does not re-read projected setup — `low`. Abandon is an explicit give-up; a browser reload shows current truth. Making the handler async and choosing draft-vs-server precedence after abandon adds complexity already tracked as a product choice under DW-5/DW-17.
- Disable/activate already-set cannot terminate through the new no-op path from this page's primary click — grouped into the patch above for the API and two-tab race; the configuration buttons already disable when lifecycle matches.
- No client HTTP mapping of `AgentOperationOptions` onto retry headers — `false`. `Hexalith.Agents.Client` is an in-process facade; the UI passes options as method arguments, and the Minimal API binds the headers for remote callers.
- This chunk's diff contains no test hunks — `false`. Tests were excluded by the agreed chunk 1 file-list split; they remain in chunk 2.
- `AlreadyApplied` releases the attempt without `RefreshAfterWriteAsync` — `false`. The frozen matrix no-op row forbids polling for a version that was not appended.
- `AlreadyApplied` releases without restoring the instructions draft — `false`. The instructions field is write-only and starts empty by design; a no-op means the submitted values were already present.

###### Review Findings

Code review of Story 5.2 **group A** (`src/Hexalith.Agents.Contracts/**` only, `599208d` → working tree), 2026-09-20. Four layers, none failed. Remaining groups: B Domain+EventStore package+Server, C UI, D Tests, E Tooling/docs/gitlinks.

**Patch**

- [x] [Review][Patch] `AgentActivationConfigurationVersionMismatchRejection` has no JSON round-trip, unlike every sibling Agent rejection — `AgentContractsRoundTripTests` remarks claim this suite round-trips all rejection events, but this type is constructed only in-process in `AgentLifecycleConfigurationVersionTests` and applied as a no-op. `[JsonIgnore]` or a renamed constructor parameter would keep those tests green while EventStore persisted a payload that dropped the retained versions. [test/Hexalith.Agents.Contracts.Tests/AgentContractsRoundTripTests.cs:88]

**Rejected**

- `AgentSetupWriteStatus` still uses `Submitted = 0` with no `Unknown` sentinel or fallback converter — `low`. Duplicate of the already-deferred UI-internal zero (DW-11 / DW-23). This type is not on the HTTP envelope; inserting `Unknown = 0` would shift ordinals.
- `AgentSetupWriteResult.Submitted` treats `Unknown` effect or a missing target as progress — `false`. `AgentsClientSetupGateway.WriteAsync` already maps that shape to `UnableToVerify` before calling the factory; the factory remarks put verification on the gateway. Same claim from Blind Hunter and Edge Case Hunter.
- `AgentSetupWriteResult.Failed` accepts success-like statuses — `false`. No production caller passes `Submitted` / `AlreadyApplied` / `AwaitingProjection` into `Failed`. The page also remaps `Submitted` with no acceptance to `UnableToVerify`. Same claim from both hunters; prior triage rejected it.
- `Submitted` / `AwaitingProjection` do not require `Effect` / `TruthState` / `TargetConfigurationVersion` to agree — `false`. Live writers set matching fields; the frozen matrix and type remarks define `ProjectionConfirmed` for both a caught-up read and a no-op.
- `AgentSetupResultPayload` is only property-name strings — `false`. The constants exist so the domain writer and operations reader can bind without a shared DTO; both sides already use these names.
- `AgentSetupTrustedExtensions` publishes keys without allowed values or per-command scope — `false`. Values, activation-only scope, and the canonical version grammar are enforced by `AgentsTrustedCommandExtensionPolicy`. `PartyLinkValidation` / `AuditGovernanceResolved` are not submitted on in-scope setup commands.
- `AgentCommandAcceptance` keeps the unmarked V1 constructor and four-value `Deconstruct` — `false`. Additive V1 compatibility is tested; an older CLR shape yields `Unknown` effect / null version, which the gateway fail-closes.
- `UnknownFallbackEnumConverter.FromName` parses `"07"`, `"+7"`, and `" 7 "` as defined members — `false`. Quoted ordinals are documented to read like numbers; undefined ordinals still degrade to `Unknown`. The stricter canonical grammar belongs to the activation-version identifier, not this compatibility converter.
- No `Stale` member on `AgentSetupWriteStatus`, and `ActivateAgent` XML still describes only field blockers — `false` / `low`. Public `AgentOperationStatus.Stale` exists; the UI maps it to `Conflict` by design. XML on the empty command record does not change the aggregate fence.
- `ProviderCatalogWriteResult` still assumes only `Submitted` carries acceptance — `false`. That type is not in this group-A diff and still only mints `Submitted` or a denial; catalog no-op correlation is Story 5.3.
- `AgentOperationOptions.ExpectedConfigurationVersion` has no `> 0` invariant, and retry remarks omit the pinned version — `false`. HTTP parse and `WriteAsync` already reject a non-positive value when activation requires it; omitting it on retry is `ValidationFailed`.
- `ProjectionConfirmed` means either a caught-up read or a no-op with no read — `false`. Frozen matrix and the enum remarks require that dual path so polling is not used for a version that was never appended.
- JSON `null` for a non-nullable fallback enum throws — `false`. Reproduced: root and `AgentCommandAcceptance.TruthState: null` both deserialize to `Unknown` without throwing.
- Enums used as JSON property names throw because `ReadAsPropertyName` is not overridden — `false`. No reviewed contract uses these enums as property names.
- `AwaitingProjection` does not require `Applied` plus a positive target — `false`. The only production caller is the configuration page, which passes a previously accepted identity that already had a target version.
- `AgentActivationConfigurationVersionMismatchRejection` can be constructed with equal or non-positive versions — `false`. The aggregate emits it only after a canonical positive expected version that differs from current state. Event constructors must not throw, or replay of a stored payload would fail.

###### Review Findings

Code review of Story 5.2 **group A** (`src/Hexalith.Agents.Contracts/**` only, `599208d` → working tree), 2026-09-20, second pass. Four layers, none failed. Remaining groups: B Domain+Application+Server+EventStore, C UI+Client, D Tests, E Tooling/docs/gitlinks.

**Deferred**

- [x] [Review][Defer] The `Unknown = 0` tolerance migration still omits sibling public Agent enums [src/Hexalith.Agents.Contracts/Agent/ContentSafetyAuditTreatment.cs:16] — deferred: pre-existing migration scope, already tracked as DW-23. `ProviderSelectionValidationStatus`, `ApproverPolicyValidationStatus`, `PartyLinkValidationStatus`, `CostControlPosture`, `ContentSafetyAuditTreatment`, and `ContentSafetyFailureHandling` still use throwing `JsonStringEnumConverter`; this Contracts slice did not change those files. `ContentSafetyAuditTreatment` still reaches the wire on `AgentAuditGovernanceReadiness`.

**Rejected**

- `UnknownFallbackEnumConverter.FromOrdinal` throws `OverflowException` for a `: byte` enum given `256` or `-1` — `false`. Reproduced on the Release Contracts assembly under .NET 10: those payloads degrade to `Unknown` without throwing. Production guarded enums are default `int`; `int` ordinals that do not fit `Int32` already take the `TryGetInt32`/`TryParse` failure path to `Unknown`.
- JSON `null` still throws because `HandleNull` is not overridden — `false`. Reproduced: `Deserialize<AgentSetupTruthState>("null")`, `Deserialize("null", typeof(AgentSetupTruthState))`, and `"TruthState":null` on `AgentCommandAcceptance` all become `Unknown`. `UnrecognizedEnumPayloads` already includes `"null"`.
- Contracts does not ship a canonical options bag that registers the factory ahead of `JsonStringEnumConverter` — `false`. Type-level converters apply on the public Minimal API (no competing string converter there). The five query/projection bags that mix converters already register the factory, pinned by `ServerSerializationConformanceTests`. A new public options type would add packable surface for a pairing the factory remarks already document.
- `AgentCommandAcceptance` V1 four-value `Deconstruct` drops `Effect` and `TargetConfigurationVersion` — `false`. Additive V1 compatibility is tested; the only in-repo 4-tuple use is that test. An older CLR shape yields `Unknown` effect / null version, which `AgentsClientSetupGateway.WriteAsync` fail-closes.
- `AgentSetupWriteResult.Submitted` records `Unknown` effect or a missing target as progress — `false`. `WriteAsync` maps that shape to `UnableToVerify` before calling the factory; the factory remarks put verification on the gateway. Same claim from Blind Hunter and Edge Case Hunter.
- `AwaitingProjection` accepts a missing target or a non-`Applied` effect — `false`. The factory has no production callers. Catch-up polling lives in the UI, which is out of this Contracts slice.
- `Failed` accepts `Submitted` / `AlreadyApplied` / `AwaitingProjection` — `false`. Production callers pass only mapped failures (`Unavailable`, `UnableToVerify`, and the `ToWriteStatus` denials). Same claim from both hunters; prior group A triage rejected it.
- `ExpectedConfigurationVersion` has no positivity invariant and is silently ignored on non-activation operations — `false`. HTTP parse requires a canonical positive integer; `WriteAsync` returns `ValidationFailed` when activation requires a version and it is not `> 0`. Other operations ignore it as the property summary states. Same claim from Edge Case Hunter.
- `AgentSetupWriteStatus` still uses `Submitted = 0` with no `Unknown` sentinel or fallback converter — `low`. Duplicate of DW-11. The type is UI-internal and is not HTTP-deserialized; inserting `Unknown = 0` would shift ordinals.
- `AgentActivationConfigurationVersionMismatchRejection` omits `CommandName` and does not name a public error mapping — `false`. The event is activation-only, so the type name is the command. Sibling `AgentActivationBlockedRejection` also omits `CommandName`; shared-across-commands rejections are the ones that carry it. Public mapping uses the rejection type, not a command string.
- `AgentSetupTruthState` / `AgentSetupFreshness` changed wire encoding from numbers to names — `false`. This is the adopted `Unknown = 0` name encoding: tests pin name writes and still read the numeric legacy form. The converter remarks already document that an older throwing consumer cannot be repaired by a newer producer.
- `AgentSetupTrustedExtensions` publishes reserved EventStore keys as public constants — `false`. Contracts is the shared packable source for the gateway policy and the aggregate. Public callers asserting those keys are rejected by `AgentsTrustedCommandExtensionPolicy`; hiding the strings would duplicate them.

###### Review Findings

Code review of Story 5.2 **group A** (Contracts source and `test/Hexalith.Agents.Contracts.Tests/**`, `599208d` → working tree), 2026-09-20, third pass, story-file diffs only. Four layers, none failed. Remaining groups: B Domain+EventStore+Server, C UI+related gitlinks, D Tests, E Tooling/docs.

**Patch**

- [x] [Review][Patch] `UnknownFallbackEnumConverter.FromOrdinal` treats a wrapped backing-type ordinal as a defined member [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:72]
- [x] [Review][Patch] `FromName` rejects whitespace-padded names that `JsonStringEnumConverter` still accepts [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:91]

**Deferred**

- [x] [Review][Defer] The `Unknown = 0` tolerance migration still omits sibling public Agent enums [src/Hexalith.Agents.Contracts/Agent/ContentSafetyAuditTreatment.cs:16] — deferred: pre-existing migration scope, already tracked as DW-23. This Contracts slice did not change those files. `ContentSafetyAuditTreatment` still reaches the wire on `AgentAuditGovernanceReadiness`.

**Rejected**

- JSON `null` throws because `HandleNull` is not overridden — `false`. Reproduced on the Release Contracts assembly: `Deserialize<AgentSetupTruthState>("null")` and `Deserialize("null", typeof(AgentSetupTruthState))` both become `Unknown`. `UnrecognizedEnumPayloads` already includes `"null"`.
- `AgentSetupWriteResult` factories do not enforce effect/version invariants — `false`. Current remarks put verification on the gateway. `AgentsClientSetupGateway.WriteAsync` maps missing effect or non-positive target to `UnableToVerify` before `Submitted`. Same claim from Blind Hunter and Edge Case Hunter.
- `AwaitingProjection` accepts a no-op effect or missing target — `false`. UI callers pass a previously accepted identity that already had a positive target (`RefreshPendingAsync` and `RetainedAwaitingProjection` both require `TargetConfigurationVersion`).
- `Failed` accepts `AlreadyApplied` or `AwaitingProjection` — `false`. Production `Failed` callers pass mapped denials; `ToWriteStatus` never emits those success-like statuses.
- `AgentSetupWriteStatus` still uses `Submitted = 0` with no fallback converter — `low`. Duplicate of DW-11. The type is UI-internal and is not HTTP-deserialized; inserting `Unknown = 0` would shift ordinals.
- `ProviderCatalogWriteResult` still assumes only `Submitted` carries acceptance — `false`. That type is not in this group-A diff; catalog no-op correlation remains Story 5.3 / DW-14.
- Dropping `StatusFor(UnableToVerify)` silently maps the outcome to `Unknown` — `false`. `AgentOperationResult<T>.Failed` uses `StatusFor`, and `EventStoreAgentAdministrationOperationsTests` already asserts `result.Status.ShouldBe(AgentOperationStatus.UnableToVerify)` on that path.
- Registering the factory after `JsonStringEnumConverter` restores throwing with no test — `false`. Type-level converters apply on the public Minimal API. The five query/projection bags that mix converters already register the factory first, pinned by `ServerSerializationConformanceTests`.
- `ExpectedConfigurationVersion` has no positivity invariant or contracts JSON pin, and the legacy constructor accepts `"correlation"` / `"idempotency"` — `false`. HTTP parse requires a canonical positive integer; activation `WriteAsync` returns `ValidationFailed` when the value is not `> 0`. Options are built from headers, not JSON-deserialized. Canonical ULID checks live on the server. Same claim from Blind Hunter and Edge Case Hunter.
- `AgentSetupResultPayload` and `AgentSetupTrustedExtensions` literals are unpinned in Contracts tests — `false`. Server tests bind both payload property names and the reserved extension keys; public callers asserting those keys are rejected by `AgentsTrustedCommandExtensionPolicy`.
- `AgentActivationConfigurationVersionMismatchRejection` lacks a Web round-trip, a `Stale` mapping, and equal/non-positive version guards — `false`. Reproduced: `JsonSerializerDefaults.Web` round-trips the retained versions. The aggregate emits the event only after a canonical positive expected version that differs from state; event constructors must not throw on replay. Public `Stale` mapping is the dispatch/HTTP layer, not this type. Same claim from Blind Hunter and Edge Case Hunter.
- The four-value V1 `Deconstruct` is unaccompanied by a six-value deconstruct test — `false`. The six-value shape is the compiler-generated primary-constructor deconstruct; dropping `Effect` or `TargetConfigurationVersion` would fail the existing JSON compatibility properties.

###### Review Findings

Code review of Story 5.2 **group A** (Contracts source and `test/Hexalith.Agents.Contracts.Tests/**`, `599208d` → working tree), 2026-09-20, fourth pass. Four layers launched; Verification Gap Reviewer returned empty results and is recorded as a failed layer. Remaining groups: B Domain+EventStore+Server, C UI+related gitlinks, D Tests, E Tooling/docs.

**Patch**

- [x] [Review][Patch] Quoted signed or padded ordinals resolve to a defined member instead of `Unknown` [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:89]
- [x] [Review][Patch] Independent setup-payload enum coverage still omits `AgentSetupWriteEffect` unless the discovery walk seeds `AgentCommandAcceptance` [test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs:176]

**Deferred**

- [x] [Review][Defer] The `Unknown = 0` tolerance migration still omits sibling public Agent enums [src/Hexalith.Agents.Contracts/Agent/ProviderSelectionValidationStatus.cs:19] — deferred: pre-existing migration scope, already tracked as DW-23. This Contracts slice did not change those files.

**Rejected**

- JSON `null` throws because `HandleNull` is not overridden — `false`. `UnrecognizedEnumPayloads` already includes `"null"`.
- `AgentSetupWriteResult.Submitted` treats unverifiable effect/version as progress — `false`. Current remarks put verification on the gateway. `AgentsClientSetupGateway.WriteAsync` maps missing effect or non-positive target to `UnableToVerify` before `Submitted`. Same claim from Blind Hunter and Acceptance Auditor; rejected on these grounds in the prior Group A passes.
- `AwaitingProjection` does not require `Applied` and a positive target version — `false`. UI callers pass a previously accepted identity that already had a positive target (`RefreshPendingAsync` and `RetainedAwaitingProjection` both require `TargetConfigurationVersion`).
- `Failed` accepts `Submitted`, `AlreadyApplied`, or `AwaitingProjection` — `false`. Production `Failed` callers pass mapped denials; `ToWriteStatus` never emits those success-like statuses.
- `AgentCommandAcceptance` accepts mixed `TruthState`/`Effect`/`TargetConfigurationVersion` pairings — `false`. No producer in this slice emits a mismatched pair; the record is a DTO. Server construction and the gateway mapping are what the matrix binds.
- Contracts tests never construct `AgentSetupWriteResult` after the factory split — `false`. `AgentsClientSetupGatewayTests` already pins `Submitted`/`AlreadyApplied`/`UnableToVerify` for verified, no-op, and legacy acceptances.
- Compatibility coverage is only isolated enum tokens, so a nested unknown/null fails the whole payload — `false`. The converter is type-level, so nested properties use the same `Read` path the theories already exercise.
- `ExpectedConfigurationVersion` is an unvalidated init-only extra and is not JSON-round-tripped — `false`. HTTP parse requires a canonical positive integer; activation `WriteAsync` returns `ValidationFailed` when the value is not `> 0`. Options are built from headers, not JSON-deserialized.
- `AgentOperationOptions` documents canonical ULIDs but stores any string — `false`. `IsCanonicalUlid` on the write path and the header filter reject non-canonical identities before dispatch.
- `UnableToVerify` is a new wire name that old throwing converters will reject — `false`. The converter remarks already call the guarantee prospective; additive members are the reason the fallback exists for new consumers.
- `AgentSetupTrustedExtensions` documents `PartyLinkValidation` and `AuditGovernanceResolved` that this policy does not claim — `false`. Unclaimed colon keys are rejected by the gateway unless a registered policy accepts them; those keys are not part of the Story 5.2 setup-adapter claim set.
- `AgentActivationConfigurationVersionMismatchRejection` lacks remarks, positivity/inequality guards, and a Web round-trip — `false`. The aggregate emits it only after a canonical positive expected version that differs from state; event constructors must not throw on replay. Prior Group A pass reproduced the Web round-trip.
- `AgentSetupWriteStatus` still uses `Submitted = 0` with no fallback converter — `low`. Duplicate of DW-11. The type is UI-internal and is not HTTP-deserialized; inserting `Unknown = 0` would shift ordinals.

###### Review Findings

Code review of Story 5.2 **group B** (Domain + Application/Server + `Hexalith.Agents.EventStore`, `599208d..HEAD`), 2026-09-20. Four layers, none failed. Remaining groups: C UI+Client+related gitlinks, D Tests, E Tooling/docs.

**Patch**

- [x] [Review][Patch] `AgentActivationProviderRevalidation`'s class remarks are stale about which extension keys it server-populates [src/Hexalith.Agents.Server/Application/Agents/AgentActivationProviderRevalidation.cs:28] — patched: remarks now name `activation:expectedConfigurationVersion` alongside the other three server-populated keys.
- [x] [Review][Patch] `EventStoreAgentAdministrationOperations.ActivateAsync`'s null-forgiving `expectedConfigurationVersion!.Value` dispatch closure has no regression test proving the guard-before-dispatch order holds [src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs:158] — patched: added `Activation_without_an_expected_configuration_version_is_rejected_before_dispatch` [test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs:320]; verified it fails without the guard (an unhandled `InvalidOperationException` from `Nullable<int>.Value`) and passes with it.

**Deferred**

- [x] [Review][Defer] No live `IAgentCommandStatusReader` is registered; only `DeferredAgentCommandStatusReader` [src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs] — deferred: pre-existing, already tracked as DW-7 (live binding blocked until Story 5.6 proves reachability; see also DW-24/DW-25).

**Rejected**

- `AgentSetupServiceCollectionExtensions` drops `EventStoreProviderCatalogOperations` registration, leaving `IProviderCatalogOperations` on the `Unavailable` fallback — `false`. Confirmed intentional: `ProviderCatalogCompositionTests.A_configured_gateway_keeps_catalog_writes_unavailable_while_resolving_projected_reads` pins exactly this behavior per the round-9 decision (catalog writes stay deferred, reads stay live). Same claim from Blind Hunter and Edge Case Hunter; independently verified against the test.
- This diff contains no test-file changes despite the size of the new activation/rejection/dispatch behavior — `false`. Tests for this exact behavior exist and are tracked in the story's own File List under the separate Group D (Tests) chunk of this same story; a real-class test run during this pass shows 601/601 `Hexalith.Agents.Server.Tests` and 791/791 `Hexalith.Agents.Tests` passing, exercising the changed code.
- `AgentSetupIdempotencyIntentAdapter.CreateIntent` can collapse two `ActivateAgent` intents with different expected configuration versions into one duplicate when `command.Extensions` is `null` — `false`. Verified unreachable: the sole production call site that builds an `ActivateAgent` envelope, `AgentActivationProviderRevalidation.BuildTrustedExtensions`, always returns a non-null dictionary that unconditionally sets `ActivationExpectedConfigurationVersion`; no other code path constructs this command.
- `AgentSetupIdempotencyIntentAdapter.ActivationSemanticExtensionKeys()` excludes `ProviderSelectionValidation`/`ApproverPolicyValidation` from the canonical intent with no code-level explanation — `false`. This exclusion is the frozen 2026-09-16 spec decision that dependency verdicts are trusted execution evidence, not semantic idempotency identity; not a code defect.
- This chunk's diff references types it does not itself define (`AgentSetupTrustedExtensions`, `AgentSetupWriteEffect`, `AgentSetupResultPayload`, `AgentActivationConfigurationVersionMismatchRejection`, `AgentSetupTruthState`, `AgentCommandAcceptance`, `AgentOperationOptions.ExpectedConfigurationVersion`) — `false`. Those types are defined by the already-reviewed Group A (Contracts) chunk of this same story; `dotnet build Hexalith.Agents.slnx -warnaserror` succeeds with 0 errors, proving the pairing.
- The two `catch` clauses around `_statusReader.WasRejectedAsync` in `WriteAsync` swallow every non-cancellation exception to `null` with no logging — `low`. Real but unlikely to be hit in everyday use (fails closed correctly to `UnableToVerify` either way), and fixing it means introducing a new `ILogger` dependency across the constructor, DI registration, and test mocks — more than a direct correction.
- Canonical-format validation (ULID/positive-int grammar) is duplicated near-verbatim across `AgentSetupCommandHeadersFilter`, `AgentsOperationEndpoints`, `EventStoreAgentAdministrationOperations`, `AgentsTrustedCommandExtensionPolicy`, and `AgentAggregate` — `low`. No current behavioral bug — all sites agree — and extracting a shared helper is a non-trivial cross-file/cross-project refactor, more than a direct correction.
- The `UnknownFallbackEnumConverterFactory` + `JsonStringEnumConverter` converter pair and its three-line ordering comment are duplicated verbatim across five files (`AgentInteractionAuditQueryHandlerBase`, `AgentSetupQueryHandlerBase`, `ProviderCatalogQueryHandlerBase`, `AgentSetupProjectionFold`, `ProviderCatalogProjectionFold`) — `low`. No current bug — `ServerSerializationConformanceTests` already guards ordering in every bag — and factoring one shared options instance is more than a direct correction.

Acceptance Auditor: no AC violations, spec-intent deviations, missing behavior, or spec/code contradictions found in Group B (full line-by-line trace against every AC/constraint plus `dotnet build -warnaserror` and the two real test suites).

###### Review Findings

Code review of Story 5.2 **group C** (UI + related gitlinks: `src/Hexalith.Agents.UI`, `references/Hexalith.EventStore`, `references/Hexalith.Conversations`, `references/Hexalith.FrontComposer`; `599208d..HEAD`), 2026-09-20. Four layers, none failed. Remaining groups: D Tests, E Tooling/docs.

**Patch**

- [x] [Review][Patch] `ExecuteAttemptAsync`'s exception catch never resets `_writeAnnouncementKey`, unlike the equivalent catch in `RefreshPendingAsync` which explicitly recomputes it — a stale announcement (e.g. `Agents.Config.Write.RetryUnresolved` from a prior retry cycle) persists across a later retry that throws, misdescribing the outcome that actually just occurred [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:451] — patched: the catch now resets `_writeAnnouncementKey = null` alongside the recomputed `_pendingWrite`. Added `A_retry_that_throws_after_a_masked_retry_does_not_keep_the_earlier_announcement` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:876]; verified it fails without the fix (stale `RetryUnresolved` text survives the throwing retry) and passes with it.
- [x] [Review][Patch] `RefreshPendingAsync` omits the `_activeAttempt is not null` guard its sole call site relies on purely via markup gating, unlike `RetryAttemptAsync`'s own explicit check — [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:480]. Same claim from Blind Hunter and Edge Case Hunter — patched: added the explicit `_activeAttempt is null` guard, matching `RetryAttemptAsync`. Not independently reachable through the rendered UI today (the Refresh button only exists in markup when `_activeAttempt is not null`), so no new bUnit regression test was added for this one; the guard closes the gap defensively at the method boundary itself.
- [x] [Review][Patch] The new `AgentOperationStatus.UnableToVerify` → `AgentSetupWriteStatus.UnableToVerify` mapping in `AgentsClientProviderCatalogGateway.ToWriteStatus` has no executing test — no test in the repo constructs this gateway with a substituted `IAgentsClient` and drives its write path; only `AgentsUiCompositionTests` checks DI resolution of the concrete type [src/Hexalith.Agents.UI/Services/Gateways/AgentsClientProviderCatalogGateway.cs:91]. Verification Gap Reviewer finding, confirmed independently by Blind Hunter — patched: added `test/Hexalith.Agents.UI.Tests/AgentsClientProviderCatalogGatewayTests.cs`, covering every `ToWriteStatus` arm (including `UnableToVerify`) and the `Submitted`/acceptance-carrying path; verified the `UnableToVerify` case fails without the mapping (falls through to `Unavailable`) and passes with it.
- [x] [Review][Patch] Once a write has ever been accepted, `ExecuteAttemptAsync`'s retry-response guard (`retainedAcceptance is not null && writeResult.Status != Submitted`) masked every later non-`Submitted` response — including `NotAuthorized` and `NotFound` — into `AwaitingProjection`/`RetryUnresolved` [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:393]. Retaining evidence across `Conflict`/`ValidationFailed`/`AlreadyApplied` is the deliberate, tested resolution to an earlier round's concern (a retry response was overwriting/erasing a retained acceptance — see the round-2 finding "A retry returning ValidationFailed/Conflict overwrites a retained acceptance") and matches idempotent-replay reasoning: an exact-key retry should deterministically reproduce its original result, so a different-looking replay is inherently suspect. `Retrying_an_accepted_pending_attempt_never_erases_its_acceptance` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:763] pins exactly this for `Conflict`/`ValidationFailed`/`AlreadyApplied`. `NotAuthorized`/`NotFound`, however, are resolved by `WriteAsync`'s authorization/dispatch checks before the idempotency key is even considered [src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs:291], so a fresh denial there is not a replay-consistency concern — it is new, trustworthy information the mask was discarding, leaving an administrator whose access was revoked (or whose Agent was removed) mid-attempt believing their command was still awaiting projection. Acceptance Auditor finding, narrowed after tracing prior-round history and confirming `AgentCommandDispatchFailure.Map`'s HTTP 409/412/428 mapping makes `Conflict`/`Stale` live-reachable today [src/Hexalith.Agents.Server/Ports/AgentCommandDispatchFailure.cs:29]. **Decision (product owner, 2026-09-20): carve out `NotAuthorized`/`NotFound` so they always surface immediately as their real terminal denial, even with a retained acceptance.** Patched: the guard now excludes `AgentSetupWriteStatus.NotAuthorized` and `AgentSetupWriteStatus.NotFound`, so both fall through to the existing `IsTerminalWriteFailure` handling (release the attempt, restore the draft, render the typed denial) instead of being masked. Added `Retrying_an_accepted_pending_attempt_surfaces_a_fresh_authorization_or_existence_denial` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:828] (theory over both statuses); verified both cases fail without the carve-out (render `RetryUnresolved` instead of the real denial) and pass with it. The masking is otherwise unchanged and still covered by the existing `Retrying_an_accepted_pending_attempt_never_erases_its_acceptance` test for `Conflict`/`ValidationFailed`/`AlreadyApplied`.

**Rejected**

- Retry mid-flight collapsing `Conflict`/`ValidationFailed`/`AlreadyApplied` into `AwaitingProjection`/`RetryUnresolved` — `false` for these three statuses specifically. Deliberate, tested design settled in an earlier round; `Retrying_an_accepted_pending_attempt_never_erases_its_acceptance` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:763] pins exactly this behavior for all three. Narrowed to `NotAuthorized`/`NotFound` above (Decision Needed).
- A retry-replayed `AlreadyApplied` acceptance carrying `TruthState.ProjectionConfirmed` is still shown as `AwaitingProjection` pending a manual Refresh instead of being trusted immediately — `false`. Consistent with the page's own stated design that a write's own acceptance never claims durable truth, only an explicit re-read does; the exact scenario (a fresh `AlreadyApplied` acceptance with `ProjectionConfirmed`) is pinned by the same test expecting `RetryUnresolved`, not immediate confirmation. Same claim from Blind Hunter.
- A terminal post-write catch-up read outcome (`NotAuthorized`/`AgentNotFound`/`Unavailable`) is mislabeled by the write-status banner as "awaiting projection" — `false`. The main content surface (`agents-config-state`) correctly renders the typed `PermissionDenied`/`Empty`/`Unavailable` state; only the smaller write-status banner keeps its generic wording, which is deliberately tested: `A_terminal_retry_result_stops_polling_and_renders_the_typed_failure` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:920] asserts both the correct typed surface and the banner text together. Same claim from Edge Case Hunter.
- `AbandonAttempt` discards evidence of an already-accepted write without confirming its projection — `false`. Matches the frozen single-result UI contract; whether prior pending truth must survive abandonment is already tracked as DW-5, not a new defect. Same claim from Edge Case Hunter.
- `RetryAttemptAsync` gives no interim "retry in progress" announcement — `false`. Matches the initial-submission path's own behavior (also silent while in flight, relying on `_busy`-disabled controls); not a retry-specific regression.
- The `Submitted`-without-target-version branch [src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor:432] is dead code — `false`. `AgentSetupWriteResult.Submitted` only guarantees a non-null `Acceptance`, not a positive `TargetConfigurationVersion`; the branch defends the `IAgentSetupGateway` interface contract against any implementer that does not enforce the live gateway's own additional guard, and remains real defensive code, not literally unreachable.
- New `Agents.ProviderCatalog.Write.Status.AlreadyApplied`/`.AwaitingProjection` resx strings are unreachable — `false`, duplicate of DW-14. `ProviderCatalogWriteResult.Submitted` hardcodes `Status: Submitted` and `ProviderCatalogCommandAcceptance` carries no `Effect`/`TargetConfigurationVersion`; completing that mapping is explicitly Story 5.3 scope per DW-14. Same claim from Blind Hunter.
- `AgentsClientProviderCatalogGateway.WriteAsync` lacks the unverifiable-acceptance guard `AgentsClientSetupGateway.WriteAsync` has — `false`, duplicate of DW-14 for the same reason.
- `ProviderCatalog.razor` has no retry/refresh/abandon recovery affordance despite its gateway now able to surface `UnableToVerify` — `false`, duplicate of DW-14 (provider-catalog write UX belongs to Story 5.3). Same claim from Blind Hunter.
- New default interface members on `IAgentSetupGateway` fail closed to `Unavailable` for any non-overriding implementer — `false`. Deliberate, documented fail-closed default; `DeferredAgentSetupGateway` (the only other implementer) already returns `Unavailable` for every write by design, so the default and the explicit override agree.
- `DeferredAgentSetupGateway` redundantly re-implements the new overloads instead of relying on the interface's default bodies — `false`. Zero behavioral difference; both paths return the identical `Unavailable` result.
- `ProjectionPollingTimeout` raised from 5s to 8s with no inline rationale — `false`. A tuning constant with no functional defect; no demonstrated user or developer harm.
- The asymmetry between `ActivateAsync` (passes `ExpectedConfigurationVersion`) and `DisableAsync` (does not) is unexplained — `false`, duplicate of DW-4 (lifecycle writes not correlating via configuration version is already an open, tracked limitation predating this patch).

Acceptance Auditor: one finding (above, resolved and patched); no other AC violations, spec-intent deviations, missing behavior, or spec/code contradictions found.

###### Review Findings

Code review of Story 5.2 **group D1** (`test/Hexalith.Agents.Server.Tests/**` only, `599208d` → working tree), 2026-09-21. Four layers, none failed. Remaining groups: D2 UI.Tests, D3 Agents.Tests + Contracts.Tests + readiness tests, E Tooling/docs/gitlinks.

Readiness gate: `python3 tools/check-story-review-readiness.py _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md` — PASS; see the generated evidence block below. Floor, not proof of acceptance.

**Patch**

- [x] [Review][Patch] Standard setup adapters never compare `CanonicalIntent` for administrator authorization, and the HTTP admission test never conflicts a changed admin flag [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:96] — `Every_setup_adapter_publishes_its_stable_descriptor_contract` overlays `CommandType` onto an `ActivationCommand` and asserts only `AdapterId`/`OperationId`/`DescriptorVersion`. `Activation_intent_excludes_dependency_evidence_but_keeps_payload_authorization_and_version` pins admin `true` vs `false` only for `ActivateAgent`. Emptying `StandardSemanticExtensionKeys()` would still pass. `Real_gateway_HTTP_path_replays_the_same_intent_and_conflicts_changed_semantics_without_a_second_execution` posts only `ActivateAgent` and its `conflicts` array is payload `{value:2}` and version `"8"` — no HTTP 409 for `actor:agentsAdmin=false`. Same claim from Verification Gap, Blind Hunter, and Acceptance Auditor.
- [x] [Review][Patch] Reserved-extension `Accepts` has no successful case for activation verdict or canonical version values [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:267] — the theory pins `actor:agentsAdmin=true` and several negatives (`valid`, `"07"`, Update+`ProviderSelectionValidation`). There is no `expected: true` row for `ProviderSelectionValidation=Valid`, `ApproverPolicyValidation=Valid`, or `ActivationExpectedConfigurationVersion=7`. A regression that rejects the live activation extensions still leaves this suite green.
- [x] [Review][Patch] Split-provider isolation is still tautological on the HTTP domain host and unproven on the live-configured Agents host [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:452] — `BuildDomainApp` maps a stub `/process` and never calls `AddAgentSetupServices`, so `GetServices<IIdempotencyIntentAdapter>()`/`ITrustedCommandExtensionPolicy` empty holds for any Server registration. `Gateway_registration_is_explicit_idempotent_and_owns_all_five_setup_adapters` composes Agents with an empty configuration. `A_configured_gateway_resolves_the_live_dispatcher_and_administration_operations` never asserts those gateway seams are absent. Round 9 already patched this class of vacuity once. Same claim from Blind Hunter and Acceptance Auditor.
- [x] [Review][Patch] Non-activate write handlers are not asserted to omit `X-Expected-Configuration-Version` [test/Hexalith.Agents.Server.Tests/AgentsOperationEndpointsTests.cs:419] — the metadata test requires the header on `/activate` and is silent on create/update/response-mode/disable. Production omits `[FromHeader]` there (`AgentsOperationEndpoints.cs:71-132`); adding it would bind the activation fence on those routes unnoticed. Edge Case Hunter.
- [x] [Review][Patch] `A_write_then_projection_then_read_reaches_projection_confirmed` confirms a seeded version, not the write receipt [test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs:153] — the constructor stub returns `Applied` at version 4; the test discards the write result, seeds version 2, and reads `expectedConfigurationVersion: 2`. AC3's eventful-write row is poll-until-**that** receipt version. Acceptance Auditor.
- [x] [Review][Patch] MSBuild and package-authority child processes wait forever and parse stderr as JSON [test/Hexalith.Agents.Server.Tests/BuildContractConformanceTests.cs:322] — `EvaluateMsBuild` concatenates stdout+stderr then `JsonDocument.Parse`; `RunProcess` and `PackageVersionCentralizationTests` (`:131`) call `WaitForExit()` with no timeout. A warning on stderr throws `JsonException` on a passing evaluation; a stuck `dotnet`/`pwsh` hangs the suite. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] `AppHostSecurityTopologyTests` never forbids `AddAgentsEventStore` on the domain host [test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs:23] — `Program.cs` is already scanned to keep the deferred status reader off the host, but nothing forbids registering gateway admission adapters there. AC1 / **Never** register admission adapters only in `Hexalith.Agents.Server`. Blind Hunter.

**Deferred**

- [x] [Review][Defer] Typed `Rejected` is proven only against a substitute; the composed host still registers `DeferredAgentCommandStatusReader` [test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs:565] — deferred: pre-existing, carried. `A_domain_rejection_is_reported_as_rejected_rather_than_retryable_unverifiable` injects `_statusReader.WasRejectedAsync → true`. No composition test resolves `IAgentCommandStatusReader`; `AddAgentSetupServices` `TryAddSingleton`s `DeferredAgentCommandStatusReader`, which cannot produce `Rejected`. Owned by DW-7, DW-19, DW-24, and DW-25.
- [x] [Review][Defer] Never-admitted stale/newer activation is unproven on the HTTP split-provider fabric [test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs:452] — deferred: the stub `BuildDomainApp` always returns `Accepted` + `Applied` at version 8, so a first execution against newer state stays green. Aggregate fence proof already lives in `AgentLifecycleConfigurationVersionTests` (Group D3). A real never-admitted HTTP proof needs the platform-owned domain processor, owned by Story 5.6 / DW-21.

###### Rejected

- HTTP test swallows `IdempotencyConflictException` into a bare 409 instead of EventStore `ProblemDetails` — `low`. The test already fails if admission does not conflict; wiring `IdempotencyConflictExceptionHandler` is EventStore host complexity, not an Agents D1 pin.
- `AddAgentsEventStore` silently keeps the first AppId on a second call with a different id — `false`. `TryAddEnumerable` idempotence for identical composition is what the test claims; Group B already rejected multi-app registration as undemonstrated misuse.
- Catalog composition uses `ShouldNotBeOfType<EventStoreProviderCatalogOperations>` rather than locking `UnavailableProviderCatalogOperations` — `low`. Round 9's pin is exactly "not the EventStore writer"; a third live type is speculative. Disable/enable/update catalog writes are the same unavailable object (DW-14 / Story 5.3).
- Unconfigured host no longer asserts `IProviderCatalogOperations` is missing — `false`. `TryAddSingleton(AgentsClient.Unavailable().ProviderCatalog)` always registers a fail-closed instance; "missing" is the wrong shape.
- `Claims` is invoked through reflection — `false`. `ITrustedCommandExtensionPolicy.Claims` exists; a missing method fails `ShouldNotBeNull`. The missing *Accepts* happy paths are the real gap, filed as a patch.
- `AttemptReplayAsync` non-admin deny and `ExpectedConfigurationVersion <= 0` throw are untested — `low`. `ActivateCoreAsync` / `WriteAsync` already deny unauthorized callers and reject non-positive versions before replay; the branches are defensive.
- `A_later_projected_version_confirms_the_original_command_derived_target` only runs `GetAgentStatusQuery` — `false`. Both handlers share `ReadExpectedConfigurationVersion` on `AgentSetupQueryHandlerBase`; `Both_setup_queries_answer_with_the_same_authoritative_truth` already pairs them.
- Omitted `X-Correlation-ID` / `Idempotency-Key` success path, and activation's missing `application/problem+json` content-type check — `low`. Invalid/duplicate headers are already pinned; minting identities on omit is the first-submit path, not AC2 retry identity.
- `RootCheckoutShouldLoadTheSharedEventStoreVersion` hard-codes `3.106.0` / floor tests are fail-only — `false`. The checkout test is the pass case for the published floor; a catalog bump is supposed to update it.
- `PackageInventoryTests` Story 5.1 floors 573/549 were not raised for new D1 tests — `false`. `eng/verify-story-5.2.ps1` `$focusedSuites` already names the new Server.Tests classes; the 5.1 floors are the 5.1 baseline by design.
- `ServerSerializationConformanceTests` skips static properties / EventStore / locally built options — `false`. Every Server production bag is a static field (`_jsonOptions` / `s_jsonOptions`). No property-hosted bag exists. Query-test `_json` is a test deserializer, not a production options bag.
- Fail-closed composition omits AppId `" "` / Dapr tests do not assert URI/method/body — `low`. Whitespace hits the same `IsNullOrWhiteSpace(appId)` branch as a missing id; the client owns the invoke path, the composition test owns identity headers.
- `duplicate-effect` / `duplicate-version` fixtures never reach `TryGetUniqueProperty` — `false`. Those cases pass as `UnableToVerify`; `EnumerateObject` still sees the duplicates on this runtime.
- `The_real_domain_result_payload_is_understood_at_the_operations_boundary` submits `DisableAgent` with a `CreateAgent` payload — `false`. Both write `AgentSetupDomainResult.ResultPayload` with the shared property-name constants; a Disable-only rename cannot drift those keys.
- `WasRejectedAsync(Arg.Any<string>())` never pins the receipt message id — `low`. The production call uses `receipt.MessageId`; unlikely in everyday use.
- `CapturingHandler` `SingleOrDefault` throws on multiple `dapr-app-id` values — `low`. Duplicate headers still fail the test, just with a less specific exception.
- Unknown `InlineData` scenario names reuse the wrong-case payload — `low`. The default arm still fail-closes as `UnableToVerify`; no current scenario is unnamed.
- `AgentSetupViewFactory` later-version `ProjectionConfirmed` overclaims that version 5 proves version 4 applied — `false`. `behind` is `ConfigurationVersion < expected`; confirming N once the projection is at N+1 is the frozen catch-up contract. Aggregate versions increment by one; skipped intermediates are not shown.
- Newer-projection retry asserts receipt version 3 rather than retained N — `false`. Operations reports the gateway receipt; the mock returns 3 because the test asked `CaptureSubmit(configurationVersion: 3)`. Replay vs first-execution is EventStore + the aggregate fence (D3).
- Exact-N activation with no projected selection reports `Applied` — `false`. Dispatching `Unknown` verdicts for the aggregate to refuse is the documented operations contract; the mock Applied is isolation, not a false confirmation in production.
- Same-key Disable does not prove EventStore "no second event" — `false`. This is an operations-layer unit test; persisted end-state is the live host (Story 5.6). The test does pin identical forwarded message ids.
- Foreign / not-created projections are never exercised as newer than N — `false`. `ActivateCoreAsync` rejects null, `!IsCreated`, and identity mismatch *before* the newer-version replay lane; a foreign row at version 3 cannot call `AttemptReplayAsync`.
- AC4 aggregate fence, AC6 retained retry attempt, and AC3 8 s UI exhaustion are unproven in D1 — `false` as D1 defects. Aggregate fence is `AgentLifecycleConfigurationVersionTests` (D3). Retry retention and catch-up UX are UI tests (D2).
- Several `CaptureDispatch` helpers still return hardcoded `"corr-1"`/`"msg-1"` — `low`. Pre-existing orchestrator fixtures; provider-selection tests already bind envelope identities. Not introduced as a D1 behavior bug.

###### Review Findings

Code review of Story 5.2 **group D2** (`test/Hexalith.Agents.UI.Tests/**` only, `599208d` → working tree), 2026-09-21. Four layers, none failed. Remaining groups: D3 Agents.Tests + Contracts.Tests + readiness tests, E Tooling/docs/gitlinks.

Readiness gate: `python3 tools/check-story-review-readiness.py _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md` — PASS; see the generated evidence block below. Floor, not proof of acceptance.

**Patch**

- [x] [Review][Patch] Projection confirmation never asserts that the retained attempt is released [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:517] — after `Agents.Config.Write.Confirmed`, no test asserts a `HasUnresolvedAttempt`-gated control is enabled again. Deleting `ReleaseAttempt` from the two confirmation branches leaves the administrator locked out with recovery hidden. Verification Gap.
- [x] [Review][Patch] Abandon of a configuration write never asserts restoration of the write-only instructions draft [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:1341] — `Unable_to_verify_retains_and_blocks_the_exact_attempt_until_retry_or_abandon` clicks Abandon and checks re-enabled actions, never the instructions `value`. `ReleaseAttempt(restoreInstructionsDraft: false)` would drop the only copy of the text. Verification Gap.
- [x] [Review][Patch] In-flight refresh announcement is never observed by a running test [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:1461] — `Agents.Config.Write.Refreshing` is only in the `.resx` key list. Stall `GetSetupAsync` on the Refresh click and assert the live region before the read completes. Verification Gap and Blind Hunter.
- [x] [Review][Patch] Catch-up that returns a terminal inspection result does not pin Refresh [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:1074] — `A_terminal_retry_result_stops_polling_and_renders_the_typed_failure` asserts Retry/Abandon and AwaitingProjection, not `[data-testid='agents-config-write-refresh']`. Gating Refresh on a non-null setup would drop the only non-resubmitting recovery. Verification Gap.
- [x] [Review][Patch] Retry mask omits `Unavailable` and `UnableToVerify` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:759] — `Retrying_an_accepted_pending_attempt_never_erases_its_acceptance` covers Conflict/ValidationFailed/AlreadyApplied only, while production comments and the mask include those two replay-consistency outcomes. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] Activate/Disable catch-up tests still treat displayed N+1 as the poll target [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:451] — `Submitting_a_response_mode_change_rereads_at_the_accepted_version` uses receipt `7` vs displayed `3`. `Accepted()` still hardcodes target `4` with displayed `3`, so Activate/Disable/immediate-confirmation still pass if the UI polls local `3+1`. Violates AC3 / local N+1 forbidden. Acceptance Auditor.
- [x] [Review][Patch] `Stale` → `Conflict` is omitted from both client-gateway write-mapping theories [test/Hexalith.Agents.UI.Tests/AgentsClientSetupGatewayTests.cs:244] — `ToWriteStatus` maps `AgentOperationStatus.Stale` to `Conflict` in setup and provider-catalog gateways; the theories list `Conflict` from `ErrorCode.Conflict` only. Removing the `Stale` arm leaves the suites green. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] `DeferredGatewayTests` never calls the deferred setup write members [test/Hexalith.Agents.UI.Tests/DeferredGatewayTests.cs:46] — reads now assert `Unavailable`, but `UpdateConfigurationAsync` / `ConfigureResponseModeAsync` / `ActivateAsync` / `DisableAsync` (plain and options overloads) are unenforced. Catalog writes in the same file already pin fail-closed. Blind Hunter.
- [x] [Review][Patch] Activation and configuration retry tests never assert `CorrelationId != IdempotencyKey` [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:493] — each identity is regex-checked independently, so minting the same ULID twice still passes. Blind Hunter.
- [x] [Review][Patch] No first-write `Conflict` case shows terminal release with no Retry [test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs:328] — `A_terminal_configuration_failure_restores_the_exact_draft_and_reenables_editing` covers `ValidationFailed` only. `Conflict` shares `IsTerminalWriteFailure` but a Conflict-only removal would keep Retry on a first-write denial. Blind Hunter.
- [x] [Review][Patch] `LegacyGatewayImplementationsFailClosedForRetainedMetadataOverloads` is PascalCase [test/Hexalith.Agents.UI.Tests/AgentsClientSetupGatewayTests.cs:278] — the rest of the UI tests are snake_case. Blind Hunter.
- [x] [Review][Patch] `An_accepted_write_carries_the_servers_acceptance_and_the_submitted_stage` still says submitted [test/Hexalith.Agents.UI.Tests/AgentsClientSetupGatewayTests.cs:102] — the body now asserts `AuthoritativePending`. Blind Hunter.

###### Rejected

- `DidNotReceive().GetSetupAsync(Arg.Any<int>(), …)` does not match `int?`, so no-op and unverifiable tests still pass if catch-up runs — `false`. Empirically `Arg.Any<int>()` matches `GetSetupAsync(3)`/`GetSetupAsync(4)` and fails `DidNotReceive`; only a null-version read slips through, and production catch-up always passes the receipt `int`. Same claim from Blind Hunter, Edge Case Hunter, and Acceptance Auditor.
- `An_unresolved_attempt_disables_every_mutable_configuration_control` never asserts Activate/Disable/Save/Retry — `false`. Sibling tests (`Unable_to_verify_…`, `A_gateway_that_throws_…`) already pin those controls; this test owns the four draft fields.
- `Write_status_live_region_…` never asserts Retry/Abandon present and Refresh absent for `UnableToVerify` — `false`. This test pins the live-region split; `Unable_to_verify_…` and `An_already_applied_receipt_…` pin recovery membership.
- Exact-options reuse is only asserted for Activate; configuration/response-mode retries never check `ExpectedConfigurationVersion`; Disable has no retry test — `false`. The activation fence is Activate-only by design; configuration and response-mode retries already reuse the same options object through `SubmitAsync`, which Disable also uses.
- `An_acceptance_without_verified_effect_and_target` omits `AlreadyApplied` with a missing/non-positive target — `false`. That input hits the same `TargetConfigurationVersion is not > 0` arm as `Applied` + null/0/-1, already in the theory.
- `AgentsClientProviderCatalogGatewayTests` still asserts `Submitted` and never covers Create/Update — `false`. `ProviderCatalogCommandAcceptance` is documented as always `Submitted` (Story 5.3 / DW-14); Create/Update share `WriteAsync` with the Enable/Disable cases that already run.
- Stalled 8s catch-up still claims `ProjectionConfirmed` — `false`. The last completed setup read is still the pre-write confirmed snapshot (default fixture at version 3); the write banner is `AwaitingProjection`, not `Write.Confirmed`. Same claim from Blind Hunter and Acceptance Auditor.
- There is no abandon of an accepted `AwaitingProjection` configuration write — `false` as a distinct defect. `AbandonAttempt` is the same path already clicked in `Unable_to_verify_…`; the real hole is the missing instructions-value assertion, filed as a patch.
- `A_throwing_refresh_…` never checks that Retry is enabled — `false`. Retry is present and shares `_busy` with Refresh/Abandon, which the same test asserts are enabled.
- Nothing asserts the page never calls the throwing no-options overloads — `false`. Tests that capture `ActivateAsync(AgentOperationOptions, …)` (and siblings) already fail if the no-options members are used.
- `Accepted()` still uses `"agent-1"` / `"message-1"` / `"correlation-1"` rather than ULIDs — `false`. That helper is stubbed server evidence, not the page-minted ULID pair.
- `Activation_is_disabled_when_the_displayed_configuration_version_is_not_positive` only uses version `0`, not negative — `false`. Production uses `configurationVersion <= 0`; zero is already in that branch. Edge Case Hunter.
- That same test never asserts a click does not call `ActivateAsync` — `false`. The user-facing contract is the disabled attribute; a click on a disabled Fluent button is not the everyday path.

###### Review Findings

Code review of Story 5.2 **group D3** (`test/Hexalith.Agents.Tests/**`, `tests/tooling/story_review_readiness/**`, and `tools/check-story-review-readiness.py`; `599208d` → working tree), 2026-09-21. Four layers, none failed. Remaining group: E Tooling/docs/gitlinks. Contracts.Tests was already reviewed with group A.

Readiness gate: `python3 tools/check-story-review-readiness.py _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md` — PASS; see the generated evidence block below. Floor, not proof of acceptance.

**Patch**

- [x] [Review][Patch] Already-active `ActivateAgent` with a stale or future expected version is not pinned against the fence [test/Hexalith.Agents.Tests/AgentLifecycleConfigurationVersionTests.cs:114] — production compares expected N before the already-active no-op (`AgentAggregate.cs:231-249`), but `Activate_already_active_is_already_applied` and `RepeatedLifecycleCommandsAreNoOpsAndDoNotIncrementConfigurationVersion` send a matching N, and the mismatch theories use `StateWithSelectedProvider` (Draft). Swapping the no-op above the fence still leaves those tests green; a stale retry against an Active agent would ship as `AlreadyApplied` instead of `AgentActivationConfigurationVersionMismatchRejection`. Blind Hunter, Verification Gap, and Acceptance Auditor.
- [x] [Review][Patch] Failed `git diff` after a declared `baseline_commit` is not exercised [tools/check-story-review-readiness.py:790] — `git_diff_paths` raises on a non-zero status, but `FakeRunner` always returns 0 and `parse_diff_name_status_z(b"")` is empty, so dropping the raise shrinks the File List union to `git status` and none of the BaselineGateTests fail. Verification Gap and Blind Hunter.
- [x] [Review][Patch] A single green/pass total with no slash is not treated as unmanaged evidence [tools/check-story-review-readiness.py:48] — the green/pass pattern requires a slash-separated ratio, so it flags a pass/total form while missing the equivalent green/pass phrase followed by one bare total. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] Applied `ResultPayload` is not taken through the domain-service wire hop the new test claims to cover [test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs:67] — `Noop_result_payload_survives_the_domain_service_wire_contract` comments that `FromDomainResult` preserves payload for `IsSuccess` as well as `IsNoOp`, but `[MemberData(nameof(NoOpCommandNames))]` never drives an eventful Applied result. Eventful cases assert `DomainResult.ResultPayload` only. Blind Hunter and Acceptance Auditor.
- [x] [Review][Patch] Unmanaged-count failures still say they were found in Dev Agent Record [tools/check-story-review-readiness.py:834] — `unmanaged_count_claims` now scans every line except the generated block and File List, but `execute_gate` still raises `Unmanaged numeric test-count claims found in Dev Agent Record`. `test_unmanaged_claim_fails_before_build_and_preserves_story` only matches `Unmanaged numeric`. Blind Hunter, Verification Gap, and Acceptance Auditor.
- [x] [Review][Patch] A git error on the forward ancestry probe is reported as a non-ancestor baseline [tools/check-story-review-readiness.py:776] — `if ancestry.returncode != 0` maps 128 to "not an ancestor of HEAD", while the reverse probe maps any code other than 0/1 to "Unable to verify". Blind Hunter and Edge Case Hunter.

###### Rejected

- Envelope / `SelectEnvelope` / `ActivateEnvelope` stamp magic defaults (`1` / `5` / `1`) and several `ActivateAgent` call sites omit N — `low`. Current fixtures match those defaults (`StateWith` is version 1; `StateWithSelectedProvider` is version 5), so a composition drift fails loudly. Dedicated fence tests already pass `state.ConfigurationVersion`. Updating every omitted call site is churn without a demonstrated fence hole. Same claim from Blind Hunter and Acceptance Auditor (the AC4 production framing is false: those envelopes still send an exact match).
- `WithCurrentActivationVersion` overwrites retained N on every `ProcessAndApplyAsync` path, so E2E cannot represent a stale fence — `false` as an AC4 production defect. The helper is test-only; `Handle` mismatch tests retain N. `ProcessAsync` is reflection dispatch already exercised by happy-path `ProcessAndApplyAsync`; the aggregate decision under review is `Handle`. Acceptance Auditor and Blind Hunter.
- Canonical-version theory omits `"5 "`, `"5.0"`, `"1e2"`, overflow, and a version-1 `delta = -1` (0) — `false`. `NumberStyles.None` plus the canonical round-trip already reject those forms the same way as covered `" 5"` / `"0"` / `"05"`. Zero is `InvalidAgentConfigurationRejection`, not a mismatch, and that path is already in `Activation_requires_a_canonical_positive_expected_configuration_version`. Blind Hunter.
- Canonical-version theory never asserts the rejection reason string — `low`. It already requires `InvalidAgentConfigurationRejection`. Blind Hunter.
- `AssertPayload` never feeds `AgentSetupDomainResult.ResultPayload` into `TryParseSetupResult` — `false`. Round 2 already closed that seam in Server tests (`TheRealDomainResultPayloadIsUnderstoodAtTheOperationsBoundary`). D3 domain tests own the aggregate JSON shape; the operations parser is D1. Blind Hunter.
- `Domain_rejection_carries_no_result_payload` only uses `UpdateAgentConfiguration` against null state — `low`. Mismatch and canonical-version failures use `DomainResult.Rejection` / `Invalid`, which carry no payload by construction; one rejection fact already pins `ResultPayload` null. Blind Hunter.
- `Never_admitted_replay_lane_attempt_is_rejected_by_the_version_fence_before_dependency_gates` does not implement AC7 admission/replay — `false`. This D3 fact is the aggregate half of AC7 (never-admitted command reaches `Handle` and is rejected by the N fence before dependency gates). EventStore admission/replay belongs to D1 / Story 5.6 / DW-21. Acceptance Auditor.
- That same test does not `ApplyAll` the mismatch rejection — `false`. `Activation_rejects_stale_and_future_configuration_versions_before_lifecycle_gates` already `ApplyAll`s `AgentActivationConfigurationVersionMismatchRejection`. Blind Hunter.
- Mismatch tests never assert `result.IsRejection` or `rejection.AgentId` — `low`. `Events.Single().ShouldBeOfType<AgentActivationConfigurationVersionMismatchRejection>()` already requires the typed rejection; `AgentId` is the fixture constant. Blind Hunter.
- `SelectEnvelope` / `ActivateEnvelope` XML comments were not updated for the fence parameters — `low`. The C# signatures expose the defaults; this is test-helper documentation. Blind Hunter.
- `execute_gate` still runs the full suite before File List comparison — `low`. Unresolvable baselines already fail before the Release build; a matching File List is the everyday path. Blind Hunter.
- No test that a missing `baseline_commit` never invokes `git diff` — `low`. Without a baseline the committed union is not part of the contract; an extra empty diff does not change `git status` matching. Blind Hunter.
- `test_path_committed_since_baseline_but_absent_from_file_list_still_fails` does not assert the story bytes were left untouched — `low`. Mismatch raises before `atomic_write_story`; sibling baseline failures already pin preservation. Blind Hunter.
- `parse_baseline_commit` ignores YAML `baseline_commit :` (space before the colon) — `false`. The gate's key is `^baseline_commit:`; that is the form every story in this repo declares. An unrecognized key correctly means no baseline. Blind Hunter and Edge Case Hunter.
- Quoted `baseline_commit` followed by another token silently drops the rest — `low`. Malformed frontmatter is not everyday; the fix adds a trailing-token guard. Edge Case Hunter.
- `FakeRunner` answers every `git rev-parse` with the same SHA — `low`. `test_committed_baseline_changes_join_the_working_tree_change_set` already requires the resolved full SHA on the two-dot `git diff` range, so skipping resolve still fails. Blind Hunter.

###### Review Findings

Code review of Story 5.2 **core domain/contracts/EventStore chunk** (`src/Hexalith.Agents/**`,
`src/Hexalith.Agents.Contracts/**`, `src/Hexalith.Agents.EventStore/**`, and direct domain/contract tests;
`599208d` → `7433af0`), 2026-09-21. Four layers, none failed. The Server/API, UI, verification tooling,
build/release, lockfile, planning-artifact, and submodule-pointer chunks remain for follow-up runs.

Readiness gate: `python3 tools/check-story-review-readiness.py _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md` — PASS; see the generated evidence block below. Floor, not proof of acceptance.

**Patch**

- [x] [Review][Patch] Canonical idempotency intent preserves JSON spelling instead of normalizing the declared command semantics, so equivalent payload casing can conflict under the same key [src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs:50]
- [x] [Review][Patch] Numeric legacy compatibility depends on implicit enum ordinals, so a future insertion can silently reinterpret an already-shipped payload [src/Hexalith.Agents.Contracts/Agent/AgentSetupTruthState.cs:29]
- [x] [Review][Patch] The tolerant enum converter is not total for valid wide or unsigned enum backing types and can degrade declared numeric values or throw on unsigned extremes [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs:35]
- [x] [Review][Patch] `AddAgentsEventStore` accepts a whitespace-padded app id that can never match the canonical Dapr caller claim [src/Hexalith.Agents.EventStore/AgentsEventStoreServiceCollectionExtensions.cs:20]
- [x] [Review][Patch] Re-registering `AddAgentsEventStore` with a different app id silently keeps the first trusted policy instead of rejecting conflicting gateway configuration [src/Hexalith.Agents.EventStore/AgentsEventStoreServiceCollectionExtensions.cs:30]

###### Rejected

- `AgentSetupWriteStatus.Submitted = 0` makes a default status look successful — `false`. This is a pre-existing in-process UI result enum, not part of the Story 5.2 serialized transport graph; production keeps pending state nullable and creates every result explicitly.
- `AgentSetupWriteResult` permits inconsistent status/acceptance combinations — `false`. The record explicitly assigns verification to the gateway, and every production gateway path either supplies verified effect/version evidence or returns `UnableToVerify`; no current caller constructs the claimed inconsistent state.
- A legacy `AgentCommandAcceptance` becomes a success-like submitted result — `false`. `AgentsClientSetupGateway.WriteAsync` rejects `Unknown` effect or a missing/non-positive target version before calling `Submitted`.
- Declared enum aliases can degrade to `Unknown` because `Enum.GetName` returns only one alias — `low`. No guarded contract enum declares aliases, and broadening the accepted wire-name set for hypothetical aliases is not worth adding policy complexity in this slice.
- The fallback converter factory ignores a configured enum naming policy — `low`. No production serializer configures such a policy, while guarded enums intentionally emit their canonical declared names; changing that contract would require new public configuration semantics.
- Internal EventStore integration types lack XML summaries — `low`. The build succeeds and the omission has no runtime or consumer-facing consequence; adding documentation-only churn is not warranted here.
- `UnrecognizedEnumPayloads` requires every discovered enum to have two nonzero members — `low`. Every current guarded enum satisfies the precondition, and a future one-member enum would fail loudly during test discovery rather than weakening production behavior.
- `AnOptionsBagWithOnlyTheStringConverterStillThrows` pins an undesirable framework behavior — `false`. The test intentionally proves why the fallback factory must precede the framework converter on the repository's pinned .NET version; a future framework behavior change would legitimately require revisiting that assertion.
- The setup-result theories use hand-maintained handler case lists — `low`. The lists currently cover all twelve aggregate setup handlers; a reflection completeness mechanism would add disproportionate test complexity for a hypothetical future handler.
- `AgentSetupDomainResult.Validate` failure branches lack focused tests — `low`. Current factories make event-bearing no-ops unconstructable and all production callers provide positive versions and eventful applied results; extra defensive-guard tests would not close a demonstrated behavior gap.
- Structured malformed enum tokens are tested only at the root, not before a later property — `low`. The converter directly calls `Utf8JsonReader.Skip`, and the existing object/array cases prove tolerant consumption; a containing-record fixture would add coverage without exposing a defect.
- The edge-case report independently claims inconsistent `AgentSetupWriteResult` combinations can reach the UI — `false`. Production reaches this record only through the validating gateway or retained verified acceptance, so the reported bad outcome is not reachable.
- Configuration version overflows after `Int32.MaxValue` mutations — `low`. The arithmetic can eventually fail, but reaching more than two billion changes to one Agent is not an everyday path, and defining a new version-exhaustion domain policy is disproportionate to this story.

###### Review Findings

Code review of Story 5.2 **group E1** (build/CI/release configuration and submodule gitlinks:
`.github/**`, `.releaserc.json`, `Directory.Build.props`, `Directory.Packages.props`,
`Hexalith.Agents.slnx`, `commitlint.config.mjs`, `global.json`, `package.json`, `eng/**`, and the
`references/*` gitlinks; `599208d` -> working tree), 2026-09-22. Four layers, none failed.
Remaining group E sub-chunks: E2 release scripts and tooling contract tests, E3 docs and planning
artifacts, E4 `package-lock.json`.

Readiness gate: `python3 tools/check-story-review-readiness.py _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md` -- PASS; see the generated evidence block below. Floor, not proof of acceptance.

**Patch**

- [x] [Review][Patch] Focused-test floors and skip rejection are enforced by no automated lane, and the source-mode-only Server suites are compiled out of every CI build [eng/verify-story.ps1:18] -- `eng/verify-story.ps1` is the only place that passes `--minimum-expected-tests` and `--fail-skips on`, and no workflow invokes it: `.github/workflows/ci.yml` delegates to the pinned `domain-ci.yml`, whose Microsoft.Testing.Platform step passes neither and exposes no input for them, and the only `eng/` call in CI is `./eng/verify-story-5.2.ps1 -PackageFloorOnly`. `PackageInventoryTests` pins the floor numbers by reading the script text, never by executing it. Compounding it, `Directory.Build.props:29` forces package mode whenever `GITHUB_ACTIONS` is true, so `HexalithConversationsFromSource` is never true in CI and `test/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj:13` always removes `ConversationClientContextReaderTests.cs` and `ConversationClientResponsePosterTests.cs` from compilation -- exactly the Debug/Release Server delta the new floors encode. Tests that stop being discovered, get skipped, or get compiled out stay green on `main`. Decided: run the floors and `--fail-skips on` in the repo-owned `agents-policy` job, accepting a second test execution in CI so enforcement stays under this repository's control. Verification Gap Reviewer, Edge Case Hunter, and Acceptance Auditor.
- [x] [Review][Patch] The reusable-workflow pin and the checked-in `Hexalith.Builds` gitlink are fourteen commits apart with nothing asserting they agree [.github/workflows/ci.yml:18] -- `ci.yml` and `release.yml` pin `domain-ci.yml`/`domain-release.yml` at `cb91511`, while this change moves `references/Hexalith.Builds` to `410bd59`. The `agents-policy` job then runs `./references/Hexalith.Builds/Tools/validate-consumer-package-authority.ps1` against `./references/Hexalith.Builds/Props/Directory.Packages.props` -- tooling and catalog from the gitlink, workflow logic from the older pin. Decided: move the pin to the current gitlink and add a CI step failing when `git -C references/Hexalith.Builds rev-parse HEAD` differs from the pinned revision, so the coupling is explicit. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] `Invoke-TestClasses` accepts a focused class whose every test was skipped or not run [eng/verify-story-5.2.ps1:293] -- the guard sums `Total:` from the xUnit summary line, which counts skipped and not-run alongside executed, and passes no `-failSkips`. A focused class whose facts all carry `Skip=` yields a positive total, exit zero, and a green gate. The sibling `eng/verify-story.ps1` passes `--fail-skips on`, so the two verifiers disagree about whether a skipped test counts as Story 5.2 evidence -- and the checked-off row above that noted `Total:` includes skipped and not-run did not close it. Acceptance Auditor and Edge Case Hunter.
- [x] [Review][Patch] A frozen release run reports fully green, so an operator cannot tell a dispatch published nothing [.github/workflows/release.yml:24] -- when `vars.HEXALITH_RELEASE_PUBLISH_ENABLED` is not exactly `true`, the gate step writes a `::notice`, every later step in `verify-source` is skipped by its own `if:`, and all downstream jobs are skipped. The dispatch finishes with an all-green run and no step summary. Blind Hunter.
- [x] [Review][Patch] The `agents-policy` job persists checkout credentials and skips the signature audit its release sibling performs [.github/workflows/ci.yml:34] -- every `actions/checkout` in `release.yml` sets `persist-credentials: false` and pairs `npm ci --ignore-scripts` with `npm audit signatures`; this job does neither while running third-party tooling from the same lockfile. Blind Hunter.
- [x] [Review][Patch] `expected-package-count` can drift from the release manifest with every test still green [.github/workflows/release.yml:128] -- the workflow input restates a count that `eng/release-packages.json` already expresses. `PackageInventoryTests` asserts the manifest length against its own expected list and separately asserts the literal `expected-package-count: 6` string, so adding a package and updating the test list leaves the workflow input stale and every test passing; the mismatch surfaces mid-release, after packing and tagging. Derive the input from the manifest, or assert the two agree. Blind Hunter and Edge Case Hunter.
- [x] [Review][Patch] The CI test-project list is never cross-checked against the test projects on disk [.github/workflows/ci.yml:23] -- `unit-test-projects` is tied to reality only by string containment checks in `PackageInventoryTests`. `ModuleLayout.ProjectFiles` already enumerates `test/` from disk, but nothing compares the two, so a test project added later would simply never run in CI and no test would say so. Verification Gap Reviewer.
- [x] [Review][Patch] The verifier's regression run omits the dependency-mode flag its own build step passes [eng/verify-story-5.2.ps1:344] -- the restore and build gates pass `-p:UseHexalithProjectReferences=true`, but the regression `dotnet test ... -c Debug --no-build` does not, so under `GITHUB_ACTIONS` the property defaults to `false` and test evaluation resolves package mode against source-mode build output. Edge Case Hunter.
- [x] [Review][Patch] Verifier gate labels stop at AC4, so the fail-closed, replay, and approver lanes report under the wrong criterion [eng/verify-story-5.2.ps1:154] -- the file's own comment states each class list names the suites that prove one acceptance criterion, but the labels cover AC1 through AC4 only; the classes proving the later criteria are folded into the AC1/AC4 label and the two composition gates carry no criterion at all. Acceptance Auditor.
- [x] [Review][Patch] Dependabot has no `gitsubmodule` ecosystem while its `nuget` entry now has nothing local to update [.github/dependabot.yml:3] -- this change removes every local `PackageVersion` row in favour of the shared catalog, leaving the nuget updater without a manifest row to bump, while the six `references/*` gitlinks this change moves are the repository's real dependency surface and are not covered. Blind Hunter and Edge Case Hunter.

**Deferred**

- [x] [Review][Defer] Three security workflows consume reusable workflows from mutable `@main` refs [.github/workflows/codeql.yml:20] -- deferred: carried from rounds 10 and 13 through 16. `codeql.yml`, `commitlint.yml`, and `dependency-review.yml` float on `@main` while this change pins `ci.yml` and `release.yml` to an exact revision, and `codeql.yml` grants `security-events: write` to an unpinned caller. Upstream movement can alter the security, commit-policy, and dependency gates with no local review. The immutable-revision ledger item remains authoritative. All four layers.
- [x] [Review][Defer] High and critical NuGet audit diagnostics are exempted from warnings-as-errors [Directory.Build.props:17] -- deferred: carried from round 16. `NuGetAudit` and `NuGetAuditMode=all` are enabled in the same property group that appends `NU1901` through `NU1904` to `WarningsNotAsErrors`, so every `-warnaserror` lane reports advisories and passes, and `BuildContractConformanceTests` pins that combination as intended. The story text scopes the audit exception to one inherited advisory, so closing this would also require renegotiating that text. Inherited Story 5.1 build policy. Blind Hunter, Acceptance Auditor, Edge Case Hunter, and Verification Gap Reviewer.
- [x] [Review][Defer] The release planner restates release configuration instead of loading `.releaserc.json` [eng/semantic-release-plan.mjs:41] -- deferred: carried from round 16. The planner hardcodes its own branches and tag format; a probe run in a scratch repository carrying a different `tagFormat` showed the rc file fully overridden. Editing either file alone makes the planner reserve a version the real run never produces, aborting at the reserved-version check after packing. The actionable residue is a tooling test asserting the two sources agree. Inherited release tooling. Blind Hunter, Verification Gap Reviewer, and Edge Case Hunter.
- [x] [Review][Defer] The new commit, release, and test toolchain has no contributor documentation [README.md:1] -- deferred: this change enforces Conventional Commits on pull-request titles and on pushes to `main`, adds a Node toolchain and semantic-release, gates publication behind a repository variable, and switches the test runner, while `README.md` and `AGENTS.md` mention none of it and no `CONTRIBUTING.md` exists. Part of the fix edits agent-context files. Blind Hunter.
- [x] [Review][Defer] The `references/Hexalith.EventStore` gitlink is twenty commits past the `v3.106.0` tag the package floor and the story record as matching [references/Hexalith.EventStore] -- deferred: `git describe --tags` on the gitlink returns `v3.106.0-20-g4bc61d9a`. Debug source mode therefore compiles unreleased EventStore code while Release consumes the published `3.106.0`, so a green source-mode lane does not prove the package-mode lane. Moving the gitlink changes the File List and invalidates the chunk evidence already recorded for this story, so it needs its own run. Edge Case Hunter.

###### Rejected

- `eng/verify-story-5.3.ps1` was edited here but left on the VSTest `--filter` pattern this story replaced -- `low`. The filter is now routed through Microsoft.Testing.Platform, but that is not fail-open: a non-matching filter exits with the zero-tests-ran code, as Acceptance Auditor verified. Converting Story 5.3's loops to the direct-assembly pattern rewrites another story's verifier, and no workflow runs that script.
- Deleting the local `PackageVersion` block silently majors the test stack -- `low`. The shared catalog does carry newer xUnit, test-SDK, NSubstitute, and bunit rows than the removed local ones, but that is the intended consequence of delegating to the single package authority, the whole suite is green on those versions, and the fix is documentation churn in the spec under review.
- The rationale comments deleted with that block are preserved nowhere -- `low`. The FluentUI baseline the comment protected is currently the same version in the shared catalog, so there is no present harm; re-adding prose, or adding a pin test against an upstream-owned row, is churn without a demonstrated defect.
- `GITHUB_ACTIONS` sniffing changes dependency mode and no test covers the branch -- `false`. `BuildContractConformanceTests` evaluates the dependency-mode rules through real `dotnet msbuild -getProperty` runs, including this condition. The genuine harm in that property is the compiled-out Server classes, recorded as a decision item above.
- Promoting `CheckBuildCatalog` to `InitialTargets` makes it fire on every evaluation including the floor gate's item query -- `false`. Probed directly: with all four catalog import paths pointed at a nonexistent file, `dotnet msbuild -getItem:PackageVersion` returned an empty item list and exit zero, so the target never ran.
- The floor gate hides a missing build catalog behind a no-rows message -- `low`. It is fail-closed: zero matching rows throws rather than passing. Only the message is imprecise, and the proposed fix adds a second MSBuild round-trip to improve wording.
- The out-of-repository catalog fallbacks conflict with the root-submodule-only rule -- `false` here. The sibling and parent import paths are deliberate Story 5.1 supported-layout design, raised and rejected in that story's triage, and the floor gate evaluates the effective catalog, which is the stricter check.
- `Hexalith.Agents.EventStore` ships as a package with no test project -- `false`. `test/Hexalith.Agents.Server.Tests` project-references it directly and exercises its registration surface through the gateway integration suite, so the grep tripwire is not its only coverage.
- The release version guard rejects a version carrying both prerelease and build metadata -- `low`. The plus sign is already in the character class; only the combined form is rejected, and with a single `main` branch and no prerelease plugin the release tool never emits build metadata.
- The tag fetch runs on a credential-free checkout and would fail without auth -- `low`. The repository is public, so the unauthenticated fetch of the release tag succeeds.
- A Dependabot nuget pull request would be rejected by the consumer package-authority validator -- `maybe-false`. The validator does reject any consumer `PackageVersion` declaration, but Dependabot updates existing rows rather than adding them, and this change leaves none, so no such pull request is raised. A Dependabot run against this configuration would settle it. The useful half -- that the nuget entry is now inert while submodules are uncovered -- is filed as a patch above.
- The new floor constants carry no explanatory comment, and the shared test props still reference the VSTest SDK and adapter after the runner switch -- `low`. Both are comment or dependency-hygiene churn; removing the adapter packages is not a demonstrated defect and would change how the projects run outside the new runner.

###### Review Findings

Code review of Story 5.2 **product chunk 1** (EventStore integration, Agents contracts, and the domain aggregate; 39 files, +842 / −104, baseline `599208dd` → working tree), 2026-09-22. Four layers, none failed. Remaining chunks: server API and orchestration, UI, tests, EventStore pin and story verifier, planning artifacts, and build/CI/release (group E1 findings above are still open).

✅ Clean review — all layers passed for this chunk. No decision-needed, patch, or defer items.

###### Rejected

- `AgentSetupWriteStatus` uses `Submitted = 0` and has no `Unknown` sentinel — `low`. The public HTTP status is `AgentOperationStatus`, which already degrades to `Unknown = 0`. This enum is set by factories and the UI gateway, not default-initialized on a user path, and inserting `Unknown = 0` would renumber a status callers already treat as accepted.
- `AgentSetupWriteResult.Submitted` treats an unknown effect or missing version as accepted progress — `false`. The only caller, `AgentsClientSetupGateway.WriteAsync`, maps `Effect == Unknown` or a non-positive target version to `UnableToVerify` before `Submitted`. The server success path builds `AgentCommandAcceptance` only after `TryParseSetupResult` requires `Applied` or `AlreadyApplied` and a positive version.
- `Failed` and `AwaitingProjection` accept success-like statuses or a no-op effect — `false`. `AwaitingProjection` has no callers. `Failed` is only called with `Unavailable` or `ToWriteStatus`, which never returns `Submitted`, `AlreadyApplied`, or `AwaitingProjection`.
- The V1 `AgentCommandAcceptance` constructor and four-value `Deconstruct` drop effect and target version — `false`. That constructor is the documented additive shape for older callers. No Agents caller deconstructs the four-value form, and the UI reads the properties after the gateway has rejected unknown effect or a missing version.
- `ExpectedConfigurationVersion` sits outside the positional constructor and accepts non-positive values — `false`. `GetCommandOptions` sets it with an initializer, activation dispatch rejects `is not > 0`, and no Agents caller deconstructs `AgentOperationOptions`.
- The extension policy does not claim `party:linkValidation` or `audit:governanceResolved`, and claims provider and approver verdicts only on `ActivateAgent` — `false`. Live party, provider-selection, approver, content-safety, launch-readiness, and production-like endpoints return `Unavailable` without dispatch. Those keys are not submitted on the five setup commands this policy claims. Group B already rejected the same claim.
- Activation canonical intent omits provider and approver verdicts, so a verdict-only retry replays — `false`. The frozen 2026-09-16 decision requires that replay. Changing the intent would edit the spec.
- `Handle(ActivateAgent)` returns `AlreadyApplied` for an already-active agent before `ComputeActivationBlockers` — `false`. At the matching version that is the specified no-op. Gate checks run on the transition into `Active`; a `Disabled` agent still re-runs them.
- The expected-version fence exists only on `ActivateAgent` — `false`. `AgentOperationOptions` documents that other operations ignore it, and a concurrent bump is what makes a stale activation conflict.
- `CreateIntent` copies a null extension value and the canonical encoder then rejects it — `false`. `Accepts` refuses a null admin, verdict, or version value before admission. The encoder throw is fail-closed for a value the policy never accepts.
- `AddAgentsEventStore` keeps the first app id when called again with a different one — `low`. `TryAddEnumerable` is idempotent for one documented Agents app. A second app id is undemonstrated host misuse, and a multi-app registry would add state this story does not have. Group B already rejected it.
- `AgentSetupDomainResult.Applied` could carry only rejection events — `false`. Rejections go through `DomainResult.Rejection`. `Applied` is only constructed with setup events, and `Validate` already requires a positive version and at least one event.

###### Review Findings

Code review of Story 5.2 **EventStore integration chunk** (`src/Hexalith.Agents.EventStore/` and `references/` gitlinks; 15 files, +251 / −6, baseline `599208dd` → working tree), 2026-09-22. Four layers, none failed. Readiness gate passed earlier (5 projects, 3043/3043, File List 193/193) and is only a floor. Remaining chunks: server orchestration, aggregate and contracts, UI, tests, packaging/tooling/docs.

- [x] [Review][Patch] Setup idempotency hashes the raw JSON payload instead of the semantic command [src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs:52]
- [x] [Review][Patch] Replay retention tier and canonical intent bytes are not pinned outside one process [src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs:27]
- [x] [Review][Patch] Activation-only trusted keys are not tested on create, disable, or response-mode commands [src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs:33]
- [x] [Review][Patch] Administrator extension value "false" is not in the accept theory [src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs:61]
- [x] [Review][Patch] Expected configuration version "0" is not in the accept theory [src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs:81]
- [x] [Review][Patch] A Dapr identity carrying the allow-listed app id plus another app id is not tested [src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs:53]
- [x] [Review][Patch] A non-agent domain is not tested on the setup intent adapter [src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs:32]
- [x] [Review][Patch] The domain host's ban on gateway registration is only a source-text scan [src/Hexalith.Agents.EventStore/AgentsEventStoreServiceCollectionExtensions.cs:20]
- [x] [Review][Defer] Five submodule pins besides EventStore are not shown to be required by this integration [references/Hexalith.Builds] — deferred: maybe-false, medium if true. Settle by rebuilding `Hexalith.Agents.EventStore` against the previous Builds, Commons, Conversations, FrontComposer, and PolymorphicSerializations pins.

###### Rejected

- Accepted activation verdicts are omitted, so a valid activation and a blocked one share a replay — `false`. `ActivationSemanticExtensionKeys` returns only the administrator flag and the expected version. The frozen 2026-09-16 decision and the acceptance criterion require a verdict-only retry to replay.
- `CreateAgent.TenantId` can disagree with the envelope tenant and still be stored — `false` at the adapter. `CreateIntent` only builds the idempotency digest. The event tenant is written by `AgentAggregate.Handle` from the executed payload, which this method does not select.
- `Hexalith.Agents.EventStore` references the whole EventStore gateway host — `false`. `ITrustedCommandExtensionPolicy` and `DaprInternalAuthenticationOptions` are compiled only into `Hexalith.EventStore.Gateway`, and the story requires that package reference.
- The policy leaves `party:linkValidation` and non-setup `actor:agentsAdmin` unclaimed, so those commands fail at the gateway — `false`. `EventStoreAgentAdministrationOperations` returns `Unavailable` from `OutOfScope` for party, provider, approver, content-safety, launch-readiness, and production-like commands and does not dispatch them. The same claim was rejected in the earlier product-chunk review.
- `AddAgentsEventStore` accepts a padded app id that matches no Dapr caller — `low`. A padded id fails closed. Trimming it is an extra guard, and everyday composition passes a single unpadded app id. An earlier round left the same item open; this pass does not promote it.
- A second `AddAgentsEventStore` call with a different app id keeps the first policy — `low`. No owned host registers two app ids. Rejecting the second call would add a branch for undemonstrated misuse. The earlier product-chunk review already rejected this.

###### Review Findings

Code review of Story 5.2 **server orchestration chunk** (`src/Hexalith.Agents.Server/**` only; 46 files, +992 / −404, baseline `599208dd` → working tree), 2026-09-23. Four layers, none failed. The readiness gate passed (5 projects, 3208/3208, File List 200/200); that is only a floor. Remaining chunks: aggregate and contracts, UI and UI tests, Server/Agents/Contracts tests, packaging/tooling/docs, and planning artifacts.

- [x] [Review][Patch] Activation remarks name the reserved key `activation:expectedConfigurationVersion`, but the constant and the gateway policy use `agent:activationExpectedConfigurationVersion` [src/Hexalith.Agents.Server/Application/Agents/AgentActivationProviderRevalidation.cs:29]
- [x] [Review][Patch] No test shows that a status-reader `OperationCanceledException` the caller did not request keeps a payload-less receipt `UnableToVerify` (filed pre-verified by the verification-gap layer). Removing the `when (!cancellationToken.IsCancellationRequested)` catch leaves the suite green. Add a `TaskCanceledException` sibling to `A_status_reader_exception_keeps_a_payload_less_receipt_unverifiable` [test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs:617]
- [x] [Review][Patch] No test shows that a non-canonical correlation id is dropped on a denied setup read or on an out-of-scope command (filed pre-verified by the verification-gap layer). Reverting either site to the raw `options?.CorrelationId` leaves the suite green. Pass `CorrelationId: "not-a-ulid"` and assert `CorrelationId` is null in `An_unauthorized_read_reveals_nothing_about_the_agent` and `Out_of_scope_administration_commands_stay_fail_closed` [test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs:428]
- [x] [Review][Defer] The `Rejected` branch in `WriteAsync` cannot be reached, because every composition registers only `DeferredAgentCommandStatusReader`. A domain-rejected setup command, such as a stale or blocked activation, therefore returns a retryable `UnableToVerify` [src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs:52] — deferred: pre-existing and already tracked by DW-7, DW-12, DW-19, DW-24, and DW-25. Blind Hunter, Edge Case Hunter, and Verification Gap.

###### Rejected

- `AlreadyApplied` is reported as `ProjectionConfirmed` with no projection read — rejected: the fix edits the spec. The frozen matrix no-op row requires stopping without polling. The Group 1 review rejected the same claim.
- A stale activation with no `Idempotency-Key` is dispatched with a freshly minted key that can never replay — `low`. The aggregate's N fence still prevents activation. The endless `UnableToVerify` retry is the DW-7 outcome and becomes `Rejected` once the live reader is bound. A no-dispatch short-circuit would add a branch, and only for API callers that omit the key; the UI always retains one.
- An absent, foreign, or older projection and a gateway 404 all return `Unavailable` — rejected: the fix edits the spec. AC6 requires `Unavailable` for those projection lanes, and the round-16 patch deliberately mapped an unqualified 404 to `Unavailable`.
- Live provider-catalog writes were removed and `EventStoreProviderCatalogOperations` is orphaned — `false`. This is the round-9 decision, pinned by `ProviderCatalogCompositionTests.A_configured_gateway_keeps_catalog_writes_unavailable_while_resolving_projected_reads`; completion is DW-14 / Story 5.3.
- A `BaseUrl` with no `AppId` falls back to Unavailable with no warning — `low`. The Code Map requires this fail-closed fallback. A warning would need a logger in static composition, for a misconfiguration that shows up on the first write.
- Interaction orchestrators do not strip the activation-version key, and Agent-side orchestrators do not strip `audit:governanceResolved` — `false`. `AgentsTrustedCommandExtensionPolicy.Claims` accepts only domain `agent` setup commands, and the activation key only on `ActivateAgent`, so the gateway rejects any other colon key. `AgentsClient.WithProviderCatalog` also keeps interaction operations unavailable.
- Canonical ULID and positive-integer validation is duplicated, and `ParseExpectedConfigurationVersion` silently drops a malformed value — `false`. A dropped value reaches `WriteAsync`, which returns `ValidationFailed` when `requiresExpectedConfigurationVersion` is set. The duplication has no named divergence.
- The HTTP route returns `problem+json` while the SDK returns `ValidationFailed` — `low`. The route validates headers before the client call, as designed. Aligning the two would change the documented 400 contract.
- Only five routes bind the retry headers, and `ReadSetupAsync` validates a correlation id no endpoint passes — `false`. The other routes are `OutOfScope` and never dispatch (rejected in rounds 2 and 4). SDK callers do pass read options.
- Status-reader failures and `UnableToVerify` paths are not logged — `low`. The outcome fails closed correctly. The same item was rejected earlier because a logger dependency is more than a direct correction.
- `ExecuteAsync` and `AttemptReplayAsync` throw on a non-positive version — `false`. `WriteAsync` rejects `ExpectedConfigurationVersion is not > 0` before either one can be reached.
- Comments moved into `AgentDomainHostComposition` still say the dispatcher stays deferred — `false` as a regression. The block was moved verbatim, and the baseline already replaced the dispatcher. The interaction orchestrators have no live entry point.
- Canonical ULIDs embed timing, and a lowercase ULID gets a 400 — `low`. The frozen Boundaries require canonical uppercase ULIDs, and round 4 already documented the timing trade.
- A stale receipt `targetVersion` is not compared with the expected activation version — `false`. The receipt is identity-bound to this message id, and the aggregate executes activation only at exactly N, so an older applied version cannot be produced.
- Cancellation during the status read throws instead of returning `UnableToVerify` — `false`. The caller requested that cancellation, and the dispatch path propagates caller cancellation the same way.
- `ExecuteAsync` enforces the exact-version projection rule only through its single caller — `low`. The only caller enforces it today. The method does not receive the projection, so adding a guard means restructuring it for a hypothetical caller.

###### Review Findings

Code review of Story 5.2 **aggregate and contracts chunk** (`src/Hexalith.Agents/**` and `src/Hexalith.Agents.Contracts/**` only; 31 files, +679 / −153, baseline `599208dd` → HEAD `db88b0f`), 2026-09-23. Four layers, none failed; the Verification Gap layer found no gaps and the Acceptance Auditor found no spec violations. The readiness gate passed (5 projects, 3211/3211, File List 200/200); that is only a floor. Remaining chunks: UI and UI tests, Server/Agents/Contracts tests, packaging/tooling/docs, and planning artifacts.

- [x] [Review][Patch] `AgentLifecycleStateAlreadySetRejection` still documents itself as the deterministic answer to an activate or disable that requests the current lifecycle state. `Handle(ActivateAgent)` at the matching version and `Handle(DisableAgent)` now return `AgentSetupDomainResult.AlreadyApplied` instead, and only `AgentState.Apply` still references the type. Reword the summary to say the event is kept to replay historical streams, so no one maps or reintroduces it as current behaviour [src/Hexalith.Agents.Contracts/Agent/Events/Rejections/AgentLifecycleStateAlreadySetRejection.cs:3]
- [x] [Review][Defer] Six operation enums (`AgentReadinessStatus`, `AgentCallOperationStatus`, `AuditAvailabilityStatus`, `ProposalOperationStatus`, `ProviderModelReadinessStatus`, `OperationalStatusInspectionStatus`) now use `UnknownFallbackEnumConverter`, which reads numeric tokens, but their members after `Unknown = 0` still have implicit ordinals and are not in `ShippedSetupEnumsKeepTheirPinnedOrdinals`. Inserting a member later would silently change what a numeric peer's value means [src/Hexalith.Agents.Contracts/Operations/ProposalOperationStatus.cs:15] — deferred: pre-existing. The replaced `JsonStringEnumConverter` also accepted integers, and spec -3 limits pinning to setup enums
- [x] [Review][Defer] `AgentSetupWriteStatus` keeps `Submitted = 0` with no fallback converter [src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteStatus.cs:8] — deferred: pre-existing and carried on DW-11. The enum never crosses HTTP, and every factory call site passes a non-success status or a gateway-verified acceptance
- [x] [Review][Defer] `AgentInspectionStatus` keeps `Success = 0` with no fallback converter [src/Hexalith.Agents.Contracts/Agent/AgentInspectionStatus.cs:11] — deferred: pre-existing, deliberately excluded and carried on DW-13, because a fallback to zero would fail open
- [x] [Review][Defer] `AgentActivationConfigurationVersionMismatchRejection` is not mapped to `Stale` or `Conflict`, so a stale activation reaches the administrator as retryable `UnableToVerify` [src/Hexalith.Agents/Agent/AgentAggregate.cs:1227] — deferred: pre-existing and carried on DW-7, DW-12, and DW-25. It becomes reachable only when the live command-status reader is bound
- [x] [Review][Defer] Agent setup-event enums (`ContentSafetyFailureHandling`, `CostControlPosture`, `ApproverPolicySourceKind`, and siblings) still declare the throwing `JsonStringEnumConverter` [src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverterFactory.cs:1099] — deferred: pre-existing and carried on DW-23

###### Rejected

- `AgentSetupWriteResult.Failed` accepts `Submitted`, `AlreadyApplied`, or `AwaitingProjection` — `false`. Every caller passes `Unavailable`, `UnableToVerify`, or `ToWriteStatus`, and `ToWriteStatus` never returns a success-like status (`AgentsClientSetupGateway.cs:139-147`).
- `Submitted` and `AwaitingProjection` do not check that the acceptance carries a known effect and a positive target — `false`. `AgentsClientSetupGateway.WriteAsync` maps an unknown effect or a non-positive target to `UnableToVerify` before it calls `Submitted`, and `AwaitingProjection` has no production caller. Earlier rounds rejected the same claim.
- `AgentCommandAcceptance` allows `TruthState` and `Effect` to disagree — `false`. The only production constructor (`EventStoreAgentAdministrationOperations.cs:403`) derives `TruthState` from `effect`.
- A no-op reports `ProjectionConfirmed` while the projection may still lag behind the unchanged version — rejected: the fix edits the spec. The frozen matrix no-op row requires stopping without polling, and the `AgentSetupTruthState` remarks already state that this stage does not prove a read was performed.
- An activation retried with a new idempotency key after a lost acknowledgement gets a mismatch instead of `AlreadyApplied` — `false`. The frozen matrix requires a retry to reuse the same key and N, and EventStore replays that pair. A never-admitted stale command is specified to conflict and require a reload.
- The fallback converter does not override `ReadAsPropertyName` / `WriteAsPropertyName` — `false`. No `Dictionary` in `src/` or `test/` is keyed by any contract enum that uses the converter.
- The converter does not enforce `Unknown` at zero, and `Write` hides undefined values — `false`. `Every_unknown_fallback_converter_is_self_typed_and_has_unknown_at_zero` enforces the precondition for every enum that declares the converter. Degrading an undefined value to the sentinel is the documented design.
- `ProviderCatalogWriteResult` was not updated for the new statuses — `false`. It exposes only `Submitted` and `Failed`, and the UI gateway passes `UnableToVerify` only to `Failed`, whose acceptance is null, which matches the type's documentation. The file is not in this diff.
- The canonical-ULID and positive-version rules in `AgentOperationOptions` are not validated — `false`. The HTTP routes validate the retry headers, and `WriteAsync` rejects `ExpectedConfigurationVersion is not > 0`. The remarks already state that other operations ignore that property.
- The result-payload shape is not locked between the domain writer and the server reader — `false`. Both sides bind to the `AgentSetupResultPayload` constants. `AgentSetupDomainResultTests` pins the payload, and the gateway integration tests compare the replayed and original receipt payloads.
- `AgentSetupTruthState.Submitted` is never produced — `false`. `EventStoreProviderCatalogOperations.cs:231` produces it for catalog acceptances.
- `AgentSetupDomainResult.Applied` could carry only rejection events — `false`. Every `Applied` call site in `AgentAggregate` passes setup events, and rejections go through `DomainResult.Rejection`.
- `ConfigurationVersion + 1` overflows at `int.MaxValue` — `low`. Two billion setup writes on one Agent cannot happen in practice. `Validate` fails loudly on a non-positive version, and a guard would add a branch.
- Already-active activation and already-disabled disable changed from a rejection to `AlreadyApplied` — `false` as a defect. This is what the matrix no-op row specifies, and earlier triage accepted it.

##### Implementation Notes

- Added the canonical `## Dev Agent Record` and nested `### File List` this story was missing, so the
  fail-closed readiness gate can run at all.
- The gate previously compared the File List against `git status` alone, which is empty for a story whose
  work is already committed. `tools/check-story-review-readiness.py` now reads the story's own
  `baseline_commit` frontmatter and unions the diff since that commit into the change set. Bidirectional
  exact equality is unchanged -- no exclusions, no bypass, and the File List is still never auto-edited.
- The File List covers both the committed slice since `599208d` and its current review patches; the readiness
  gate compares that union bidirectionally and never edits the inventory itself.

**Resolutions applied 2026-09-14**

All six decision-needed items were resolved by the product owner and applied, together with all five patches.

| Finding | Resolution |
| --- | --- |
| No-op payload dropped | Patched `AggregateActor` to forward `resultPayload` on the no-op branch, plus an actor-level regression test. Verified the test fails without the fix and passes with it. |
| Domain rejection indistinguishable | Added `GetCommandStatusAsync` to `IEventStoreGatewayClient` and a new `IAgentCommandStatusReader` seam. A payload-less but identity-verified receipt now consults the recorded status and maps a rejection to `AgentOperationErrorCode.Rejected`; anything else stays `UnableToVerify`. The rejection event type is never surfaced. |
| `TruthState` for no-ops | `AlreadyApplied` now reports `ProjectionConfirmed`; applied writes keep `AuthoritativePending`. Both pinned by tests. |
| Mixed enum encodings + version skew | Added `UnknownFallbackEnumConverter<T>`, applied to `AgentSetupTruthState`, `AgentSetupWriteEffect`, `AgentOperationStatus` and `AgentOperationErrorCode`. Writes are by name; reads accept both name and ordinal, so the numeric legacy form still round-trips. |
| `Submitted(acceptance)` unverified evidence | The invariant moved up into `AgentsClientSetupGateway.WriteAsync`, which now returns `UnableToVerify` when effect or target version is missing rather than claiming progress. |
| Payload key duplication, docs, table tests, usings | Keys hoisted to `AgentSetupResultPayload`; stale `<param>` corrected; both table tests converted to `[Theory]`/`MemberData`; using order and a redundant using fixed. |

Note: the rejection fix required a second EventStore change. The originally chosen option was presented as needing none, which was wrong -- `IEventStoreGatewayClient` had no status-read method -- and the corrected choice was confirmed before it was applied.

**Round 2 patches applied 2026-09-14**

All ten round-2 patch findings were applied. No decision-needed items were raised in round 2.

| Finding | Resolution |
| --- | --- |
| Fallback converter bypassed by the server's own options | Added `UnknownFallbackEnumConverterFactory`, which resolves the attribute-declared converter from inside `JsonSerializerOptions.Converters`, and registered it ahead of `JsonStringEnumConverter` in all five server options bags. `ServerSerializationConformanceTests` reflects over every static `JsonSerializerOptions` in the server assembly and fails if any bag registers the string converter without the factory ahead of it, so options bags added later are covered too. Verified the guard fails when the factory is removed from one bag. |
| Five sibling operation enums kept the throwing converter | `AgentReadinessStatus`, `ProviderModelReadinessStatus`, `AgentCallOperationStatus`, `ProposalOperationStatus` and `AuditAvailabilityStatus` now declare `UnknownFallbackEnumConverter<T>`. `AgentInspectionStatus` is deliberately excluded -- its zero is `Success = 0`, so the fallback would fail open. The contract enum list is hoisted to one array both properties iterate. |
| Converter more permissive than the reader beside it | `FromName` now requires the parsed value's own name to match the input, which rejects the comma-delimited name lists `Enum.TryParse` accepts on a non-flags enum. Object, array, boolean and null tokens degrade to the sentinel instead of throwing (structured tokens are consumed with `Skip` first, so the reader cannot desynchronize), matching the type's documented promise. A quoted ordinal now reads exactly like a bare one. |
| Case-sensitivity narrowing | Reading is case-insensitive again, matching the `JsonStringEnumConverter` it replaced; the name round-trip check is case-insensitive too, so it still rejects comma lists. Both directions are now pinned by tests. |
| `AgentSetupTruthState` doc contradicted the approved no-op mapping | The enum now documents both routes to `ProjectionConfirmed` and states explicitly that it is not, on its own, proof that a read was performed. The behaviour is unchanged -- it is fixed by the frozen matrix. |
| `AgentSetupWriteResult` stale docs | The `Submitted` factory documents that it can return `AlreadyApplied`, and the record summary no longer claims the factories verify anything; it names the gateway as the place the invariant lives. |
| Redundant usings | Removed from the converter and from `AgentSetupDomainResultTests`. |
| `UnableToVerify` message never asserted | `EveryDeclaredErrorCodeCarriesItsOwnMessageAndOnlyUnknownFallsBack` pins the exact `UnableToVerify` message and proves every non-`Unknown` code has its own distinct message rather than the generic fallback. Verified it fails when the switch arm is deleted. |
| Contract tests pinned a non-transport shape | The acceptance compatibility properties are theories over both the default PascalCase options and `JsonSerializerDefaults.Web`, which is what the minimal-API routes actually use. |
| Result-payload round trip still open | `TheRealDomainResultPayloadIsUnderstoodAtTheOperationsBoundary` drives the genuine `AgentSetupDomainResult.ResultPayload` string, produced by a real `AgentAggregate.Handle` call, through the real receipt path for both the applied and the no-op case. The server fixture builder now keys off `AgentSetupResultPayload`. Verified the test fails on one-sided key drift and passes when both sides move together. |

Two changes live in the `references/Hexalith.EventStore` submodule (the no-op `resultPayload` forwarding in `AggregateActor` and `GetCommandStatusAsync` on `IEventStoreGatewayClient`). Both are now committed and pushed in that repository, and the submodule pointer here is bumped to `555c9047`.

Package-mode delivery is no longer blocked by the EventStore floor. Story 5.1 advanced the sole authoritative
Hexalith.Builds catalog to published EventStore `3.106.0`, removed Agents-local version ownership, and passed the
Release/package and isolated-consumer lanes; `DW-20` is closed. The catalog and audit commits are now reachable from
Builds `origin/main`, Agents `origin/main` records exact gitlink `000abf867abc3a99cfa74d39b6e73af05c78a602`,
and Story 5.2 retains its independent review blockers.

**Round 6 re-derivation note, 2026-09-15**

The round-5 task-owned source patches were reverted before replanning. The EventStore submodule remains on its
shared advanced HEAD; only the Story 5.2 command-status commit is reverse-applied in the worktree so unrelated
submodule history is preserved. Reapply the round-5 KEEP behavior selectively. Do not restore the invalid
`Hexalith.Agents.Server` adapter registration or its single-provider composition tests.

**Round 6 implementation and independent audit, 2026-09-15**

- Added the explicit gateway integration package, exact Dapr-authenticated trusted-extension policy, five setup
  intent adapters, split-provider HTTP/admission proof, and the aggregate-owned activation version fence described
  by the approved replan. The Agents server now uses Dapr service invocation for live writes and stays fail-closed
  when its EventStore app id is absent.
- Preserved the round-5 receipt/result, replay, tolerant-contract, projection-catch-up, and accessible retained-attempt
  behavior. Activation retries retain the same payload, ULIDs, and expected version; mutable inputs remain disabled
  until the attempt resolves or is abandoned.
- The independent audit kept `AgentOperationOptions`' original three-parameter CLR constructor and added the
  activation version as an init-only property. This avoids an unnecessary binary constructor break while retaining
  the additive HTTP/JSON surface and exact retry behavior.
- Source-mode build, root suites, focused EventStore trust/no-op suites, EventStore client suite, tooling tests, and
  whitespace checks pass. As of the 2026-09-16 Story 5.1 authority change, the shared catalog supplies EventStore
  `3.106.0` and the package-floor plus Release/package lanes pass, closing DW-20. DW-21 and the other independent
  Story 5.2 review blockers remain; the package authority repair does not by itself promote this story.

**Round 3 fixes applied 2026-09-14**

| Finding | Resolution |
| --- | --- |
| `TryGetInt32` throws on a non-number element | `TryParseSetupResult` now checks `ValueKind` first, so a quoted, null, boolean or object version fails closed as `UnableToVerify` instead of escaping the dispatch `try/catch` as an unhandled exception. Four scenarios added to `An_unverifiable_gateway_receipt_fails_closed`; verified they fail without the guard. |
| Setup-payload enums still threw | `AgentSetupFreshness` (which declared no converter at all), `AgentLifecycleStatus`, `AgentResponseMode`, `ApproverPolicyBasisDisclosure`, `AgentActivationBlocker`, `AgentLaunchReadinessBlocker` and `OperationalStatusInspectionStatus` now declare `UnknownFallbackEnumConverter<T>`. The hand-maintained enum array in the contract tests is replaced by a walk of the graph reachable from `AgentSetupResult` plus the declared public operation status terms, filtered to `Unknown = 0`; `AgentInspectionStatus` is excluded by that filter (its zero is `Success`) and the AgentInteraction/ProviderCatalog enums by namespace, as deferred. A second, independent fact asserts the walk still covers the whole setup payload. |
| A non-matching `-class` selector passed as a no-op | `Invoke-TestClasses` reads the executed count back from the runner summary and fails on zero or on a missing summary. Probed both directions: a non-existent class now throws, a real suite still passes. |
| A transient read failure discarded the acceptance | Both `catch (Exception)` arms keep the acceptance when one exists, so an accepted write stays `AwaitingProjection` with its Refresh/Retry/Abandon actions instead of being relabelled a service outage and losing the version-gated Refresh. A never-accepted write still reports `Unavailable`. Two UI tests cover it; verified both fail without the fix. |
| Conformance guard missed `JsonStringEnumConverter<TEnum>` | The generic converter is a sibling type, not a subclass, so the guard now matches both shapes. |
| Readiness gate used three-dot diff semantics | `{baseline}..HEAD` instead of `{baseline}...HEAD`, so a diverged HEAD cannot silently shrink the change set; the tooling test pins the two-dot form. |
| Sprint note contradicted the commit | Corrected to record both EventStore changes as committed with the pointer bumped, keeping the still-open domain-rejection binding and provisioning/link-retirement facts. |
| Lost identity guarantee doc | `AgentCommandIdentityFactory` restates it accurately for ULIDs: canonical form is required for receipt identity comparison, the embedded timestamp is the caller's own submission time, and no tenant or user information is derivable. |

**Round 4 fixes applied 2026-09-15**

- Public setup-write routes now document and enforce canonical uppercase ULID headers with a stable 400
  ProblemDetails type. Migration rule: deployments must drain or inspect GUID-shaped attempts before upgrade;
  after upgrade a legacy identifier is rejected and must never be silently translated into a new ULID retry.
- The deferred status reader is host-overridable, reader failures remain `UnableToVerify`, setup reads canonicalize
  correlation echoes, result factories enforce their event/version invariants, and the catalog gateway preserves
  `UnableToVerify` rather than claiming unavailability.
- The enum compatibility walk includes the receipt effect, its declarations are initialization-safe, and an
  assembly-wide test enforces every fallback converter's self-type and `Unknown = 0` preconditions. Server options
  are also exercised at runtime rather than only inspected structurally.
- The configuration page owns and restores exact instruction drafts across failed/abandoned attempts, retains an
  accepted write as `AwaitingProjection` when a read has no setup, and uses a persistent atomic live region with
  recovery controls outside it.
- The readiness gate verifies baseline ancestry and rejects unmanaged counts throughout the story. The story
  verifier runs every named class independently, preserves failure output, and rejects zero-evidence selections;
  CI now runs the tooling regression suite.
- `references/Hexalith.Conversations` advances with the source dependency/release-owner alignment already required
  by the current repository graph. `references/Hexalith.FrontComposer` advances with its CI/test-stack alignment
  and the root `bunit` move from `2.10.3` to `2.11.3`. The recorded `NuGetAudit=false` exception is scoped to the
  inherited AngleSharp advisory `GHSA-pgww-w46g-26qg`; the graph also pins the remediated AngleSharp line.

**Round 9 fixes applied 2026-09-20**

- Provider-catalog writes again use the deferred unavailable default while projected reads remain live. Every setup
  write entry point strips the activation-version extension and forwards the caller's exact operation options.
- EventStore replay removes colon-namespaced authority, command-status reads accept bound legacy/correlation shapes,
  receipts retain additive failure metadata, and trusted-extension admission uses fail-closed two-phase claims with
  values disclosed only to the sole claimant. Sanitization now validates complete colon-key grammar and scans keys.
- Aggregate rehydration tolerates persisted version-mismatch rejections; endpoint version parsing, tolerant enum
  ordinals, canonical write scoping, malformed response/status guards, and split-provider production admission are
  pinned by focused regressions.
- The configuration page keeps a persistent localized success announcement, preserves accepted unresolved attempts
  across retry outcomes, offers a single-read visible refresh, and disables activation without a positive version.
- CI, package-floor SemVer handling, verifier assembly guards, readiness unmanaged-count detection, sprint metadata,
  and deferred-work ledger statuses were reconciled. The canonical Story 5.2 verifier passes end to end.

**Round 10 D1 fixes applied 2026-09-21**

- Pinned administrator authorization in every setup adapter's canonical intent, every activation-only trusted
  extension happy path, and the changed-authorization conflict through the real gateway admission path.
- Composed the independently hosted Agents test service with its live Dapr dispatcher while proving gateway-owned
  adapters and trusted-extension policies remain absent from that service provider.
- Pinned activation-only header metadata, receipt-derived projection confirmation, bounded child-process execution,
  stdout-only MSBuild JSON parsing, and the domain-host prohibition on `AddAgentsEventStore`.

**Round 10 D3 fixes applied 2026-09-21**

- Pinned stale and future activation-version fences after an Agent is already active, and carried every eventful
  setup result payload through the domain-service wire contract.
- Hardened the readiness gate's baseline diagnostics and regression coverage for failed Git diffs, forward-ancestry
  probe errors, single-total green/pass claims, and whole-story unmanaged-count error wording.

##### Spec Change Log

- 2026-09-14: Added the mandatory Dev Agent Record and File List, and taught the readiness gate to include
  changes committed since `baseline_commit`. Intent and acceptance criteria are unchanged.
- 2026-09-14: Corrected the verification lanes to use project references only for Debug development builds and package references for Release builds, as required by the loaded repository instructions. Intent and acceptance criteria are unchanged.
- 2026-09-14: Applied the ten round-2 review patches (enum-compatibility wiring, converter tolerance, documentation, and the missing round-trip/transport-shape/error-message coverage) and added the new files to the File List. Intent and acceptance criteria are unchanged.
- 2026-09-14: Applied the round-3 review fixes (result-payload ValueKind guard, setup-payload enum compatibility with a derived rather than hand-listed guard, a verifier that cannot pass on zero executed tests, retained acceptance on a transient read failure, two-dot readiness diff, and the corrected sprint/identity notes). Intent and acceptance criteria are unchanged.
- 2026-09-15: Applied all round-4 owner-routed patches, normalized the deferred ledger, and added the explicit
  EventStore package floor. The story intentionally remains in progress until the post-3.104.0 package is consumed.
- 2026-09-15: Round-5 review found that live setup dispatch always supplies an EventStore idempotency key but the
  plan registered no trusted intent adapter, so admission rejects every command before aggregate execution. Added
  explicit adapter registration, canonical-intent binding, and admission verification to the Code Map and tasks;
  this avoids the known-bad state where UI retry semantics are unit-correct but no real setup write can start.
  KEEP on re-derivation: canonical receipts and ULIDs; exact applied/no-op payload parsing; fail-closed rejection and
  status handling; tolerant enum compatibility; all six frozen matrix behaviors; persistent accessible UI recovery
  with exact draft/key retention; positive domain-result invariants; endpoint migration metadata; and hardened
  readiness/package-floor verification.
- 2026-09-15: Round-6 review proved the round-5 adapters were installed in the wrong process and found an activation
  validation/execution race. Replanned around a packable gateway integration, explicit platform composition, a
  fail-closed Dapr-authenticated reserved-extension policy, and a retained expected-configuration-version fence.
  This avoids the known-bad single-container test topology, public verdict forgery, colon-key rejection on the live
  gateway, and activation using verdicts for different aggregate state. All round-5 KEEP behavior remains required.
- 2026-09-15: Review iteration 7 found the aggregate fence alone still allowed dependency verdicts to be computed
  from a projection other than the retained version. The owner approved the smallest fail-closed resolution: require
  exact projection tenant/Agent/version before dependency reads or dispatch, reuse the existing unavailable outcome,
  and preserve the unresolved attempt. Avoid new public statuses, fingerprints, or remote aggregate reads. KEEP all
  existing gateway trust, idempotency, receipt/result, aggregate fence, compatibility, and UI recovery behavior.
- 2026-09-16: Review iteration 8 proved the strict projection fence blocked an already-admitted exact retry after its
  successful activation projected N+1. The owner approved a replay-safe newer-projection lane: transient dependency
  verdicts are execution evidence rather than canonical intent; newer same-Agent retries use fail-closed verdicts and
  existing EventStore admission, while absent/not-created/foreign/older projections remain undispatched. This avoids
  a new lookup API or retry store and preserves the aggregate N fence and every prior KEEP instruction.
- 2026-09-16: Story 5.1 moved sole package-version authority to Hexalith.Builds and selected published EventStore
  `3.106.0`. The effective package-floor and Release/package lanes pass, so DW-20 is closed. Story 5.2 remains in
  `review` for its independent blockers, including external gateway registration (DW-21).
- 2026-09-20: Applied all 25 round-9 review patches across Agents, the EventStore source dependency, UI recovery,
  composition, CI, verification tooling, and evidence bookkeeping. Intent and acceptance criteria are unchanged.
- 2026-09-21: Applied all seven Group D1 review patches in the Server.Tests slice. Intent and acceptance criteria
  are unchanged.
- 2026-09-21: Applied all six Group D3 review patches in the domain and readiness-tooling slices. Intent and
  acceptance criteria are unchanged.

##### Review Triage Log

| Reviewer | Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- | --- |
| edge-case | A previous terminal/no-op write remains visible while a new attempt is awaiting its receipt. | medium | patch | `SubmitAsync` creates `_activeAttempt` without clearing `_pendingWrite`; after a terminal/no-op result clears only the attempt, a later slow submission can display the earlier outcome as current. |
| edge-case | `AgentSetupWriteResult.Failed` accepts `AlreadyApplied` without acceptance evidence. | low | reject | No production caller passes a success-like status to `Failed`; guarding this hypothetical public-factory misuse would add an invariant branch for a path not exercised by the implementation. |
| edge-case | `ConfigurationVersion + 1` can overflow at `int.MaxValue`. | low | reject | The theoretical overflow predates this story across the aggregate's versioned events and requires more than two billion setup mutations; a new exhaustion policy is disproportionate to this slice. |
| verification-gap | Live setup handlers are not individually verified to emit matching effect/version result payloads. | medium | patch | Only `UpdateAgentConfiguration` currently asserts `ResultPayload`; another handler could retain the correct event version while returning a stale command target and falsely confirm an older projection. |
| verification-gap | The invalid-idempotency test exits at invalid correlation validation first. | medium | patch | No authorized test reaches the message-id branch with a valid correlation ULID and malformed idempotency key, so that guard could regress unnoticed. |
| verification-gap | Manual awaiting-projection refresh is rendered but never exercised. | medium | patch | Tests assert only that the refresh button exists; they do not prove it reads the retained target, avoids resubmission, and clears recovery after confirmation. |
| verification-gap | Response-mode retry does not verify retention of the original mode. | medium | patch | Exact payload/ULID retry is tested only for configuration updates; closing over mutable `_responseMode` would reuse one key for two intents without failing current tests. |
| verification-gap | Real localization tests omit the new configuration recovery keys. | low | patch | Component tests use a permissive stub, while real-resource enumeration does not resolve `Agents.Config.Write.*` or the three recovery actions in both languages. |
| verification-gap-other | Manual refresh overwrites unsaved drafts after polling exhaustion. | medium | patch | `RefreshPendingAsync` reaches `RefreshAfterWriteAsync`, whose first read applies authoritative drafts; editable draft fields can therefore be silently reset by the new recovery action. |
| blind-hunter | An `AlreadyApplied` response can leave an older projection displayed because the UI performs no target-version read. | medium | reject | Carried no-op behavior is fixed by the frozen matrix and Design Notes: no-op completes without polling for a version that may never be newly emitted; changing that contract requires editing the approved intent. |
| blind-hunter | The immediate catch-up read can apply stale projected values to form drafts and later confirmed reads deliberately preserve those stale drafts. | medium | patch | `RefreshAfterWriteAsync` applies authoritative drafts on its first expected-version read even when that read is `AuthoritativePending`; preserving drafts for the entire catch-up avoids reverting a successful write. |
| blind-hunter | A value-shaped setup-read failure stops polling with the attempt labelled `Submitted`. | false | reject | The attempt remains retained and exposes exact Retry and Abandon actions; the page makes no success claim, so a failed read terminates safely rather than stranding the user without recovery. |
| blind-hunter | Navigating away discards the in-memory retry attempt and permits a new key on return. | maybe-false | defer | The component-lifetime retention boundary is not explicit in the approved intent; confirming whether retry identity must survive route navigation or browser reload requires a product/UX state-lifetime decision. |
| blind-hunter | `AgentSetupWriteResult.Submitted` accepts malformed acceptance evidence. | low | reject | The production server validates receipt identities, effect, and target before the client gateway constructs this result, and a missing target is converted to `UnableToVerify`; only a custom gateway bypassing the trusted boundary can reach the hypothetical misuse. |
| blind-hunter | Extending positional `AgentCommandAcceptance` removes the prior four-argument CLR constructor and deconstructor. | medium | patch | The record is in the packable Contracts assembly; restoring the prior constructor and deconstructor overloads preserves already-compiled V1 consumers while retaining additive wire fields. |
| blind-hunter | Changing `IAgentCommandDispatcher.DispatchAsync` from `Task` to `Task<SubmitCommandResponse>` breaks external implementations. | low | reject | `Hexalith.Agents.Server` is explicitly non-packable and deployed/recompiled as one server unit, so this internal hosting port is not a shipped extension contract. |
| blind-hunter | New mandatory `IAgentSetupGateway` overloads break existing out-of-tree implementations. | medium | patch | The UI assembly is packable and the gateway is its host binding seam; default fail-closed implementations preserve existing implementers without allowing them to claim exact retry support. |
| blind-hunter | ULID validation accepts non-canonical representations. | medium | patch | `NUlid.Ulid.TryParse` accepts representations that may normalize differently; require the parsed canonical string to match before dispatch so receipt identity comparison is deterministic. |
| blind-hunter | `AgentOperationOptions` documentation does not state the new canonical-ULID requirement. | low | patch | The server now rejects non-empty non-ULID values, so the public options documentation must describe that validation and exact-retry contract. |
| blind-hunter | Raw `HttpContext` header reads omit correlation/idempotency headers from generated OpenAPI metadata. | medium | patch | All five public write routes consume these headers but do not declare them as endpoint parameters, preventing generated clients from discovering retry metadata. |
| blind-hunter | The Story 5.2 verifier uses project-level `dotnet test --filter` for xUnit v3. | medium | patch | Repository instructions require invoking the built xUnit v3 assemblies directly with single-dash filters so Microsoft.Testing.Platform cannot ignore or reinterpret the focused selection. |
| blind-hunter | No test proves the result payload through a real EventStore persistence/replay/projection topology. | maybe-false | defer | The platform contract is unit-covered here but the production-like host/live integration fixture is assigned to Story 5.6; that fixture is needed to establish or refute a transport/persistence gap. |
| blind-hunter | The verifier omits the Release package-reference build. | false | reject | The spec lists the Story verifier and the Release build as separate verification commands; both were run and passed, so the script does not claim to subsume the second command. |
| blind-hunter | Three long recovery buttons use a non-wrapping horizontal layout at restrictive widths. | low | patch | The fixed horizontal FluentStack can make English/French actions unusable at 320 CSS pixels; a vertical FluentStack is a direct responsive correction. |
| blind-hunter | Sprint tracking still says exact correlation remains open. | low | patch | The story is now in review for the completed exact-correlation slice; remove only that stale phrase while retaining the still-open provisioning/link-retirement note. |
| edge-case-hunter | `AgentSetupWriteResult.Submitted` accepts unknown effect or a missing/non-positive target. | low | reject | This is the same trusted-boundary factory concern as the blind-hunter row: production validates before construction and missing target falls closed in the page; an extra public guard targets hypothetical custom-gateway misuse. |
| edge-case-hunter | `AgentSetupWriteResult.Failed` accepts `AlreadyApplied` without acceptance evidence. | low | reject | carried: no production caller passes a success-like status to `Failed`; guarding this hypothetical public-factory misuse would add an invariant branch for an unexercised path. |
| edge-case-hunter | Configuration-version increment can overflow at `int.MaxValue`. | low | reject | carried: the theoretical overflow predates this story and requires more than two billion setup mutations; defining a new exhaustion policy is disproportionate to this slice. |
| edge-case-hunter | `AgentSetupDomainResult.Applied` accepts an empty event list. | low | reject | Every internal caller supplies a non-empty event list and the full handler matrix proves it; adding a guard only protects hypothetical future misuse of an internal factory. |
| verification-gap | Four setup-write HTTP routes lack executable header-forwarding coverage. | medium | patch | Only configuration PUT currently proves `X-Correlation-ID` and `Idempotency-Key`; create, response-mode, activate, and disable could silently mint replacement identities. |
| verification-gap | The receipt-effect whitelist lacks invalid-effect coverage. | medium | patch | Missing/malformed tests fail on other fields and do not prove that `Unknown`, undefined, or wrong-case effects with a positive version return `UnableToVerify`. |
| verification-gap | `UnableToVerify` recovery is covered only at the gateway boundary. | medium | patch | No component test proves this distinct status retains Retry/Abandon, blocks competing writes, and reuses the exact attempt. |

| blind-hunter | `TryParseSetupResult` calls `JsonElement.TryGetInt32` with no `ValueKind` guard. | medium | patch | Verified: `TryGetInt32` throws `InvalidOperationException` when the element is not a Number, and the call sits after the dispatch `try/catch`, so a receipt carrying `"configurationVersion":"4"` escapes as an unhandled exception instead of the `UnableToVerify` the frozen matrix requires. The `malformed-payload` case only uses the number `0`. |
| edge-case-hunter | Receipt payload writes `configurationVersion` as a string, null, bool or object. | medium | patch | Same defect and location as the blind-hunter row above; grouped. |
| edge-case-hunter | Every `Unknown = 0` enum inside this story's own setup payload still throws. | medium | patch | Verified: `AgentSetupView`/`AgentStatusView` carry `AgentSetupFreshness`, `AgentLifecycleStatus`, `AgentResponseMode`, `ApproverPolicyBasisDisclosure`, `AgentActivationBlocker` and `AgentLaunchReadinessBlocker`; none declares `UnknownFallbackEnumConverter<T>` (`AgentSetupFreshness` declares no converter at all), so an additive member still fails the whole setup response for an older client — the exact guarantee the spec names under **Always**. |
| blind-hunter | The Contracts enum list is hand-maintained, which is the mechanism that produced the round-2 defect. | medium | patch | Grouped with the row above: the fix is a reflection guard over the setup payload's enum graph rather than another hand-listed array. Extending the converter to the remaining `Unknown = 0` contract enums on Epics 2, 3, and 4 is out of this story's reach and is deferred. |
| blind-hunter | The focused verifier can pass while running zero tests. | medium | patch | Verified empirically: `Hexalith.Agents.Tests -class Hexalith.Agents.Tests.NoSuchClassAtAll` prints `Total: 0` and exits `0`. A renamed or deleted suite silently turns a Story 5.2 gate into a no-op. The runner has no `-minimumExpectedTests`, so the gate must assert the executed count itself. |
| blind-hunter | A transient read failure permanently removes the read-only recovery path. | medium | patch | Verified: `RefreshPendingAsync`'s catch sets `Failed(Unavailable)`, discarding `Acceptance`; the Refresh button is gated on `TargetConfigurationVersion is not null`, so it disappears for a write that is still retained and whose target is still known, and an accepted write is relabelled "the configuration service is unavailable". The same discard exists in `ExecuteAttemptAsync`'s catch when the write succeeded and the poll threw. |
| edge-case-hunter | Setup read throws while polling or manually refreshing an already-accepted write. | medium | patch | Same defect and location as the blind-hunter row above; grouped. |
| verification-gap | The manual `Refresh projected setup` action has no test for a failing read. | medium | patch | Filed pre-verified: the only test that clicks refresh sets the read to succeed, so adding `_activeAttempt = null;` to the catch arm — silently dropping an unresolved attempt and re-enabling competing writes — passes the whole suite. Grouped with the two rows above: one root cause, one fix plus its test. |
| blind-hunter | `ServerSerializationConformanceTests` guards less than its own remark claims. | low | patch | Verified: the predicate is `converter is JsonStringEnumConverter`, which does not match `JsonStringEnumConverter<TEnum>` (a sibling factory type, not a subclass), so such a bag is skipped by `continue` rather than flagged, while the remark promises cover for "options bags added after this story". The instance-field and `ConfigureHttpJsonOptions` halves are not defects today — the verification-gap layer confirmed all five bags are static fields and the host configures no HTTP JSON options. |
| blind-hunter | The readiness gate uses three-dot diff semantics for a two-dot claim. | low | patch | Verified: `git diff --name-status -z --find-renames {baseline}...HEAD` diffs from `merge-base(baseline, HEAD)` while the gate's message says "the diff since baseline_commit". Identical on linear history, but when HEAD and the declared baseline diverge the change set silently shrinks and a File-List omission passes a fail-closed gate. |
| blind-hunter | `../../../archive-v6/sprint-status.yaml` states something the same commit contradicts. | low | patch | Verified: the note says the EventStore fix is "uncommitted, pointer bump pending" while this diff bumps `references/Hexalith.EventStore` to `555c904` and the Implementation Notes record both changes as committed and pushed. |
| edge-case-hunter | The ledger note understates what this commit ships. | low | patch | Same stale note as the blind-hunter row above; grouped. |
| blind-hunter | The identity factory silently dropped its no-disclosure guarantee. | low | patch | Verified: the removed XML doc promised ids carrying "no tenant, user, or timing information", and a ULID embeds a 48-bit millisecond timestamp. Canonical ULIDs are mandated by the frozen Boundaries, so the identifier does not change; only the unstated trade is the defect, and the fix is the one doc sentence that records it. The timestamp is the caller's own submission time, and no tenant or user information is derivable. |
| edge-case-hunter | Returned correlation and message ids now leak millisecond submission timestamps. | low | patch | Same trade as the blind-hunter row above; grouped, and limited to restating the guarantee. |
| verification-gap | `Rejected`, the new terminal write outcome, is not adopted by `AgentsClientSetupGateway.ToWriteStatus`. | medium | defer | Filed pre-verified: `Rejected` falls through to `_ => Unavailable`, which `IsTerminalWriteFailure` excludes, so a rejected activation would render as a transient outage with a Retry that replays the same key against the same rejection. Not reachable in any composition that exists — only `DeferredAgentCommandStatusReader` is registered and it always answers `null` — so it is deferred onto the existing ledger entry for the live status-reader binding it depends on, which must not land without this mapping. |
| edge-case-hunter | The `Rejected` branch is dead in every composition. | false | reject | Accurate, and already disclosed: the spec's Implementation Notes and the deferred-work ledger both record that the live reader is absent pending an EventStore package release. A deliberately deferred binding that the change's own account states plainly is not an overstated claim. Its consequence is carried by the deferred row above. |
| edge-case-hunter | A live `IAgentCommandStatusReader` that throws escapes as an unhandled exception. | low | reject | The seam's own contract already requires `null` "when no status is recorded yet or the status could not be read", so translating read failures is the implementation's documented job; the only registered reader returns `null` unconditionally. Guarding the caller would add a catch-all that hides genuine faults in a reader that does not exist yet. |
| blind-hunter | The two readers of `AgentSetupWriteEffect` disagree on casing and the comment claims they do not. | false | reject | They read different sources on purpose: `TryParseSetupResult` reads the payload our own aggregate writes, where strict casing is the fail-closed choice, and the converter reads peer wire JSON, where round 2 explicitly restored case-insensitivity as a patch. The cited comment is about the comma-list name round-trip guard, which both readers do perform. |
| blind-hunter | `UnknownFallbackEnumConverterFactory` never checks the declared generic argument. | low | reject | A mis-declared `[JsonConverter(typeof(UnknownFallbackEnumConverter<WrongEnum>))]` fails loudly at first use with or without the factory — System.Text.Json rejects a converter whose type does not match either way — so the factory does not make the copy-paste worse, and the fix adds a guard for a state never demonstrated. |
| blind-hunter | An unbound gateway locks the whole page until Abandon is pressed. | low | reject | carried: round 2 rejected the same root cause — `Unavailable` conflating "not bound" with "unreachable mid-flight" — on the grounds that a distinct `NotBound` status adds public surface for no user-visible gain, and the deferred gateway resolves only when no Agent target is named. |
| blind-hunter | The recovery live region wraps its own action buttons. | low | reject | The region deliberately announces the write state together with the recovery actions, which is what AC3's accessible recovery asks for; splitting them would announce the problem without announcing the way out. No demonstrated user harm, and the alternative trades one accessibility judgment for another. |
| blind-hunter | `ProjectionPollingTimeout` went 5 s to 8 s with no stated reason. | false | reject | The frozen Boundaries require preserving "the 250 ms / 8 s catch-up contract" and the frozen matrix's exhaustion row says "Target absent after 8 seconds". The value is mandated by the approved intent, not an unexplained change. |
| blind-hunter | `-p:NuGetAudit=false` and the bunit bump ride along undocumented. | low | reject | Both flags live in this build's spec `## Verification` section, so the fix is a spec edit; the bunit bump is the dependency alignment the file's own comment requires for the Agents.UI tests. Surfaced to the human instead of patched. |
| blind-hunter | Nothing enforces the `AlreadyApplied` / `ProjectionConfirmed` pairing. | false | reject | The stated consequence does not hold: `A_noop_acceptance_is_projection_confirmed_because_it_appended_nothing_to_reach` and `An_applied_acceptance_is_authoritative_but_not_yet_projected` pin both directions at the producer, so a server regression that decoupled them fails those tests. The impossible fixtures in the UI tests are test hygiene with no reachable consequence. |
| edge-case-hunter | The catch-up read returning `Unknown` or `Submitted` freezes the attempt on `Submitted`. | false | reject | carried: round 2 rejected the identical claim — the attempt stays retained and exposes exact Retry and Abandon, and the page makes no success claim, so a value-shaped read failure terminates safely rather than stranding the administrator. |
| edge-case-hunter | `AgentSetupDomainResult.Applied` accepts an empty event list or a non-positive version. | low | reject | carried: rejected on the same grounds in rounds 1 and 2 — all internal callers supply a non-empty list and a positive version, and `EveryEventfulSetupHandlerCarriesAppliedEffectAndItsEmittedVersion` pins both for every handler. |

| verification-gap | The EventStore package-floor tripwire is not exercised by normal CI. | medium | patch | CI runs the readiness-tooling tests but never invokes the Story 5.2 floor; the package-mode server tests synthesize result payloads, so removing the floor would leave the shipped no-op defect undetected. |
| verification-gap | EventStore PayloadProtection tests are absent from blocking EventStore verification. | high | defer | The gap is real in the imported EventStore Story 8.3 history, but that separate cryptographic feature predates and is excluded by this story's exact setup-correlation intent. |
| verification-gap | Missing-key and inconsistent-key PayloadProtection outcomes are untested. | medium | defer | The cited focused suite omits null and wrong-length resolver keys; this belongs to the imported EventStore Story 8.3 implementation, not Agent setup correlation. |
| verification-gap | FrontComposer dependency output classification lacks dependency-checkout coverage. | medium | defer | The root-path test does not exercise the dependency classifier; this is pre-existing FrontComposer Story 11.25 work imported by the acknowledged ride-along pointer. |
| verification-gap-other | FrontComposer filters generated-output paths before checking untracked symlinks. | high | defer | An untracked project-output-root symlink is excluded before the symlink guard and can redirect a dependency build; the defect is in the unrelated imported FrontComposer history. |
| blind-hunter | Agents supplies idempotency keys without registering trusted intent adapters. | high | bad_spec | Verified: every live setup dispatch sends `envelope.MessageId` as `IdempotencyKey`, while the host registers no `IIdempotencyIntentAdapter`; EventStore resolves every non-null key through a registry that throws when the command type has no adapter. The plan omitted the required admission binding even though exact retry is a frozen acceptance outcome. |
| blind-hunter | Package-mode still consumes EventStore 3.104.0 without no-op payload forwarding. | high | defer | The shipped path is currently incomplete, but the condition is an explicit external package-release blocker tracked as DW-20 and the verifier deliberately prevents Story 5.2 completion until 3.105.0 is consumed. |
| blind-hunter | No supplied composition installs a live command-status reader. | false | reject | carried: the unreachable rejection branch is deliberately disclosed and deferred pending the EventStore release and Story 5.6 production-like topology; the current fallback correctly keeps the outcome unverifiable. |
| blind-hunter | Rejected and Blocked setup writes map to retryable Unavailable in the UI. | medium | defer | carried: the mapping is real but unreachable until the deliberately deferred live status-reader binding; DW-12 already requires the terminal UI mapping with that binding. |
| blind-hunter | Explicit blank setup-write identity headers are treated as absent. | medium | patch | The new endpoint filter tests `IsNullOrWhiteSpace`, so a present blank header bypasses validation and the operations layer mints a new identity, defeating exact retry. |
| blind-hunter | Non-positive expected configuration versions are accepted by setup reads. | medium | patch | A zero or negative query value makes any legitimate projected version appear caught up; the public read boundary must reject values that cannot be command-derived targets. |
| blind-hunter | The client gateway accepts a non-positive target configuration version. | medium | patch | The gateway rejects only null; zero or negative acceptance evidence can therefore reach polling and immediately appear confirmed. |
| blind-hunter | Setup reads trust identities embedded in the stored read model. | high | patch | A misaddressed or contaminated entry is rehydrated with its embedded tenant and Agent identifiers and can expose a different Agent; the requested tenant/Agent scope must be matched before constructing a view. |
| blind-hunter | A successful command-status response with a null or empty body is treated as missing. | medium | patch | HTTP 200 JSON `null` and incomplete objects deserialize without a protocol error and are conflated with the documented 404/no-record result; successful responses need structural validation. |
| blind-hunter | Command-status responses are not bound to the requested message identity. | high | patch | The client accepts a non-null response whose `MessageId` names another command, so a stale or misrouted response can classify the wrong write. |
| blind-hunter | Contradictory command-status name and ordinal representations are accepted. | high | patch | `IsRejected` ORs the two representations, so `Completed` plus the Rejected ordinal becomes a rejection instead of corrupt protocol data. |
| blind-hunter | Typed Agents operation failures still return HTTP 200. | medium | defer | carried: this is the pre-existing module-wide endpoint contract recorded as DW-16, not introduced by exact setup correlation. |
| blind-hunter | EventStore PayloadProtection projects are absent from its solution and CI. | high | defer | This duplicates the verified separate-repository Story 8.3 gate gap and is unrelated to the approved Agent setup intent. |
| blind-hunter | The readiness runner can retain captured pipes through reusable MSBuild nodes. | medium | defer | carried: the pre-existing runner problem and `MSBUILDDISABLENODEREUSE=1` resolution are already recorded as DW-8. |
| blind-hunter | The story-wide slash-count pattern rejects ordinary ratios and dates. | medium | patch | The newly broadened regex matches numeric slash sequences without test-result context, so legitimate prose such as `16/9` can block review readiness. |
| edge-case-hunter | A failed retry can overwrite an earlier accepted attempt. | maybe-false | reject | carried: exact terminal replay should return the original result, but a live accepted-key replay is needed to prove whether a typed failure can occur; the hypothetical low-impact branch does not justify added state machinery. |
| edge-case-hunter | A status-reader timeout escapes when the caller token is still active. | medium | patch | The fail-closed wrapper excludes every `OperationCanceledException`; a reader-owned timeout therefore becomes a 500 instead of `UnableToVerify`, while caller cancellation must still propagate. |
| edge-case-hunter | A successful acceptance can carry a zero or negative target version. | medium | patch | Same verified gateway-boundary defect as the blind-hunter target-version finding. |
| edge-case-hunter | Rejected setup writes remain retryable in the UI. | medium | defer | carried: the real branch remains unreachable until the deferred live status reader is bound, and DW-12 owns the coupled terminal mapping. |
| edge-case-hunter | The EventStore floor reads the XML default rather than the effective MSBuild property. | medium | patch | An environment or command-line property override can select an older package while the XML default remains compliant; the gate must query the effective package-mode property. |
| edge-case-hunter | A baseline equal to HEAD passes the readiness ancestry check. | medium | patch | Equality satisfies `merge-base --is-ancestor` but removes every committed story path from the File List comparison; a baseline must precede HEAD. |
| edge-case-hunter | Conversations checkpoint reruns can reuse committed JUnit output. | high | defer | A clean detached checkout already contains the result file and the script does not remove it before rerunning; this is unrelated imported Conversations release-authority work. |
| edge-case-hunter | Conversations accepts a good signature from an untrusted self-selected signer identity. | high | defer | Signature validity plus owner-name/email substring matching does not anchor the signing fingerprint to a trusted owner key; this is unrelated imported Conversations authority work. |
| edge-case-hunter | PayloadProtection misses non-adjacent ancestor/descendant paths. | high | defer | Lexicographic sorting can place a non-descendant between an ancestor and its descendant, while only adjacent pairs are checked; the issue belongs to imported EventStore Story 8.3. |
| edge-case-hunter | The enum fallback converter assumes an Int32 underlying type. | low | reject | Every enum currently declaring the converter uses the default Int32 underlying type; generalizing public conversion for a hypothetical future differently based enum adds disproportionate complexity. |
| edge-case-hunter | A non-test numeric ratio is reported as an unmanaged test count. | medium | patch | Same new story-wide regex defect as the blind-hunter ratio finding. |
| edge-case-hunter | The package-floor verifier stops before running the matrix tests. | false | reject | This is deliberate and explicitly documented: the floor must stop completion while package mode is broken, while the focused matrix classes are separate verification commands and were executed successfully. |
| blind-hunter | Trusted setup adapters are registered in the Agents domain-service process, but admission resolves them in the separate EventStore gateway process. | high | bad_spec | `AgentsOperationEndpoints` submits over `EventStoreGatewayClient` to the central `/api/v1/commands` host, whose `SubmitCommandHandler` resolves its own `IIdempotencyIntentAdapterRegistry` before invoking the Agents `/process` domain endpoint. The internal adapter registrations in `AddAgentSetupServices` never enter that gateway service provider, so every keyed setup command remains unregistered in the deployed topology. |
| blind-hunter | The admission tests and composition tests collapse the EventStore gateway and Agents domain host into one service provider. | high | bad_spec | The new tests manually construct the EventStore registry from Agents adapters or resolve them from the Agents provider; neither sends a command through the separate gateway/domain-service boundary, so they mask the nonfunctional production registration above. |
| blind-hunter | Package-mode resolves EventStore 3.104.0 and the new CI floor remains red. | high | defer | carried: the external package-publication blocker is explicitly tracked as DW-20, the story remains non-done, and the floor deliberately prevents promotion until 3.105.0 is consumed. Checked implementation tasks do not claim the external dependency is complete. |
| blind-hunter | No supplied composition installs a live command-status reader. | false | reject | carried: the unreachable rejection-status branch is deliberately disclosed and deferred to DW-12/Story 5.6; the registered fallback correctly returns unknown and keeps the current outcome unverifiable. |
| blind-hunter | Rejected and Blocked setup writes map to retryable Unavailable in the UI. | medium | defer | carried: the mapping is real but unreachable until the deliberately deferred live status-reader binding; DW-12 owns the coupled terminal UI mapping. |
| blind-hunter | Setup-read endpoints do not accept caller correlation headers. | low | reject | The read operations do not participate in idempotent retry, and the finding demonstrates no incorrect read result or lost write identity. Adding a new public header surface to both reads for optional tracing is disproportionate to this story. |
| blind-hunter | The UI gateway does not revalidate acceptance AgentId, MessageId, and CorrelationId. | false | reject | The production operations boundary already verifies the canonical receipt message/correlation against the submitted identities and constructs `AgentCommandAcceptance.AgentId` from the requested route target; no reachable production path produces the mismatched acceptance assumed by the finding. |
| blind-hunter | Eventful result payload is withheld while advisory command status is not Completed. | medium | defer | The behavior is real in `SubmitCommandHandler`, but it predates this story's EventStore baseline and deliberately fails closed as `UnableToVerify`; changing the platform's advisory-status/result contract is separate EventStore work. |
| blind-hunter | Component navigation or reload loses an unresolved in-memory retry attempt. | maybe-false | defer | carried: the component-lifetime retention boundary is not settled by the approved intent; a product/UX decision on persistence across route navigation or browser reload is required. |
| blind-hunter | Typed operation failures are returned with HTTP 200. | medium | defer | carried: this is the pre-existing module-wide endpoint contract already recorded as DW-16, not introduced by exact setup correlation. |
| blind-hunter | The story-wide unmanaged-count pattern matches ordinary phrases such as `domain 5`. | medium | patch | The broadened whole-story scan applies a category-word-plus-number regex without test-result context, so ordinary requirements prose can now block review readiness. A focused regex/test correction is sufficient. |
| blind-hunter | PayloadProtection misses non-adjacent ancestor/descendant paths. | high | defer | carried: the lexicographic adjacency defect belongs to imported EventStore Story 8.3 and is unrelated to Agent setup correlation. |
| blind-hunter | PayloadProtection tests are absent from EventStore blocking CI. | high | defer | carried: the verified CI gap belongs to imported EventStore Story 8.3 and is unrelated to this story. |
| blind-hunter | Conversations accepts a good signature from an untrusted self-selected signer identity. | high | defer | carried: the signer fingerprint is not anchored to a trusted owner key; this is unrelated imported Conversations release-authority work. |
| blind-hunter | Conversations checkpoint reruns can reuse committed JUnit output. | high | defer | carried: the clean checkout can retain the result file and the script does not delete it before rerun; this is unrelated imported Conversations work. |
| blind-hunter | FrontComposer filters generated-output paths before checking untracked symlinks. | high | defer | carried: an output-root symlink can be excluded before the escape guard; the defect is in unrelated imported FrontComposer evidence tooling. |
| blind-hunter | Command-status legacy-null documentation conflicts with strict client validation. | false | reject | The nullable contract accurately represents legacy records, while the status client intentionally rejects an unbound legacy response because it cannot prove the requested message identity. Agents catches that failure and remains `UnableToVerify`, matching the fail-closed story contract. |
| verification-gap | Trusted activation verdicts are not pinned by admission tests. | medium | patch | Pre-verified: existing tests vary only configuration payload, so removing either provider or approver verdict from the canonical options leaves all tests green. Independently varying each verdict must change the intent digest and conflict for the retained key. |
| edge-case-hunter | Activation can consume verdicts computed for an older projected configuration. | high | intent_gap | The live activation path reads projected provider/policy data, validates it, then dispatches without a configuration-version or dependency-identity fence; a concurrent configuration command can therefore make the aggregate activate different state. The approved intent does not choose between a version fence, exact dependency binding, or another concurrency contract. |
| edge-case-hunter | The UI gateway accepts another agent's or attempt's receipt. | false | reject | The same claim as the blind-hunter receipt row is disproved by the production server boundary's receipt identity checks and route-target construction. |
| edge-case-hunter | Rejected or Blocked setup writes remain retryable. | medium | defer | carried: the real mapping is coupled to the deliberately deferred live status reader and remains owned by DW-12. |
| edge-case-hunter | Editing instructions during an unresolved attempt prevents restoration of the failed attempt's draft. | medium | patch | The text input remains enabled while `_activeAttempt` owns the original draft; `ReleaseAttempt` preserves a newly typed value instead of restoring the exact failed payload. Disabling that input during the unresolved attempt is a local correction. |
| edge-case-hunter | Duplicate setup-result payload properties are accepted. | medium | patch | `JsonElement.GetProperty` selects one duplicate occurrence, so an ambiguous payload can pass as authoritative despite the frozen rule that malformed payloads are `UnableToVerify`. Rejecting duplicate `effect` or `configurationVersion` names is a local guard. |
| edge-case-hunter | Setup version increments can overflow at Int32.MaxValue. | low | reject | carried: the theoretical overflow predates this story across aggregate versioned events and requires more than two billion setup mutations; defining a new exhaustion policy is disproportionate here. |
| edge-case-hunter | A blank or slash-only command-status path is not validated. | low | patch | The new option can produce a null dereference or a request at the message-id root; a direct constructor/options guard gives a deterministic configuration failure without public-surface expansion. |
| edge-case-hunter | Conversations trusts an unanchored signer identity. | high | defer | carried: this repeats the imported Conversations signer-fingerprint defect and is unrelated to the story. |
| edge-case-hunter | FrontComposer treats an untracked file named exactly `bin` or `obj` as generated output. | medium | defer | The prefix predicate includes the output-root path itself, so such an imported dependency input is omitted from evidence. This belongs to unrelated FrontComposer Story 11.25 tooling. |
| edge-case-hunter | Navigation disposes the only retained retry identity. | maybe-false | defer | carried: this repeats the unresolved component-lifetime requirement; a product/UX persistence decision is needed. |
| edge-case-hunter | Package mode cannot terminate no-op attempts on EventStore 3.104.0. | high | defer | carried: DW-20 and the deliberate package floor already block completion until the required EventStore release is consumed. |
| edge-case-hunter | The full story verifier currently stops at the package floor. | false | reject | carried: that stop is intentional and documented; the separate focused/source verification was run successfully, while the full verifier must remain red until package mode is safe. |
| replan-audit | The gateway sanitizer rejects the existing colon-namespaced Agents trusted keys before admission. | high | bad_spec | `ExtensionMetadataSanitizer.KeyPattern` permits only alphanumeric, dot, underscore, and hyphen characters, while all Agents authorization/verdict keys contain a colon; adapter placement alone cannot make a live command executable. |
| replan-audit | Merely permitting colon keys would let direct gateway callers forge Agents authorization and dependency verdicts. | high | bad_spec | `CommandsController.BuildTrustedExtensions` currently removes only `actor:globalAdmin` and copies every other sanitized extension. The amended plan requires an exact registered policy plus allow-listed Dapr caller identity before any other colon key survives. |
| blind-hunter | The EventStore submodule is dirty, so the story cannot be reproduced from its current gitlink alone. | false | reject | A build workflow delivers reviewed working-tree changes and does not commit them without user authorization. The combined review diff includes the staged EventStore patch explicitly; reproducibility from a future clean checkout is a commit/push concern, not an implementation defect. |
| blind-hunter | CI invokes the EventStore package floor while package mode remains on 3.104.0. | high | defer | carried: DW-20 and the sprint note explicitly make this a promotion blocker; the red CI gate is deliberate and prevents a source-only success from being shipped before 3.105.0 is published and consumed. |
| blind-hunter | The imported PayloadProtection CI/local commands mix an MTP invocation with a VSTest project. | high | defer | The exact new command fails with the mixed-runner diagnostic, breaking that unrelated EventStore test lane. It belongs to the imported PayloadProtection work, not Agent setup correlation. |
| blind-hunter | Activation can compute dependency verdicts from a projection whose version differs from the retained activation fence. | high | intent_gap | carried: the existing triage row established that the path reads projected provider/policy data and dispatches without binding those verdicts to the projection version; the approved aggregate fence did not choose what the server must do when the revalidation projection differs from N. |
| blind-hunter | A no-op maps directly to ProjectionConfirmed without a projection read. | medium | reject | carried: the frozen matrix and Design Notes explicitly define no-op as terminal because it appends nothing; changing that approved product contract would require renegotiating the frozen intent. |
| blind-hunter | No current composition binds a live command-status reader. | false | reject | carried: this is deliberately disclosed and deferred to DW-19/Story 5.6; the registered reader returns unknown and therefore keeps payload-less outcomes unverifiable rather than inventing a rejection. |
| blind-hunter | The deferred status lookup cannot use the current Dapr principal because the status route requires tenant claims. | medium | defer | Verified: Dapr internal authentication supplies app identity/global admin but no `eventstore:tenant`, while the status route rejects a principal with no such claim and the client accepts no tenant argument. The future live binding needs a tenant-scoped contract/topology decision. |
| blind-hunter | Rejected setup writes map to retryable Unavailable in the UI. | medium | defer | carried: the mapping is real but unreachable until the intentionally deferred live status reader is bound; DW-12 owns the terminal mapping together with that binding. |
| blind-hunter | EventStore records the Dapr workload identity rather than the authenticated administrator carried in the original envelope. | maybe-false | defer | The transport does replace `CommandEnvelope.UserId` with the gateway principal, but setup success events do not consume that field and the approved intent does not settle audit attribution across the service boundary. A platform audit-identity decision is needed to determine whether delegated user identity must be preserved. |
| blind-hunter | Non-activation orchestrators do not strip the new activation-version reserved key. | medium | patch | Their internal request types can still carry client extension dictionaries; copying the server-owned activation key makes an otherwise valid non-activation command fail at the gateway policy. Add the new key to every setup-orchestration reserved list. |
| blind-hunter | Header syntax validation precedes the operations-layer authorization check. | false | reject | The filter exposes only static public header-shape rules and neither reads protected state nor dispatches a command. Authorization still precedes every protected read and dispatch as the frozen contract requires. |
| blind-hunter | Strict status-client identity validation conflicts with the nullable legacy MessageId contract. | false | reject | carried: a legacy response without a message id cannot be bound to the requested command, so rejecting it is the intentional fail-closed behavior; the caller maps that failure to UnableToVerify. |
| blind-hunter | The readiness gate does not descend into dirty submodules. | false | reject | The gate's declared responsibility is the root story File List and Release evidence, where a submodule is represented by its gitlink path. This review separately includes the inner EventStore diff; the gate does not claim to create or validate submodule commits. |
| blind-hunter | Generated Release evidence is not cryptographically tied to a commit or diff hash. | low | reject | The workflow refreshes evidence immediately before review and validates the current File List/status; adding an artifact hash would add machinery without changing the intentionally red package-floor decision or normal review behavior. |
| blind-hunter | `MSBUILDDISABLENODEREUSE` uses `setdefault`, so an inherited zero disables the hang safeguard. | medium | patch | Verified: `setdefault` preserves `MSBUILDDISABLENODEREUSE=0`. The runner must set its child value unconditionally to make the documented timeout mitigation reliable. |
| blind-hunter | The review diff bundles unrelated imported submodule history with Story 5.2. | false | reject | The baseline-complete audit intentionally includes acknowledged, pre-existing pointer ride-alongs and shared EventStore history. Removing or rewriting those user-owned commits is outside this implementation and is not required for the story code to function. |
| verification-gap | Non-activation setup commands lack positive trusted-extension coverage. | medium | patch | Pre-verified: all positive policy/HTTP cases use ActivateAgent, so restricting admin-extension acceptance to activation leaves the suite green while four valid setup commands fail with 400. Add positive coverage for every supported setup command. |
| verification-gap | Multi-valued setup headers are rejected only by untested cardinality branches. | medium | patch | Pre-verified: existing tests cover missing or one malformed value only. Add HTTP cases with two individually canonical values for both retry headers and the activation fence, asserting stable 400 details and zero operation calls. |
| edge-case-hunter | Activation revalidation does not verify projection identity/version against the expected version. | high | intent_gap | carried: this is the same previously logged activation-verdict/version binding gap; the code still allows verdicts from a different projection version, and the approved intent still does not select the mismatch outcome or retry contract. |
| edge-case-hunter | Configuration-version increment can overflow at Int32.MaxValue. | low | reject | carried: the theoretical overflow predates this story and requires more than two billion setup mutations; defining a new public exhaustion policy is disproportionate to this slice. |
| edge-case-hunter | Direct construction of the generic fallback converter for an enum whose zero means success fails open. | low | reject | Shipped converter attributes are assembly-guarded for self-type and `Unknown = 0`; external direct instantiation against the documented generic precondition is misuse. A runtime type-initializer guard adds behavior for an undemonstrated production path. |
| edge-case-hunter | An inherited zero defeats the MSBuild node-reuse safeguard. | medium | patch | Same verified root cause as the blind-hunter environment finding; assign the child-process environment variable rather than using `setdefault`. |
| edge-case-hunter | Concurrent PayloadProtection generators may allocate different keys for one reference. | maybe-false | defer | The generator has no visible atomic reservation at the cited boundary, but the surrounding registry/storage contract was not proven to permit the collision. A concurrent integration test or registry-level uniqueness proof is needed; if reachable, ciphertext can become unreadable. |
| edge-case-hunter | A trusted-extension policy exception escapes as a gateway 500. | medium | patch | Verified: the controller counts policy acceptances without an exception boundary. A buggy registered policy is reachable extension code at a security boundary; catch evaluation failure, log only bounded metadata, and reject the reserved extension. |
| edge-case-hunter | A null or empty CommandStatusPath is not validated explicitly. | low | reject | Misconfiguration already fails loudly before a status request can be accepted, and the path has a safe non-null default. Adding one endpoint-specific option guard provides negligible benefit while the live status binding remains deferred. |
| edge-case-hunter | Rejected outcomes remain retryable in the UI. | medium | defer | carried: this branch remains unreachable until the deferred live status reader is bound, and DW-12 owns the coupled terminal UI mapping. |
| edge-case-hunter | A no-op can be marked ProjectionConfirmed without reading a lagging projection. | medium | reject | carried: no-op termination is the explicit frozen behavior and is documented as not, by itself, proof that a read occurred. Reversing it is a product-contract change, not an implementation patch. |
| blind-hunter | The EventStore submodule is dirty, so a clean checkout cannot reproduce the reviewed policy changes. | false | reject | carried: this build workflow reviews staged working-tree changes and does not commit without user authorization. The combined review diff includes the inner EventStore patch; clean-checkout reproducibility is a later commit/push concern, not an implementation defect. |
| blind-hunter | No production composition binds a live command-status reader. | false | reject | carried: the deferred reader is deliberately disclosed and fail-closed pending EventStore 3.105 and the Story 5.6 topology; it does not falsely report a rejection. |
| blind-hunter | Rejected or Blocked setup outcomes map to retryable Unavailable in the UI. | medium | defer | carried: the mapping is real but unreachable while the deliberately deferred live status reader returns unknown; DW-12 owns the terminal mapping together with that binding. |
| blind-hunter | Non-activation orchestrators do not strip the activation-version reserved key. | medium | patch | carried: client extension dictionaries can still contain the server-owned activation key, making otherwise valid non-activation commands fail gateway policy. Every setup orchestrator must strip it. |
| blind-hunter | A trusted-extension policy exception escapes as a gateway 500. | medium | patch | carried: registered policy code executes at the security boundary without an exception guard. Evaluation failure must reject the reserved extension with bounded logging. |
| blind-hunter | The EventStore result-payload guard counts UTF-16 characters rather than enforcing exactly 64 KiB of UTF-8. | low | reject | The pre-existing guard still places a small deterministic bound on parse input; the comment cites a 64-KiB precedent but the constant and warning explicitly describe a character cap. Adding byte-count machinery for this bounded discrepancy is disproportionate and unrelated to this story. |
| blind-hunter | The split-provider test substitutes durable gateway infrastructure and cannot prove production persistence/replay. | maybe-false | defer | carried: the contract and admission behavior are covered here, while the production-like persistence/replay/projection fixture is assigned to Story 5.6. That topology is required to establish or refute a transport or durable-ledger gap. |
| blind-hunter | The split-provider test fabricates a ClaimsPrincipal instead of exercising Dapr authentication. | false | reject | EventStore's real `DaprInternalAuthenticationHandlerTests` prove the allow-list produces the exact scheme and caller-app-id claim; this test deliberately starts at the policy boundary and separately proves wrong schemes, callers, missing claims, duplicate claims, and mixed identities fail. No untested claim transformation was demonstrated. |
| blind-hunter | Non-activation setup commands lack positive trusted-extension coverage. | medium | patch | carried: positive policy and HTTP cases use activation, so removing create, update, response-mode, or disable from the allow-list would leave the suite green while valid writes fail. Add positive coverage for all four commands. |
| blind-hunter | Navigation or reload discards an unresolved in-memory setup attempt. | maybe-false | defer | carried: the approved intent does not define retention beyond component lifetime. A Product/UX decision is required before adding route- or browser-persistent retry state. |
| blind-hunter | Adding `GetCommandStatusAsync` as an abstract public interface member breaks external `IEventStoreGatewayClient` implementations. | medium | patch | Verified: the EventStore client package exposes the interface publicly and the new member has no default implementation, so out-of-tree implementations must change even though the live status reader is deferred. Supply a compatibility-preserving default or a separate optional capability. |
| blind-hunter | An inherited `MSBUILDDISABLENODEREUSE=0` defeats the readiness runner safeguard. | medium | patch | carried: `setdefault` preserves the inherited zero. The child environment must assign `1` unconditionally. |
| blind-hunter | Package mode and CI remain blocked on EventStore 3.104 while Story 5.2 requires 3.105. | high | defer | carried: DW-20 and the sprint note explicitly make this a promotion blocker. The deliberately red floor prevents a source-only implementation from shipping before 3.105 is published and consumed. |
| blind-hunter | No production gateway composition calls `AddAgentsEventStore`. | high | defer | Verified and explicitly captured by the frozen decision and DW-21: this repository publishes and tests the integration, but the external Platform host owns its registration. Promotion remains blocked until that host consumes the package and registers the configured Agents app id. |
| blind-hunter | A later projection version is treated as confirmation even though the matrix forbids a local N+1 prediction. | false | reject | The receipt supplies the target version; ordered projection at any version greater than or equal to that target proves the target event was processed. The matrix forbids inventing a target as local N+1, not observing a later projection after a receipt-derived target. |
| edge-case-hunter | An exact activation retry is blocked once its successful event projects N+1. | high | intent_gap | Verified: the retained attempt carries pre-activation N, while the new guard rejects every projection whose version is not N before reaching EventStore replay. This contradicts the frozen promise that an already-admitted exact attempt replays after its event projects N+1; the intent must choose how admitted replay is distinguished from a stale, never-admitted command. |
| edge-case-hunter | A no-op can be marked ProjectionConfirmed without reading a lagging projection. | medium | reject | carried: no-op termination is the explicit frozen behavior because it appends nothing; reversing it is a product-contract change, not an implementation patch. |
| edge-case-hunter | Adjacent one-suite numeric lines can bypass the readiness gate's unmanaged-count detection. | medium | patch | Verified: `unmanaged_count_claims` evaluates each line independently and recognizes suite-shaped evidence only when two counts occur on the same line. Splitting fabricated suite totals across adjacent lines can therefore evade the fail-closed evidence rule. |
| edge-case-hunter | A reverse ancestry probe Git error is treated as proof that the baseline precedes HEAD. | medium | patch | Verified: after the forward probe succeeds, the code rejects reverse return code 0 but accepts every nonzero value; exit codes above 1 are command errors, not a valid non-ancestor result, and must fail closed. |
| edge-case-hunter | Strict status-client identity validation conflicts with the nullable legacy MessageId contract. | false | reject | carried: a response without the requested message id cannot be bound to that command safely. Rejecting it is intentional fail-closed behavior and the caller maps it to UnableToVerify. |
| edge-case-hunter | Read validation drops a valid correlation id when only expected configuration version is invalid. | low | patch | Verified: the combined validation branch returns `ValidationFailed` without the already-validated correlation. Passing that canonical id through is a direct observability correction with no behavior or surface expansion. |
| edge-case-hunter | The EventStore submodule is dirty, so checked-complete policy files are absent from its current commit. | false | reject | carried: the review diff intentionally includes the staged inner-repository patch, and the workflow does not create commits without authorization. Completion and clean-checkout reproducibility remain separate from implementation review. |
| verification-gap | Agents composition does not verify adoption of the Dapr routing and token handler. | medium | patch | Filed pre-verified: current Agents composition tests assert service types only, and dispatcher tests substitute the gateway client. A captured outbound request should prove the configured app-id and optional API-token headers survive `AddAgentSetupServices`. |
| verification-gap | Non-activation setup commands lack positive trusted-extension verification. | medium | patch | carried: all positive admission paths use activation, so valid create, update, response-mode, and disable policies can regress undetected. Add positive policy or gateway cases for each. |
| verification-gap | Multi-valued setup headers are rejected only by untested cardinality branches. | medium | patch | carried: existing tests cover missing, singleton-valid, and singleton-malformed values only. Add duplicate canonical values for both retry headers and the activation fence, asserting stable 400 responses and zero operation calls. |
| blind-hunter | The EventStore submodule is dirty, so a clean checkout cannot reproduce the reviewed trust-policy changes. | false | reject | carried: this build workflow reviews staged working-tree changes and does not commit without authorization. The combined review diff includes the inner EventStore patch; clean-checkout reproducibility is a later commit/push concern. |
| blind-hunter | EventStore 3.104 package mode cannot compile the new Agents integration and leaves CI red. | high | defer | carried: DW-20 and the explicit 3.105 floor are promotion blockers by design. Source verification is valid, while package Release cannot pass until the external EventStore package is published and consumed. |
| blind-hunter | A no-op is labelled ProjectionConfirmed without reading the projection. | medium | reject | carried: no-op termination without polling is the explicit frozen behavior because it appends nothing. Reversing that approved contract is not a review patch. |
| blind-hunter | The deferred command-status read cannot authorize the current Dapr principal because tenant scope is absent. | medium | defer | carried: the Dapr identity has no `eventstore:tenant` claim and the reader accepts no tenant argument. DW-19/Story 5.6 must settle the future tenant-scoped status contract before binding a live reader. |
| blind-hunter | No live command-status reader is registered. | false | reject | carried: the absence is explicitly disclosed and deferred; the registered reader intentionally returns unknown so payload-less outcomes stay unverifiable rather than being misclassified. |
| blind-hunter | The rejection-status fallback cannot classify normal EventStore domain rejections. | maybe-false | defer | carried: the pipeline throws deterministic rejected results before returning a receipt, so the fabricated accepted/payload-less rejection may be unreachable. The Story 5.6 production-like topology remains the evidence needed to settle and potentially remove this deferred seam. |
| blind-hunter | Eventful result payload is withheld while advisory status is not Completed. | medium | defer | carried: this EventStore behavior predates the story baseline and deliberately maps to `UnableToVerify`; changing the platform advisory-status/result contract remains separate EventStore work. |
| blind-hunter | A future live Rejected outcome maps to retryable Unavailable in the UI. | medium | defer | carried: the mapping is coupled to the deliberately deferred live status reader; DW-12 owns both the binding and its terminal UI mapping. |
| blind-hunter | The split-provider test substitutes Dapr authentication and durable admission infrastructure. | maybe-false | defer | carried: the policy/admission contract is covered here, while a deployed persistence/authentication topology belongs to Story 5.6. That fixture is required to establish or refute a production transport gap. |
| blind-hunter | Adding `GetCommandStatusAsync` as a mandatory interface member breaks external gateway-client implementations. | medium | patch | carried: `IEventStoreGatewayClient` is public and the new member has no default implementation; known out-of-tree fakes must otherwise change immediately. Supply a fail-closed compatibility-preserving default. |
| blind-hunter | Read validation drops a valid correlation when only expected version is invalid. | low | patch | carried: the combined validation branch returns `ValidationFailed` without its already-validated trace identity. Passing the canonical correlation through is a direct correction. |
| blind-hunter | Re-registering `AddAgentsEventStore` with a different app id silently retains only the first policy. | low | reject | The extension explicitly registers one configured Agents application and guarantees idempotence for repeated identical composition. Supporting mutable or multi-app registration requires extra state for a configuration misuse not demonstrated in the owned host path. |
| blind-hunter | The command-identity migration note omits all deployment prerequisites. | false | reject | The document is specifically the caller migration for canonical ULID headers; package publication and external gateway composition are separately and explicitly recorded in sprint/deferred artifacts. It does not claim to be a deployment guide. |
| blind-hunter | The completed gateway-integration task conflicts with the external Platform registration blocker. | false | reject | The task delivers the packable integration and split-provider proof owned by this repository. The frozen decision explicitly keeps consuming it in the external Platform host as a promotion prerequisite, so the checkbox does not claim that external work is complete. |
| blind-hunter | Release evidence predates review iteration 8 and therefore falsely proves the current diff. | false | reject | The evidence is timestamped historical output rather than an assertion that iteration 8 ran in package mode; the current source/focused verification is recorded separately, and the deliberate package-floor failure remains disclosed. |
| blind-hunter | DW-8 is stale because the readiness runner already sets `MSBUILDDISABLENODEREUSE`. | false | reject | `setdefault` does not override an inherited or caller-supplied zero, so the open ledger item remains unresolved until the runner assigns `1` unconditionally. |
| blind-hunter | Implementation notes name an older EventStore pointer than the current staged tree. | low | reject | The provenance text is historical and correcting it edits the spec under review; the combined diff itself is the authoritative review input and includes the current inner patch. |
| verification-gap | Non-activation orchestrators do not strip the activation-version reserved key. | medium | patch | carried: forged server-owned activation metadata survives create/update/response-mode/disable orchestration and is then rejected by gateway policy. Add the key to both reserved arrays and their sanitization tests. |
| verification-gap | Agents composition does not prove adoption of configured Dapr routing and token headers. | medium | patch | carried: composition tests assert service types while dispatcher tests bypass the HTTP pipeline. Capture a real configured outbound request and assert both header values. |
| verification-gap | Four non-activation setup commands lack positive trusted-policy coverage. | medium | patch | carried: only activation has a positive policy/HTTP case, so removing another supported command from the allow-list leaves the suite green. Add positive administrator-extension cases for all five commands. |
| verification-gap | Multi-valued setup-header rejection is untested. | medium | patch | carried: add duplicate canonical values for both identity headers and the activation fence, asserting stable 400 problem responses and zero operation calls. |
| verification-gap-other | A reverse ancestry Git error is accepted as proof the baseline precedes HEAD. | medium | patch | carried: reverse exit code 0 means equality, 1 means non-ancestor, and values above 1 are command failures that must fail closed. Add the missing error case. |
| verification-gap-other | Adjacent one-suite count lines bypass unmanaged-count detection. | medium | patch | carried: the scanner evaluates each line independently and requires two suite-shaped counts on one line. Accumulate adjacent suite-count evidence and add a regression test. |
| verification-gap-other | An inherited or supplied zero defeats the MSBuild node-reuse safeguard. | medium | patch | carried: `setdefault` plus later environment overrides can preserve zero. Force `MSBUILDDISABLENODEREUSE=1` in the child environment. |
| edge-case-hunter | Rejected or Blocked setup outcomes remain retryable. | medium | defer | carried: this branch is coupled to the deferred live status reader and remains owned by DW-12. |
| edge-case-hunter | `setdefault` can preserve `MSBUILDDISABLENODEREUSE=0`. | medium | patch | carried: assign the safeguard unconditionally so reusable children cannot retain captured pipes. |
| edge-case-hunter | A null command-status path throws before an HTTP request. | low | reject | carried: the option has a safe non-null default and misconfiguration already fails loudly; adding another endpoint-specific guard has negligible value while the live binding is deferred. |
| edge-case-hunter | Configuration-version mutation can overflow at `Int32.MaxValue`. | low | reject | carried: the theoretical pre-existing overflow requires more than two billion setup mutations, and defining a new public exhaustion policy is disproportionate to this story. |
| blind-hunter-r10 | No live command-status reader is registered, so the payload-less rejection branch is unreachable. | false | reject | carried: the absence is explicitly disclosed and intentionally fails closed pending the tenant-scoped status contract and Story 5.6 topology; it does not invent a rejection. |
| blind-hunter-r10 | The future command-status read lacks an authorization design for the Dapr principal. | medium | defer | carried: the current Dapr identity has no `eventstore:tenant` claim and the status route requires one; DW-24 already owns the tenant-scoped contract/topology decision. |
| blind-hunter-r10 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable` in the UI. | medium | defer | carried: the mapping remains coupled to the deliberately deferred live status reader and is already owned by DW-12. |
| blind-hunter-r10 | The unbound setup gateway returns `NotAuthorized` for reads. | medium | patch | Verified: the placeholder is selected for missing host composition, yet its three read methods render permission denial while its write methods correctly report unavailability. Returning the existing unavailable read result is a direct correction. |
| blind-hunter-r10 | The setup query handler trusts tenant and Agent identifiers embedded in the stored read model. | high | defer | Verified: unlike the operations path, the query handler passes an unverified model into `AgentSetupViewFactory`, whose state reconstruction uses the embedded identifiers and metadata. This predates the current exact-correlation patch and can disclose a mis-keyed projection. |
| blind-hunter-r10 | Initial configuration-page loading lets gateway exceptions escape. | medium | defer | Verified: `OnInitializedAsync` catches disposal cancellation only, while `LoadAsync` can propagate transport or deserialization failures. The behavior predates the current patch; a failing gateway leaves the page broken instead of rendering unavailable. |
| blind-hunter-r10 | `AgentSetupWriteResult` permits contradictory constructor and factory states. | low | reject | carried: production validates acceptance before construction and no production caller supplies a success-like state to `Failed`; enforcing hypothetical external misuse would add branches for an undemonstrated path. |
| blind-hunter-r10 | `AgentSetupWriteStatus` uses success-like zero and no tolerant wire converter. | low | defer | carried: the type is UI-internal and not wire-deserialized, so the fail-open default is unreachable from a transport payload; the existing ledger item remains authoritative. |
| blind-hunter-r10 | The tolerant-enum migration omits sibling public enums with `Unknown = 0`. | medium | defer | carried: this is the pre-existing migration scope already tracked as DW-23 and is not part of exact setup-correlation round 9. |
| blind-hunter-r10 | A malformed known-event payload advances the setup projection checkpoint without applying the event. | high | defer | Verified: `Deserialize` returns null on corrupt JSON and `Fold` still advances `lastSequence`. The behavior is unchanged from the story baseline and needs a platform projection-corruption policy rather than a round-9 patch. |
| blind-hunter-r10 | Three inherited security workflows consume reusable workflows from mutable `@main` refs. | medium | defer | Verified in the baseline diff's inherited Story 5.1 workflow changes; upstream branch movement can change repository gates without a local review. This is outside the setup-correlation implementation. |
| blind-hunter-r10 | Package publication cannot recover cleanly from a partial multi-package push. | high | defer | Verified in the inherited release tooling: the all-absent preflight plus non-transactional push can leave a partially published immutable version that the next run refuses. This is outside the setup-correlation implementation. |
| blind-hunter-r10 | CodeQL cancellation applies to main pushes and scheduled scans. | medium | defer | Verified in the inherited Story 5.1 workflow: branch-ref concurrency can cancel the only scan for a merged SHA. This is outside the setup-correlation implementation. |
| edge-case-hunter-r10 | An `AlreadyApplied` result should poll the projection before claiming confirmation. | false | reject | carried: the frozen matrix explicitly makes no-op terminal without polling because it appends no new version; reversing that behavior would contradict approved intent. |
| edge-case-hunter-r10 | A configured live gateway still has no live command-status reader. | false | reject | carried: the absence is deliberately disclosed and fail-closed pending DW-24 and Story 5.6 rather than an overstated live rejection claim. |
| edge-case-hunter-r10 | Rejected setup writes are surfaced as retryable outages. | medium | defer | carried: DW-12 already owns the mapping together with the deferred live status-reader binding. |
| edge-case-hunter-r10 | The fallback-converter factory does not automatically cover every `Unknown = 0` enum. | medium | defer | carried: the incomplete pre-existing migration is tracked as DW-23; the current setup payload and operation enums are guarded explicitly. |
| edge-case-hunter-r10 | Readiness scanning should ignore test-count text in Markdown fences. | false | reject | The tooling deliberately treats fenced hand-written counts as unmanaged evidence, and `test_fenced_numeric_count_is_still_unmanaged` pins that fail-closed policy. |
| edge-case-hunter-r10 | GitHub Release verification accepts a stable tag whose release is marked prerelease. | medium | defer | Verified in inherited release tooling: tag, draft, SHA, and assets are checked, but the `prerelease` flag is not. This is outside the setup-correlation implementation. |
| edge-case-hunter-r10 | Replay throws when ordinary archived extension keys differ only by case. | medium | patch | Verified: round 9 rebuilds the filtered dictionary with `StringComparer.OrdinalIgnoreCase`, so two otherwise preserved ordinary keys such as `trace` and `Trace` throw during `ToDictionary`. Preserve the archive's case-sensitive key set while stripping colon-namespaced authority. |
| verification-gap-r10 | Sibling setup routes do not prove their negative header filter remains attached. | medium | patch | Pre-verified: canonical headers cover all routes, but malformed coverage exercises only disable and duplicate coverage only activate; removing filters from create, update, or response-mode leaves the checked suite green. |
| verification-gap-r10 | Optional-token Dapr composition is not exercised through the Agents outbound client. | medium | patch | Pre-verified: the token-bearing request test covers both headers, while the no-token test resolves services only; conditional handler registration could drop `dapr-app-id` when the optional token is absent without failing tests. |
| blind-hunter-r11 | No production Platform gateway consumes `Hexalith.Agents.EventStore`. | high | defer | carried: the external Platform host still owns package consumption and `AddAgentsEventStore`; DW-21 remains the explicit promotion blocker. |
| blind-hunter-r11 | Configured Agents composition still falls back to `DeferredAgentCommandStatusReader`. | false | reject | carried: the absence of a live reader is explicitly disclosed and intentionally fails closed as unverifiable pending the tenant-scoped Story 5.6 binding. |
| blind-hunter-r11 | The future Dapr command-status read lacks the tenant claim required by the status route. | medium | defer | carried: Dapr internal authentication supplies app/global identity but no `eventstore:tenant`; DW-24 owns the future tenant-scoped status contract. |
| blind-hunter-r11 | Eventful result payload is withheld while advisory status is not `Completed`. | medium | defer | carried: this pre-existing EventStore behavior deliberately maps to `UnableToVerify`; changing the advisory-status/result contract remains separate platform work. |
| blind-hunter-r11 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable`. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r11 | An unbound setup gateway locks mutable controls until Abandon. | low | reject | carried: distinguishing not-bound from a mid-flight outage requires new public state for a host-composition failure and was already rejected as disproportionate. |
| blind-hunter-r11 | Navigation or reload loses the in-memory retained attempt. | maybe-false | defer | carried: the approved intent does not settle persistence beyond component lifetime; a product/UX state-lifetime decision is required. |
| blind-hunter-r11 | The split-provider proof does not establish deployed Dapr/persistence behavior. | maybe-false | defer | carried: Story 5.6 owns the production-like topology needed to establish or refute that transport/persistence gap. |
| blind-hunter-r11 | The setup query handler trusts identifiers embedded in the stored model. | high | defer | carried: a mis-keyed projection can disclose another scope; this predates the current patch and remains platform projection-hardening work. |
| blind-hunter-r11 | HTTP setup operations and EventStore setup queries use different authorization authorities. | high | defer | carried: the role-plus-tenant-claim HTTP path and `ITenantAccessReader` query path can disagree, and the current deferred tenant reader makes that divergence concrete. Story 5.4/DW-2 already owns the pre-existing JWT-only authority hazard. |
| blind-hunter-r11 | Initial configuration loading lets gateway exceptions escape. | medium | defer | carried: `OnInitializedAsync` catches disposal cancellation only; the pre-existing page behavior remains outside this exact-correlation patch. |
| blind-hunter-r11 | A malformed known-event payload advances the setup projection checkpoint. | high | defer | carried: deserialization can return null while the fold advances sequence; the pre-existing behavior requires a projection-corruption policy. |
| blind-hunter-r11 | The tolerant-enum migration omits sibling public `Unknown = 0` enums. | medium | defer | carried: the incomplete pre-existing migration remains tracked as DW-23; the current setup payload and operation enums are guarded. |
| blind-hunter-r11 | The configuration page uses sibling titled sections instead of one `FluentAccordion`. | medium | defer | carried: DW-18 already records this pre-existing repository UX violation; the recovery patch added no titled section. |
| blind-hunter-r11 | Typed Agents operation failures retain HTTP 200. | medium | defer | carried: this is the pre-existing module-wide endpoint contract already recorded as DW-16. |
| blind-hunter-r11 | Archived replay strips colon-namespaced authority and therefore domain-rejects Agents commands. | false | reject | Colon authority is intentionally removed so a tenant-admin replay cannot inherit a prior Dapr caller's trusted evidence. Exact keyed admission replay occurs before routing and does not rely on archived extension reconstruction. |
| edge-case-hunter-r11 | A no-op is marked `ProjectionConfirmed` without polling a lagging projection. | false | reject | carried: the frozen matrix explicitly makes no-op terminal because it appends no new version to await. |
| edge-case-hunter-r11 | Rejected setup outcomes are surfaced as retryable outages. | medium | defer | carried: DW-12 owns this mapping together with the deferred live status-reader binding. |
| edge-case-hunter-r11 | `ContentSafetyAuditTreatment` still uses the throwing enum converter. | medium | defer | carried: it is part of the sibling public-enum migration already tracked as DW-23, not the setup-correlation patch. |
| edge-case-hunter-r11 | A byte-backed enum receiving ordinal 257 could truncate to a concrete member. | low | reject | carried: every shipped enum using this converter has the default `Int32` backing type; supporting hypothetical external use with another backing type adds complexity for an undemonstrated path. |
| edge-case-hunter-r11 | Configuration-version mutation can overflow at `Int32.MaxValue`. | low | reject | carried: the pre-existing theoretical overflow requires more than two billion setup mutations and a new exhaustion policy is disproportionate here. |
| edge-case-hunter-r11 | The legacy parameterless-options activation overload omits the required projected version. | low | reject | The behavior is real but fail-closed: that compatibility overload cannot provide the pinned projection required by the frozen activation fence, while the page and exact-retry path use the retained-options overload. Making the legacy path implicitly read and mint retry state would add behavior beyond a direct correction. |
| edge-case-hunter-r11 | Re-registering `AddAgentsEventStore` with another app id retains the first policy. | low | reject | carried: the extension supports one configured Agents application and idempotent identical registration; mutable or multi-app registration is an undemonstrated configuration misuse. |
| verification-gap-r11 | The four explicit write-announcement localization keys lack real-resource coverage. | false | reject | Today's patch adds `Confirmed`, `Refreshing`, `RefreshIncomplete`, and `RetryUnresolved` to `LocalizationResourceTests`; the claim describes the pre-patch tree, not the reviewed working tree. |
| verification-gap-r11 | Four non-activation setup adapter identifiers are unpinned. | medium | patch | Pre-verified: only activation asserts adapter id, operation id, and descriptor version, so another adapter identifier can drift and turn cross-deployment retries into conflicts without failing tests. |
| verification-gap-r11 | The prerelease-at-floor package rejection branch lacks a regression case. | medium | patch | Pre-verified: existing invalid rows omit `3.106.0-alpha`; removing the prerelease-at-floor guard leaves all current tests green while accepting a version below the required stable floor. |
| blind-hunter-r12 | The setup query handler trusts identifiers embedded in the stored model. | high | defer | carried: a mis-keyed projection can disclose another scope; this predates the exact-correlation patch and remains platform projection-hardening work. |
| blind-hunter-r12 | Non-positive expected configuration versions are accepted by setup reads. | medium | patch | carried: zero or negative expectations make a legitimate projection appear confirmed; the existing patch route remains recorded. |
| blind-hunter-r12 | Setup query read-model-store failures escape instead of returning `Unavailable`. | medium | defer | The uncaught store call predates this story's converter-only change to the handler; the sibling provider handler demonstrates the typed fail-closed behavior that later query hardening should adopt. |
| blind-hunter-r12 | Tolerant enum deserialization can advance a projection with an `Unknown` value. | false | reject | `Unknown` is the deliberate fail-closed compatibility state required by the story, and the read model is rebuildable after an upgraded projector understands a future member; no permanent corruption is produced. |
| blind-hunter-r12 | The fallback enum converter makes malformed command values unverifiable. | false | reject | An unknown response mode reaches the aggregate's validation and is rejected without mutation; EventStore maps deterministic rejection rather than treating the malformed command as an accepted, unverifiable write. |
| blind-hunter-r12 | The client gateway does not validate `TruthState` against effect and target version. | false | reject | carried: production constructs the acceptance from one verified receipt and maps terminal behavior from the effect; contradictory custom-gateway states are outside the trusted boundary and were already rejected as undemonstrated misuse. |
| blind-hunter-r12 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable`. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r12 | Configured Agents composition still falls back to `DeferredAgentCommandStatusReader`. | false | reject | carried: the absence of a live reader is explicitly disclosed and intentionally keeps ambiguous outcomes unverifiable pending the tenant-scoped Story 5.6 binding. |
| blind-hunter-r12 | The command-status reader lacks tenant, Agent, and correlation scope. | medium | defer | carried: the future live read's tenant-scoped authorization and identity contract are already owned by DW-24 and Story 5.6. |
| blind-hunter-r12 | Callers that omit retry identities cannot replay after a lost acknowledgement. | false | reject | Exact replay is promised only when the caller supplies and retains the operation options; the FrontComposer path always does so, while omission intentionally opts into server-minted one-shot identities. |
| blind-hunter-r12 | A no-op is marked `ProjectionConfirmed` without polling a lagging projection. | false | reject | carried: the frozen matrix explicitly makes a no-op terminal because it appends no new version to await. |
| blind-hunter-r12 | A transient setup read result stops polling and replaces the displayed form. | medium | defer | carried: this pre-existing page behavior is owned by DW-5 and remains outside the exact-correlation patch. |
| blind-hunter-r12 | Navigation or reload loses the in-memory retained attempt. | maybe-false | defer | carried: the approved intent does not settle persistence beyond component lifetime; a product/UX state-lifetime decision is required. |
| blind-hunter-r12 | Setup composition replaces independently registered live `IAgentsClient` groups. | false | reject | The internal host composition has no independently registered live interaction, proposal, status, or audit facade to preserve; it deliberately composes only the groups this host currently binds. |
| blind-hunter-r12 | The readiness gate writes `Result: PASS` before validating the File List. | medium | patch | Verified: `execute_gate` performs the atomic story write before computing and rejecting a File List mismatch, so a failing run can leave misleading passing evidence. Validate the paths before writing. |
| blind-hunter-r12 | The readiness gate does not run its Python contract tests. | false | reject | The generated PASS block explicitly records xUnit project evidence; tooling regressions are a separate verification command and CI lane, and the story ran all 61 Python tests independently. |
| blind-hunter-r12 | Package catalog lookup can select a sibling checkout. | false | reject | The root-declared `references/Hexalith.Builds` catalog is first and always wins in a correctly initialized checkout; sibling fallbacks are unreachable under the repository's required submodule state. |
| blind-hunter-r12 | Header syntax validation precedes authorization. | false | reject | carried: the filter exposes only static public header-shape rules and performs no protected read or dispatch; authorization still precedes every protected operation. |
| edge-case-hunter-r12 | A retry can replace retained acceptance with a different submitted acceptance. | false | reject | EventStore binds an exact retry to the retained key and canonical intent, so a submitted replay cannot produce a different receipt target; the alleged consequence requires violation of the admission contract under test. |
| edge-case-hunter-r12 | `CreateAgent` can persist a body tenant different from the envelope tenant. | false | reject | `AgentAdministrationOrchestrator.CreateAsync` overwrites the body tenant with the authenticated request tenant before constructing the only trusted live envelope, and tests pin that cross-tenant input is replaced. |
| edge-case-hunter-r12 | Configuration-version mutation can overflow at `Int32.MaxValue`. | low | reject | carried: the pre-existing theoretical overflow requires more than two billion setup mutations and a new exhaustion policy is disproportionate here. |
| edge-case-hunter-r12 | Initial setup loading lets gateway exceptions escape. | medium | defer | carried: `OnInitializedAsync` catches disposal cancellation only; the pre-existing page behavior remains outside this exact-correlation patch. |
| edge-case-hunter-r12 | A configured non-HTTP EventStore URI is treated as a live gateway. | medium | defer | Absolute-URI validation predates this story and accepts schemes `HttpClient` cannot send; a later composition-hardening change should restrict the scheme to HTTP/HTTPS and prove the host stays fail-closed. |
| edge-case-hunter-r12 | Rejected setup outcomes remain retryable. | medium | defer | carried: DW-12 owns this mapping together with the deferred live status-reader binding. |
| edge-case-hunter-r12 | `ContentSafetyAuditTreatment` still uses the throwing enum converter. | medium | defer | carried: it is part of the sibling public-enum migration already tracked as DW-23, not this setup-correlation patch. |
| blind-hunter-r13 | Configured Agents composition still has no live command-status reader. | false | reject | carried: the absence is explicitly disclosed and intentionally keeps payload-less outcomes unverifiable pending the tenant-scoped Story 5.6 binding; it does not invent a rejection. |
| blind-hunter-r13 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable`. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r13 | The command-status reader lacks tenant, Agent, and correlation scope. | medium | defer | carried: the future live read's tenant-scoped authorization and identity contract are already owned by DW-24 and Story 5.6. |
| blind-hunter-r13 | The split-provider test substitutes durable gateway infrastructure. | maybe-false | defer | carried: the contract and admission behavior are covered here, while Story 5.6 owns the production-like persistence/replay topology needed to establish or refute the transport gap. |
| blind-hunter-r13 | A retry can replace retained acceptance with a different submitted acceptance. | false | reject | carried: EventStore binds an exact retry to the retained key and canonical intent, so the different receipt assumed by the finding requires a violation of the admission contract already under test. |
| blind-hunter-r13 | The client gateway does not validate every acceptance identity and effect/truth combination. | false | reject | carried: the production operations boundary verifies receipt message/correlation identity, constructs the Agent id from the requested target, and maps terminal behavior from the verified effect; contradictory custom-gateway DTOs are outside the trusted path. |
| blind-hunter-r13 | Three inherited security workflows consume mutable reusable-workflow refs. | medium | defer | carried: the inherited Story 5.1 workflows use `@main`, so upstream movement can alter gates without local review; this remains outside setup correlation. |
| blind-hunter-r13 | CodeQL cancellation applies to main pushes and scheduled scans. | medium | defer | carried: branch-ref concurrency can cancel evidence for a merged or scheduled revision in inherited Story 5.1 workflow code. |
| blind-hunter-r13 | Multi-package NuGet publication cannot recover cleanly from a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| blind-hunter-r13 | GitHub Release asset verification checks filenames but not artifact integrity. | medium | defer | The inherited verifier accepts empty, truncated, or substituted assets carrying the expected names; NuGet verification protects the package feed but not the separate GitHub download surface. |
| blind-hunter-r13 | The focused verifier accepts a class whose tests are all skipped. | low | reject | carried: no required Story 5.2 class is skipped or trait-gated, so reaching this requires a separate deliberate test change; adding structured-result machinery is disproportionate to the current gate. |
| blind-hunter-r13 | The generic tolerant enum converter cannot read valid ordinals outside `Int32`. | low | reject | Every shipped enum using the converter is guarded and `Int32`-backed; supporting hypothetical direct external use with `long` or `ulong` backing adds parsing complexity for an undemonstrated production path. |
| edge-case-hunter-r13 | A configured non-HTTP EventStore URI is treated as a live gateway. | medium | defer | carried: absolute-URI validation predates this story and accepts schemes the HTTP client cannot send; the existing deferred composition-hardening item owns an HTTP/HTTPS restriction. |
| edge-case-hunter-r13 | An `AlreadyApplied` result should poll a newer projected version before completing. | false | reject | carried: the frozen matrix deliberately makes no-op terminal without polling because it appends no new version; reversing it would contradict approved intent. |
| edge-case-hunter-r13 | A payload-less domain rejection cannot be classified by the configured reader. | false | reject | carried: the configured deferred reader deliberately returns unknown and keeps the outcome unverifiable pending the Story 5.6 status contract; it does not make a false terminal claim. |
| edge-case-hunter-r13 | `Rejected` or `Blocked` setup outcomes remain retryable. | medium | defer | carried: this branch remains coupled to the deferred live status reader and is owned by DW-12. |
| edge-case-hunter-r13 | The NuGet publication verifier accepts a non-positive or non-finite timeout. | low | defer | The inherited CLI passes the value to URL opening without validation; defaults are safe, but an explicit invalid override can crash or wait unpredictably instead of returning the verifier's bounded diagnostic. |
| edge-case-hunter-r13-claim | Canonical rejected outcomes are not available through the deferred status reader. | false | reject | carried: the absence is intentionally fail-closed and disclosed pending the tenant-scoped live reader; the fallback returns unknown rather than misclassifying a rejection. |
| edge-case-hunter-r13-claim | Split-provider tests use an in-memory admission ledger. | maybe-false | defer | carried: Story 5.6 owns the deployed persistence topology required to establish or refute any durable replay gap beyond the policy/admission contract proven here. |
| verification-gap-r13 | The real live operations wrapper is not exercised for Agent creation. | medium | patch | Filed pre-verified: endpoint tests substitute the interface and orchestrator tests bypass the wrapper; calling `Operations().CreateAsync` with the existing captured-receipt fixture must prove dispatch and verified acceptance through the public create path. |
| verification-gap-r13 | GitHub Release verification accepts a stable tag marked prerelease. | medium | defer | carried: inherited release tooling validates tag, draft state, SHA, and asset names but not the `prerelease` flag; its existing deferred item remains authoritative. |
| blind-hunter-r14 | A malformed known-event payload advances the setup projection checkpoint without applying the event. | high | defer | carried: deserialization can return null while the fold advances sequence; the pre-existing behavior requires a projection-corruption policy. |
| blind-hunter-r14 | Configured Agents composition still falls back to `DeferredAgentCommandStatusReader`. | false | reject | carried: the absence of a live reader is explicitly disclosed and intentionally keeps ambiguous outcomes unverifiable pending the tenant-scoped Story 5.6 binding. |
| blind-hunter-r14 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable`. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r14 | A transient setup read result stops polling and replaces the displayed form. | medium | defer | carried: this pre-existing page behavior is owned by DW-5 and remains outside the exact-correlation patch. |
| blind-hunter-r14 | Administration context can combine scope, actor, and role claims from different identities. | medium | defer | Verified: `FindFirstValue` and `IsInRole` traverse the whole principal, so a primary authenticated identity can borrow the admin role or a conflicting tenant claim from another identity. The provider predates this story and needs an authentication-authority decision before selecting one identity. |
| blind-hunter-r14 | Setup query dependency failures escape instead of returning `Unavailable`. | medium | defer | carried: the uncaught tenant/read-model calls predate this story's converter-only handler change; the sibling provider handler demonstrates the later typed fail-closed behavior. |
| blind-hunter-r14 | The configuration page uses sibling titled sections instead of one `FluentAccordion`. | medium | defer | carried: DW-18 already records this pre-existing repository UX violation; the recovery patch added no titled section. |
| blind-hunter-r14 | The split-provider test does not establish deployed Dapr authentication, aggregate execution, or durable persistence. | maybe-false | defer | carried: the policy/admission contract and Dapr handler are covered separately, while Story 5.6 owns the production-like persistence/replay topology needed to establish or refute a transport gap. |
| blind-hunter-r14 | Multi-package NuGet publication cannot recover cleanly from a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| blind-hunter-r14 | The release workflow fails to enforce its fixed six-package inventory when containers are disabled. | false | reject | The pinned reusable workflow enforces `expected-package-count` on the governed candidate independently of container publication, and `PackageInventoryTests` pins the caller's value to six. |
| blind-hunter-r14 | Three inherited security workflows consume mutable reusable-workflow refs. | medium | defer | carried: the inherited Story 5.1 workflows use `@main`, so upstream movement can alter gates without local review; this remains outside setup correlation. |
| blind-hunter-r14 | GitHub Release asset verification checks filenames but not artifact integrity. | medium | defer | carried: the inherited verifier accepts empty, truncated, or substituted assets carrying the expected names; NuGet verification protects the package feed but not the separate GitHub download surface. |
| blind-hunter-r14 | The focused verifier accepts a class whose tests are all skipped. | low | reject | carried: no required Story 5.2 class is skipped or trait-gated, so reaching this requires a separate deliberate test change; adding structured-result machinery is disproportionate to the current gate. |
| blind-hunter-r14 | The tolerant-enum migration omits sibling public `Unknown = 0` enums. | medium | defer | carried: the incomplete pre-existing migration remains tracked as DW-23; the current setup payload and operation enums are guarded. |
| edge-case-hunter-r14-claim | Canonical rejected outcomes are not available through the deferred status reader. | false | reject | carried: the absence is intentionally fail-closed and disclosed pending the tenant-scoped live reader; the fallback returns unknown rather than misclassifying a rejection. |
| edge-case-hunter-r14 | `Rejected` or `Blocked` setup outcomes remain retryable. | medium | defer | carried: this branch remains coupled to the deferred live status reader and is owned by DW-12. |
| edge-case-hunter-r14 | A later concurrent projection can leave editable drafts stale after confirmation. | maybe-false | defer | Verified that post-write polling deliberately preserves drafts even when the observed projection advances beyond the accepted target. Whether to replace, merge, or flag those drafts is a product/UX decision; a draft-versus-authority rule would settle it. |
| edge-case-hunter-r14 | A retry can replace retained acceptance with a different submitted acceptance. | false | reject | carried: EventStore binds an exact retry to the retained key and canonical intent, so the different receipt assumed by the finding requires a violation of the admission contract already under test. |
| edge-case-hunter-r14 | Configuration-version mutation can overflow at `Int32.MaxValue`. | low | reject | carried: the pre-existing theoretical overflow requires more than two billion setup mutations and a new exhaustion policy is disproportionate here. |
| edge-case-hunter-r14 | Instructions or policy sub-version mutation can overflow at `Int32.MaxValue`. | low | reject | The increments predate this story and require more than two billion mutations of one sub-version; defining a new exhaustion result and applying it across every versioned policy is disproportionate to this unreachable-in-practice path. |
| edge-case-hunter-r14 | Multi-package publication cannot resume safely after a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| edge-case-hunter-r14 | Inherited security workflows execute mutable `@main` references. | medium | defer | carried: upstream movement can change the security and commit-policy gates without a local revision; the existing release-hardening ledger item remains authoritative. |
| verification-gap-r14 | Rejected setup outcomes are not adopted as terminal by the UI gateway. | medium | defer | carried: the filed evidence confirms `Rejected` falls through to retryable `Unavailable`, but the branch is unreachable until the deliberately deferred live status-reader binding; DW-12 owns both changes together. |
| verification-gap-r14 | GitHub Release verification accepts a stable tag marked prerelease. | medium | defer | carried: inherited release tooling validates tag, draft state, SHA, and asset names but not the `prerelease` flag; its existing deferred item remains authoritative. |
| verification-gap-r14 | GitHub Release verification proves filenames rather than uploaded artifact integrity. | medium | defer | carried: the inherited verifier accepts empty, truncated, or substituted assets carrying expected names; the existing release-hardening ledger item remains authoritative. |
| verification-gap-r14 | Security verification can change without a repository revision. | medium | defer | carried: CodeQL, commitlint, and dependency-review use mutable inherited refs; the existing immutable-revision ledger item remains authoritative. |
| verification-gap-r15 | The main-ref release guard has no negative regression case. | medium | defer | Filed pre-verified: removing the `refs/heads/main` guard leaves the direct verifier suite green. This is inherited release-tooling coverage outside setup correlation; add an executable non-main fixture case. |
| verification-gap-r15 | Source-proof tests bypass the CLI entry point used for publication. | medium | defer | Filed pre-verified: deleting the CLI's verifier call leaves every direct-function test green. This is inherited release-tooling coverage outside setup correlation; subprocess fixture cases must pin production argument wiring and failure exit behavior. |
| edge-case-hunter-r15 | A configured non-HTTP EventStore URI is treated as a live gateway. | medium | defer | carried: absolute-URI validation predates this story and accepts schemes the HTTP client cannot send; the existing composition-hardening item owns an HTTP/HTTPS restriction. |
| edge-case-hunter-r15 | `Rejected` or `Blocked` setup outcomes remain retryable. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| edge-case-hunter-r15 | A retry can replace retained acceptance with a different submitted acceptance. | false | reject | carried: EventStore binds an exact retry to the retained key and canonical intent, so the different receipt assumed by the finding requires a violation of the admission contract already under test. |
| edge-case-hunter-r15 | A typed catch-up failure can replace the displayed setup while an attempt is retained. | medium | defer | carried: this pre-existing page behavior is owned by DW-5 and remains outside the exact-correlation patch. |
| edge-case-hunter-r15 | CodeQL cancellation applies to main pushes and scheduled scans. | medium | defer | carried: branch-ref concurrency can cancel evidence for a merged or scheduled revision in inherited Story 5.1 workflow code. |
| edge-case-hunter-r15 | The CodeQL reusable workflow uses a mutable `@main` ref. | medium | defer | carried: upstream movement can alter the security gate without a local review; the existing immutable-revision ledger item remains authoritative. |
| edge-case-hunter-r15 | The commitlint reusable workflow uses a mutable `@main` ref. | medium | defer | carried: upstream movement can alter the commit-policy gate without a local review; the existing immutable-revision ledger item remains authoritative. |
| edge-case-hunter-r15 | The dependency-review reusable workflow uses a mutable `@main` ref. | medium | defer | carried: upstream movement can alter the dependency gate without a local review; the existing immutable-revision ledger item remains authoritative. |
| edge-case-hunter-r15 | GitHub Release verification accepts a stable tag marked prerelease. | medium | defer | carried: inherited release tooling validates tag, draft state, SHA, and asset names but not the `prerelease` flag; its existing deferred item remains authoritative. |
| edge-case-hunter-r15 | GitHub Release verification checks filenames rather than uploaded artifact integrity. | medium | defer | carried: the inherited verifier accepts empty, truncated, or substituted assets carrying expected names; the existing release-hardening ledger item remains authoritative. |
| edge-case-hunter-r15 | The NuGet publication verifier accepts a non-positive or non-finite timeout. | low | defer | carried: defaults are safe, but an explicit invalid override can crash or wait unpredictably instead of returning a bounded diagnostic. |
| edge-case-hunter-r15 | Multi-package NuGet publication cannot recover cleanly from a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| edge-case-hunter-r15-claim | Canonical rejected outcomes are unavailable through the deferred status reader. | false | reject | carried: the absence is intentionally fail-closed and disclosed pending the tenant-scoped live reader; the fallback returns unknown rather than misclassifying a rejection. |
| edge-case-hunter-r15-claim | `ContentSafetyAuditTreatment` still uses the throwing enum converter. | medium | defer | carried: it is part of the sibling public-enum migration already tracked as DW-23, not this setup-correlation patch. |
| blind-hunter-r15 | Configured Agents composition still falls back to `DeferredAgentCommandStatusReader`. | false | reject | carried: the absence is explicitly disclosed and intentionally keeps ambiguous outcomes unverifiable pending the tenant-scoped Story 5.6 binding. |
| blind-hunter-r15 | The future command-status read cannot authorize the current Dapr principal. | medium | defer | carried: Dapr internal authentication supplies app/global identity but no required tenant scope; DW-24 owns the future tenant-scoped contract. |
| blind-hunter-r15 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable`. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r15 | Fresh `NotAuthorized` or `NotFound` retry responses release retained acceptance. | false | reject | These statuses are decided before idempotency admission and are intentionally surfaced as current trustworthy authorization/existence state; retaining or disclosing the earlier attempt after access loss would contradict that approved behavior. The focused theory pins both branches. |
| blind-hunter-r15 | A no-op is marked `ProjectionConfirmed` without polling a lagging projection. | false | reject | carried: the frozen matrix explicitly makes a no-op terminal because it appends no new version to await. |
| blind-hunter-r15 | Navigation or reload loses the in-memory retained attempt. | maybe-false | defer | carried: the approved intent does not settle persistence beyond component lifetime; a product/UX state-lifetime decision is required. |
| blind-hunter-r15 | The tolerant-enum migration omits sibling public `Unknown = 0` enums. | medium | defer | carried: the incomplete pre-existing migration remains tracked as DW-23; the current setup payload and operation enums are guarded. |
| blind-hunter-r15 | `AgentSetupWriteStatus` uses success-like zero and has no `Unknown` member. | low | defer | carried: the type is UI-internal and not wire-deserialized, so the fail-open default is unreachable from a transport payload; the existing ledger item remains authoritative. |
| blind-hunter-r15 | Package catalog lookup can select a sibling checkout. | false | reject | carried: the root-declared `references/Hexalith.Builds` catalog is first and always wins in a correctly initialized checkout; sibling fallbacks are unreachable under required repository state. |
| blind-hunter-r15 | Three inherited security workflows consume reusable workflows from mutable `@main` refs. | medium | defer | carried: upstream movement can alter gates without local review; the existing immutable-revision ledger item remains authoritative. |
| blind-hunter-r15 | Re-registering `AddAgentsEventStore` with a different app id silently retains the first policy. | low | reject | carried: the extension explicitly registers one configured Agents application and guarantees idempotence for repeated identical composition; supporting mutable or multi-app registration adds state for undemonstrated misuse. |
| blind-hunter-r15 | GitHub Release verification omits prerelease and asset-integrity checks. | medium | defer | carried: both omissions belong to inherited release tooling and already have authoritative release-hardening ledger entries. |
| blind-hunter-r15 | CI invokes the Story 5.2 verifier only in package-floor mode. | false | reject | The pinned shared CI performs the package-mode build and runs all five listed test projects, including the focused Story 5.2 and composition classes; `-PackageFloorOnly` is the supplemental policy check, while a source-reference build is intentionally a local development lane. |
| blind-hunter-r15 | The completed CI/CD spec still describes ordinary CI as tracking `domain-ci.yml@main`. | low | defer | Verified: the inherited completed artifact's frozen constraint and implementation note say `@main`, while the current caller is SHA-pinned. Rewriting an unrelated completed spec is outside setup correlation; the CI/CD documentation needs its own correction. |
| verification-gap-r16 | Terminal rejections are not adopted by the setup UI. | medium | defer | carried: `Rejected` and `Blocked` still fall through to retryable `Unavailable`, but the branch remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| verification-gap-r16 | Production release-verifier entry points are not executed by their tests. | medium | defer | Filed pre-verified: the source-proof half is carried from round 15, and the same helper-only pattern leaves the GitHub Release and NuGet CLI argument/exit wiring unpinned. This is inherited release tooling outside setup correlation. |
| verification-gap-r16 | The non-main release guard has no negative regression case. | medium | defer | carried: removing the `refs/heads/main` guard leaves the direct verifier suite green; inherited release tooling needs the already-recorded executable non-main fixture case. |
| blind-hunter-r16 | A no-op is marked `ProjectionConfirmed` without polling a lagging projection. | false | reject | carried: the frozen matrix explicitly makes a no-op terminal because it appends no new version to await. |
| blind-hunter-r16 | Configured Agents composition still falls back to `DeferredAgentCommandStatusReader`. | false | reject | carried: the absence is explicitly disclosed and intentionally keeps ambiguous payload-less outcomes unverifiable pending the tenant-scoped Story 5.6 binding. |
| blind-hunter-r16 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable`. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r16 | No production Platform gateway consumes `Hexalith.Agents.EventStore`. | high | defer | carried: the external Platform host owns package consumption and `AddAgentsEventStore`; DW-21 remains the explicit promotion blocker. |
| blind-hunter-r16 | A configured non-HTTP EventStore URI is treated as a live gateway. | medium | defer | carried: absolute-URI validation predates this story and accepts schemes the HTTP client cannot send; the existing composition-hardening item owns an HTTP/HTTPS restriction. |
| blind-hunter-r16 | Agent-id validation occurs before the authorization context is read. | false | reject | The frozen rule requires authorization before lookup-dependent disclosure; rejecting a blank method argument performs no lookup and reveals no Agent or tenant existence. Normal routed identifiers are nonblank, so no claimed cross-tenant disclosure occurs here. |
| blind-hunter-r16 | An unqualified gateway HTTP 404 is exposed as terminal Agent `NotFound`. | medium | patch | Verified: `EventStoreGatewayClient` throws the same status-only exception for any failed submit response, while `AgentCommandDispatchFailure.Map` maps every 404 to `NotFound`; a missing route can therefore make the UI release recovery state as though the Agent were absent. Default unqualified transport 404 to `Unavailable`. |
| blind-hunter-r16 | Three inherited security workflows consume mutable reusable-workflow refs. | medium | defer | carried: the Story 5.1 CodeQL, commitlint, and dependency-review callers use `@main`, so upstream movement can alter gates without local review; the existing immutable-revision ledger item remains authoritative. |
| blind-hunter-r16 | High and critical NuGet audit diagnostics are exempted from warnings-as-errors. | medium | defer | Verified: `Directory.Build.props` appends `NU1901` through `NU1904` to `WarningsNotAsErrors`, so ordinary warning-as-error CI does not fail when an existing dependency later receives a high/critical advisory. This is inherited Story 5.1 build policy. |
| blind-hunter-r16 | Package archive traversal is checked after `lstrip("./")` erases leading `../../../..`. | high | defer | Verified: `posixpath.normpath("../../lib/net10.0/X.dll").lstrip("./")` becomes `lib/net10.0/X.dll`, so the intended traversal rejection and exact DLL inventory can both be bypassed. The validator is inherited Story 5.1 release tooling. |
| blind-hunter-r16 | Multi-package NuGet publication cannot recover cleanly from a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| blind-hunter-r16 | Duplicate manifest package IDs collapse during GitHub Release asset verification. | false | reject | The standalone helper collapses IDs, but the production release first runs `pack-release-packages.py`, which rejects case-insensitive duplicate IDs, and post-publication NuGet verification independently rejects them; the claimed fewer-package successful release is unreachable. |
| blind-hunter-r16 | GitHub Release verification checks asset names rather than uploaded artifact integrity. | medium | defer | carried: the inherited verifier accepts empty, truncated, or substituted assets carrying expected names; the existing release-hardening ledger item remains authoritative. |
| blind-hunter-r16 | The semantic-release planner duplicates release configuration instead of loading `.releaserc.json`. | medium | defer | Verified: the planner hardcodes branches, tag format, and two plugins; a later analyzer or branch-policy change can disagree with publication configuration and block the release at the reserved-version check. This is inherited release tooling. |
| blind-hunter-r16 | Package validation does not enforce the centrally declared legal and provenance metadata. | medium | defer | Verified: validation requires only a nonempty license and does not compare MIT, repository/project URLs, or the readme, so a project override can publish inconsistent metadata while the package gate passes. This is inherited release tooling. |
| edge-case-hunter-r16 | A payload-less rejection reaches only the deferred command-status reader. | false | reject | carried: the absence is intentionally fail-closed and disclosed pending the tenant-scoped Story 5.6 reader; it returns unknown rather than inventing a terminal rejection. |
| edge-case-hunter-r16 | A returned `Rejected` setup status remains retryable in the UI. | medium | defer | carried: the branch remains coupled to the deferred live status reader and is owned by DW-12. |
| edge-case-hunter-r16 | `AlreadyApplied` can release an attempt without verified acceptance evidence. | false | reject | `AgentsClientSetupGateway.WriteAsync` rejects unknown effects and nonpositive/missing target versions before constructing `AlreadyApplied`; production acceptances also come from the identity-verified operations boundary. A fabricated custom client result is outside the trusted path. |
| edge-case-hunter-r16 | The release workflow does not enforce the fixed package-manifest count. | false | reject | carried: the pinned reusable workflow enforces `expected-package-count: 6` independently of container publication, and `PackageInventoryTests` pins the caller value. |
| edge-case-hunter-r16 | Multi-package publication cannot resume after a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| edge-case-hunter-r16 | Main can advance after source proof but before the first irreversible package push. | high | defer | Verified: the completed CI/CD specification requires stale source to stop before the first push, but the caller performs source proof before planning/packing and no local publish-boundary recheck exists. This is inherited release work, not setup correlation. |
| edge-case-hunter-r16 | GitHub Release verification accepts a stable tag marked prerelease. | medium | defer | carried: inherited release tooling validates tag, draft state, SHA, and asset names but not the `prerelease` flag; its existing deferred item remains authoritative. |
| edge-case-hunter-r16 | GitHub Release verification accepts corrupted or substituted asset bytes. | medium | defer | carried: the inherited verifier checks filenames rather than artifact integrity; the existing release-hardening ledger item remains authoritative. |
| edge-case-hunter-r16 | CodeQL cancellation applies to main pushes and scheduled scans. | medium | defer | carried: branch-ref concurrency can cancel evidence for a merged or scheduled revision in inherited Story 5.1 workflow code. |
| edge-case-hunter-r16 | The CodeQL reusable workflow uses a mutable `@main` ref. | medium | defer | carried: upstream movement can alter the security gate without local review; the existing immutable-revision ledger item remains authoritative. |
| edge-case-hunter-r16 | The commitlint reusable workflow uses a mutable `@main` ref. | medium | defer | carried: upstream movement can alter the commit-policy gate without local review; the existing immutable-revision ledger item remains authoritative. |
| edge-case-hunter-r16 | The dependency-review reusable workflow uses a mutable `@main` ref. | medium | defer | carried: upstream movement can alter the dependency gate without local review; the existing immutable-revision ledger item remains authoritative. |
| edge-case-hunter-r16 | A quoted `baseline_commit` can carry trailing non-comment tokens. | low | reject | carried: malformed frontmatter is not an everyday path, and adding a dedicated trailing-token guard is disproportionate to this setup slice. |
| edge-case-hunter-r16-claim | Canonical rejected outcomes are unavailable through the deferred status reader. | false | reject | carried: the fallback is intentionally fail-closed and disclosed pending the tenant-scoped live reader; it returns unknown rather than misclassifying a rejection. |
| blind-hunter-r17 | Setup queries accept fresh tenant membership as Agents administrator authority. | high | defer | `AgentSetupQueryHandlerBase.IsAgentsAdminAsync` returns true for a fresh `ITenantAccessReader` result without checking the Agents administrator role, while the public operations path requires that role. This pre-existing query authorization path can disclose administrator setup data to an ordinary tenant member. |
| blind-hunter-r17 | A malformed known Agent event advances the setup projection checkpoint. | high | defer | carried: deserialization can return null while `Fold` advances sequence; the pre-existing corruption policy is recorded in the deferred-work ledger. |
| blind-hunter-r17 | A future resolved Agent event omitted from `Apply` would advance the checkpoint. | low | reject | The current switch applies the state-changing Agent events and intentionally ignores rejection events; the claimed bad outcome requires a future contract addition that also omits projection handling, and an extra defensive dispatch branch adds complexity without fixing a current delivery. |
| blind-hunter-r17 | A malformed Provider Catalog event can leave a partial projection write. | high | defer | `ProviderCatalogProjectionFold.Fold` stops when deserialization returns null, but the handler writes the returned partial model and can acknowledge the delivery; this pre-existing corruption behavior needs a projection failure policy. |
| blind-hunter-r17 | No live setup command-status reader is registered. | false | reject | carried: the deferred reader intentionally returns unknown pending the tenant-scoped Story 5.6 binding, so a payload-less result remains unverifiable rather than being misclassified as a rejection. |
| blind-hunter-r17 | Rejected and Blocked setup outcomes map to retryable Unavailable in the UI. | medium | defer | carried: the terminal UI mapping remains coupled to the deliberately deferred live status reader and is owned by DW-12. |
| blind-hunter-r17 | A direct trusted CreateAgent command can store a body tenant different from its envelope tenant. | high | defer | The supplied orchestrator rewrites the body tenant, but `AgentAggregate.Handle(CreateAgent)` persists `command.TenantId` without comparing it to `envelope.TenantId`. A direct or misconfigured trusted command can cross scopes; this pre-existing domain invariant is already recorded in the deferred ledger and the completed 5.2 follow-up spec. |
| blind-hunter-r17 | Three inherited security workflows use mutable `@main` refs. | medium | defer | carried: CodeQL, commitlint, and dependency-review can change with an upstream branch movement; the existing immutable-revision ledger item owns this inherited work. |
| blind-hunter-r17 | A stray NuGet archive in `nupkgs` can be published. | medium | defer | `pack-release-packages.py` preserves archives outside the manifest while `publish-release-packages.sh` pushes the entire `nupkgs/*.nupkg` glob; a stray archive can bypass the manifest preflight in this inherited release tooling. |
| blind-hunter-r17 | Multi-package publication cannot resume after a partial push. | high | defer | carried: the inherited all-absent preflight plus non-transactional push can strand an immutable partial version set. |
| blind-hunter-r17 | GitHub Release verification checks asset names but not bytes. | medium | defer | carried: the inherited verifier accepts corrupted or substituted assets with expected names; the release-hardening ledger item remains authoritative. |
| blind-hunter-r17 | The configuration page uses sibling titled sections instead of `FluentAccordion`. | medium | defer | carried: DW-18 records this pre-existing UX violation; the current pass adds no titled section. |
| edge-case-hunter-r17 | Provider Catalog writes return Unavailable under configured live setup composition. | false | reject | The round-9 decision deliberately keeps catalog writes deferred pending Story 5.3; `ProviderCatalogCompositionTests.A_configured_gateway_keeps_catalog_writes_unavailable_while_resolving_projected_reads` pins the fail-closed behavior while reads remain live. |

| blind-hunter-r18 | No production Platform gateway registers `Hexalith.Agents.EventStore`. | high | defer | carried: the external Platform host owns package consumption and `AddAgentsEventStore`; DW-21 remains the promotion blocker. |
| blind-hunter-r18 | Configured Agents composition uses the deferred command-status reader. | false | reject | carried: the fallback intentionally returns unknown until Story 5.6 binds a tenant-scoped live reader, so a payload-less result remains unverifiable rather than falsely classified. |
| blind-hunter-r18 | `Rejected` and `Blocked` setup outcomes map to retryable `Unavailable` in the UI. | medium | defer | carried: the terminal mapping is coupled to the deferred live status-reader binding and remains owned by DW-12. |
| blind-hunter-r18 | Setup queries trust tenant and Agent identifiers embedded in the stored model. | high | defer | carried: a mis-keyed projection can disclose another scope; this pre-existing query path remains recorded in the deferred ledger. |
| blind-hunter-r18 | Setup queries accept fresh tenant membership as Agents administrator authority. | high | defer | carried: `IsAgentsAdminAsync` does not check the administrator role; the pre-existing query authorization issue is already recorded in this log and DW-2. |
| blind-hunter-r18 | Initial configuration-page loading lets gateway exceptions escape. | medium | defer | carried: `OnInitializedAsync` catches disposal cancellation only; the pre-existing unavailable-state issue is already in the deferred ledger. |
| blind-hunter-r18 | A malformed known-event payload advances the setup projection checkpoint. | high | defer | carried: deserialization can return null while the fold advances sequence; the pre-existing corruption-policy issue is already recorded in the deferred ledger. |
| blind-hunter-r18 | A later concurrent projection can leave response-mode and other editable drafts stale after confirmation. | maybe-false | defer | carried: post-write polling preserves local drafts; whether to replace, merge, or flag a draft after another administrator's change still needs the DW-17 product rule. For the page's own response-mode write, the submitted selection already equals the retained draft. |
| blind-hunter-r18 | Multi-package NuGet publication cannot recover cleanly after a partial push. | high | defer | carried: inherited all-absent preflight plus non-transactional publication can strand an immutable partial version set; the existing release ledger entry owns it. |
| blind-hunter-r18 | NuGet publication verification checks IDs and versions without comparing published package bytes. | medium | defer | Verified: `verify-nuget-publication.py` accepts matching registration-leaf ID/version and never downloads or hashes package archives; a different archive at that version would satisfy this gate. This inherited release-integrity concern is separate from setup correlation. |
| blind-hunter-r18 | Three inherited security workflows consume mutable `@main` reusable-workflow refs. | medium | defer | carried: upstream movement can alter security and commit-policy gates without a local revision; the immutable-revision ledger item remains authoritative. |
| blind-hunter-r18 | CodeQL cancellation applies to main pushes and scheduled scans. | medium | defer | carried: branch-ref concurrency can cancel scan evidence for a merged or scheduled revision; the inherited workflow issue is already in the ledger. |
| blind-hunter-r18 | GitHub Release verification accepts a stable tag marked prerelease. | medium | defer | carried: the inherited verifier checks tag and draft state but not the `prerelease` flag; the release ledger already records this. |
| edge-case-hunter-r18-claim | A payload-less rejection reaches only the deferred command-status reader. | false | reject | carried: the fallback is intentionally fail-closed and disclosed pending the tenant-scoped Story 5.6 reader; it returns unknown rather than inventing a terminal rejection. |
| edge-case-hunter-r18 | A returned `Rejected` setup status remains retryable in the UI. | medium | defer | carried: the branch remains coupled to the deferred live status reader and is owned by DW-12. |

##### Design Notes

`DomainResult.ResultPayload` already crosses EventStore only for completed success/no-op results and participates in idempotency replay. Carry only effect and resulting version; the gateway response owns message/correlation identity.

A later projected version confirms a command-derived target because ordered projection cannot skip that earlier event. No-op completes without polling; missing payload remains `UnableToVerify`.

Reserved-extension flow is deliberately small: the general sanitizer permits colon syntax, the controller continues
to discard caller-provided `actor:globalAdmin`, and every other colon key must be claimed by exactly one registered
policy. The Agents policy accepts only its exact key/value/command combinations when the authenticated
scheme is `DaprInternal` and `dapr_caller_app_id` equals the configured Agents app-id. Zero or multiple policy
claims reject before admission; a similarly named JWT claim is insufficient.

The activation version belongs to the retained public operation options as a caller-proposed concurrency
precondition, not as an authorization verdict. The Agents server validates it, strips any client attempt to populate
the internal extension, writes the positive invariant-decimal value itself, and EventStore includes it in canonical intent. A completed first attempt
can therefore replay with N even after its activation event projects N+1; a command not already admitted reaches
the aggregate and is rejected when current state differs from N.

##### Verification

**Commands:**
- `pwsh ./eng/verify-story-5.2.ps1` -- expected: every named Story 5.2 gate passes, including the EventStore
  package floor supplied by the imported Builds catalog, split-provider gateway admission, and reserved-extension trust.
- `dotnet build Hexalith.Agents.slnx --configuration Debug -warnaserror -p:UseHexalithProjectReferences=true -p:NuGetAudit=false` -- expected: warning-free source-mode development build with additive contracts.
- `dotnet build Hexalith.Agents.slnx --configuration Release -warnaserror -p:UseHexalithProjectReferences=false -p:NuGetAudit=false` -- expected: warning-free package-mode release build.
- `dotnet pack src/Hexalith.Agents.EventStore/Hexalith.Agents.EventStore.csproj --configuration Release -p:UseHexalithProjectReferences=false -p:NuGetAudit=false` -- expected: the package contains its public registration surface and only declared package dependencies.
- `python3 -m unittest discover -s tests/tooling/story_review_readiness -p '*_test.py'` -- expected: readiness-gate regressions pass.
- `git diff --check` in each owning repository -- expected: no whitespace errors.

##### Dev Agent Record

<!-- dev-agent-test-evidence:start -->
###### Latest Release Test Evidence

Run (UTC): 2026-09-22T22:39:00Z

| Test project | Total | Passed | Failed | Skipped | Pending | Other |
|---|---:|---:|---:|---:|---:|---:|
| Hexalith.Agents.Client.Tests | 6 | 6 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Contracts.Tests | 687 | 687 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Server.Tests | 614 | 614 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.Tests | 805 | 805 | 0 | 0 | 0 | 0 |
| Hexalith.Agents.UI.Tests | 1099 | 1099 | 0 | 0 | 0 | 0 |
| **Total** | 3211 | 3211 | 0 | 0 | 0 | 0 |

Result: PASS
<!-- dev-agent-test-evidence:end -->
###### File List

###### Follow-up -2 paths

These paths contain follow-up -2 work. Some also contain later Story 5.1, CI/release, or follow-up -3 changes; the baseline gate compares whole paths, not individual changes within a path.

- `.github/workflows/ci.yml`
- `Directory.Packages.props`
- `Hexalith.Agents.slnx`
- `_bmad-output/initiative-agents/deferred-work.md`
- `_bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations-2.md`
- `_bmad-output/initiative-agents/archive-v6/sprint-status.yaml`
- `docs/migrations/story-5.2-command-identities.md`
- `eng/release-packages.json`
- `eng/verify-story-5.2.ps1`
- `references/Hexalith.EventStore`
- `src/Hexalith.Agents.Contracts/Agent/AgentActivationBlocker.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentLaunchReadinessBlocker.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentLifecycleStatus.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentResponseMode.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupFreshness.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupResultPayload.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupTrustedExtensions.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupTruthState.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteEffect.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteResult.cs`
- `src/Hexalith.Agents.Contracts/Agent/AgentSetupWriteStatus.cs`
- `src/Hexalith.Agents.Contracts/Agent/ApproverPolicyBasisDisclosure.cs`
- `src/Hexalith.Agents.Contracts/Agent/Events/Rejections/AgentActivationConfigurationVersionMismatchRejection.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentCallOperationStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentCommandAcceptance.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationError.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationErrorCode.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationOptions.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationResult.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentOperationStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/AgentReadinessStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/AuditAvailabilityStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/OperationalStatusInspectionStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/ProposalOperationStatus.cs`
- `src/Hexalith.Agents.Contracts/Operations/ProviderModelReadinessStatus.cs`
- `src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverter.cs`
- `src/Hexalith.Agents.Contracts/Serialization/UnknownFallbackEnumConverterFactory.cs`
- `src/Hexalith.Agents.EventStore/ActivateAgentIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/AgentSetupIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/AgentsEventStoreServiceCollectionExtensions.cs`
- `src/Hexalith.Agents.EventStore/AgentsTrustedCommandExtensionPolicy.cs`
- `src/Hexalith.Agents.EventStore/ConfigureAgentResponseModeIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/CreateAgentIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/DisableAgentIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.EventStore/Hexalith.Agents.EventStore.csproj`
- `src/Hexalith.Agents.EventStore/UpdateAgentConfigurationIdempotencyIntentAdapter.cs`
- `src/Hexalith.Agents.Server/Api/AgentSetupCommandHeadersFilter.cs`
- `src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionContextOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionGateOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionGenerationOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionPostingOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalAbandonmentOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalApprovalOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalEditOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalExpiryOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalRegenerationOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionProposalRejectionOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/AgentInteractions/AgentInteractionRequestOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentActivationProviderRevalidation.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentActivationRevalidationOutcome.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentActivationRevalidationRequest.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentAdministrationOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentAdministrationOutcome.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentAdministrationRequest.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentApproverPolicyOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentContentSafetyPolicyOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentPartyIdentityOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentProviderSelectionOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentResponseModeOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentResponseModeOutcome.cs`
- `src/Hexalith.Agents.Server/Application/Agents/AgentResponseModeRequest.cs`
- `src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs`
- `src/Hexalith.Agents.Server/Application/Agents/ProviderCatalogAdministrationOrchestrator.cs`
- `src/Hexalith.Agents.Server/Application/Queries/AgentInteractionAuditQueryHandlerBase.cs`
- `src/Hexalith.Agents.Server/Application/Queries/AgentSetupQueryHandlerBase.cs`
- `src/Hexalith.Agents.Server/Application/Queries/ProviderCatalogQueryHandlerBase.cs`
- `src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs`
- `src/Hexalith.Agents.Server/Hexalith.Agents.Server.csproj`
- `src/Hexalith.Agents.Server/Ports/AgentCommandDispatchFailure.cs`
- `src/Hexalith.Agents.Server/Ports/AgentCommandIdentityFactory.cs`
- `src/Hexalith.Agents.Server/Ports/DeferredAgentCommandDispatcher.cs`
- `src/Hexalith.Agents.Server/Ports/DeferredAgentCommandStatusReader.cs`
- `src/Hexalith.Agents.Server/Ports/EventStoreAgentCommandDispatcher.cs`
- `src/Hexalith.Agents.Server/Ports/IAgentCommandDispatcher.cs`
- `src/Hexalith.Agents.Server/Ports/IAgentCommandIdentityFactory.cs`
- `src/Hexalith.Agents.Server/Ports/IAgentCommandStatusReader.cs`
- `src/Hexalith.Agents.Server/Projections/AgentSetupProjectionFold.cs`
- `src/Hexalith.Agents.Server/Projections/ProviderCatalogProjectionFold.cs`
- `src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor`
- `src/Hexalith.Agents.UI/Components/_Imports.razor`
- `src/Hexalith.Agents.UI/Resources/AgentsResources.fr.resx`
- `src/Hexalith.Agents.UI/Resources/AgentsResources.resx`
- `src/Hexalith.Agents.UI/Services/Gateways/AgentsClientProviderCatalogGateway.cs`
- `src/Hexalith.Agents.UI/Services/Gateways/AgentsClientSetupGateway.cs`
- `src/Hexalith.Agents.UI/Services/Gateways/DeferredAgentSetupGateway.cs`
- `src/Hexalith.Agents.UI/Services/Gateways/IAgentSetupGateway.cs`
- `src/Hexalith.Agents.UI/State/AgentSetupAttempt.cs`
- `src/Hexalith.Agents/Agent/AgentAggregate.cs`
- `src/Hexalith.Agents/Agent/AgentSetupDomainResult.cs`
- `src/Hexalith.Agents/Agent/AgentState.cs`
- `test/Hexalith.Agents.Contracts.Tests/AgentContractsRoundTripTests.cs`
- `test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentActivationApproverRevalidationTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentAdministrationOrchestratorTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentApproverPolicyOrchestratorTests.cs`
- `test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentContentSafetyPolicyOrchestratorTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentPartyIdentityOrchestratorTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentProviderSelectionOrchestratorTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentResponseModeOrchestratorTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentSetupCompositionTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentSetupProjectionTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentSetupQueryHandlerTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentsEventStoreGatewayIntegrationTests.cs`
- `test/Hexalith.Agents.Server.Tests/AgentsOperationEndpointsTests.cs`
- `test/Hexalith.Agents.Server.Tests/EventStoreAgentAdministrationOperationsTests.cs`
- `test/Hexalith.Agents.Server.Tests/EventStoreAgentCommandDispatcherTests.cs`
- `test/Hexalith.Agents.Server.Tests/EventStoreProviderCatalogOperationsTests.cs`
- `test/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj`
- `test/Hexalith.Agents.Server.Tests/PackageInventoryTests.cs`
- `test/Hexalith.Agents.Server.Tests/ProjectReferenceDirectionTests.cs`
- `test/Hexalith.Agents.Server.Tests/ProviderCatalogAuthorizationTests.cs`
- `test/Hexalith.Agents.Server.Tests/ProviderCatalogCompositionTests.cs`
- `test/Hexalith.Agents.Server.Tests/ServerSerializationConformanceTests.cs`
- `test/Hexalith.Agents.Tests/AgentAggregateTests.cs`
- `test/Hexalith.Agents.Tests/AgentContentSafetyActivationTests.cs`
- `test/Hexalith.Agents.Tests/AgentLaunchReadinessTests.cs`
- `test/Hexalith.Agents.Tests/AgentLifecycleConfigurationVersionTests.cs`
- `test/Hexalith.Agents.Tests/AgentPartyIdentityTests.cs`
- `test/Hexalith.Agents.Tests/AgentProviderSelectionTests.cs`
- `test/Hexalith.Agents.Tests/AgentResponseApproverActivationTests.cs`
- `test/Hexalith.Agents.Tests/AgentSetupDomainResultTests.cs`
- `test/Hexalith.Agents.Tests/AgentTestData.cs`
- `test/Hexalith.Agents.UI.Tests/AgentConfigurationTests.cs`
- `test/Hexalith.Agents.UI.Tests/AgentsClientProviderCatalogGatewayTests.cs`
- `test/Hexalith.Agents.UI.Tests/AgentsClientSetupGatewayTests.cs`
- `test/Hexalith.Agents.UI.Tests/AgentsTestContext.cs`
- `test/Hexalith.Agents.UI.Tests/DeferredGatewayTests.cs`
- `test/Hexalith.Agents.UI.Tests/LegacyAgentSetupGateway.cs`
- `test/Hexalith.Agents.UI.Tests/LocalizationResourceTests.cs`
- `tests/tooling/story_review_readiness/story_review_readiness_test.py`
- `tools/check-story-review-readiness.py`

###### Other paths required by the baseline, outside follow-up -2

These paths entered the baseline diff through other Story 5.1, CI/release, follow-up -3, tooling, documentation, or submodule-pointer changes. They are included only for the gate's path reconciliation and are not claimed as follow-up -2 work.

- `.github/dependabot.yml`
- `.github/workflows/codeql.yml`
- `.github/workflows/commitlint.yml`
- `.github/workflows/dependency-review.yml`
- `.github/workflows/release.yml`
- `.releaserc.json`
- `Directory.Build.props`
- `_bmad-output/implementation-artifacts/deferred-work-archive.md`
- `_bmad-output/initiative-agents/archive-v6/epic-5-context.md`
- `_bmad-output/initiative-agents/archive-v6/spec-5-1-adopt-hexalith-builds-as-the-sole-package-version-authority.md`
- `_bmad-output/initiative-agents/archive-v6/spec-5-1-correct-platform-hosting-boundary-and-quality-gates.md`
- `_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-establish-build-package-boundary-and-basic-ci-gates-plan.md`
- `_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-configure-hexa-through-live-eventstore-operations-plan.md`
- `_bmad-output/implementation-artifacts/spec-implement-agents-ci-cd.md`
- `_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/.memlog.md`
- `_bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md`
- `_bmad-output/initiative-agents/archive-v6/epics.md`
- `_bmad-output/initiative-agents/external-dependency-register.md`
- `_bmad-output/initiative-agents/launch-readiness-register.md`
- `_bmad-output/initiative-agents/sprint-change-proposal-2026-09-16/sprint-change-proposal-2026-09-16.md`
- `_bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md`
- `_bmad-output/initiative-agents/ux-agents-2026-06-23/EXPERIENCE.md`
- `commitlint.config.mjs`
- `eng/semantic-release-plan.mjs`
- `eng/verify-story-5.3.ps1`
- `eng/verify-story.ps1`
- `global.json`
- `package-lock.json`
- `package.json`
- `references/Hexalith.Builds`
- `references/Hexalith.Commons`
- `references/Hexalith.Conversations`
- `references/Hexalith.FrontComposer`
- `references/Hexalith.Memories`
- `references/Hexalith.PolymorphicSerializations`
- `references/Hexalith.Tenants`
- `scripts/pack-release-packages.py`
- `scripts/publish-release-packages.sh`
- `scripts/validate-consumer-package-references.py`
- `scripts/validate-nuget-packages.py`
- `scripts/verify-github-release.py`
- `scripts/verify-nuget-publication.py`
- `scripts/verify-release-source.py`
- `src/Hexalith.Agents.UI/Hexalith.Agents.UI.csproj`
- `src/Hexalith.Agents.Contracts/Agent/AgentInspectionStatus.cs`
- `src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs`
- `src/Hexalith.Agents.Server/Program.cs`
- `test/Hexalith.Agents.Server.Tests/BuildContractConformanceTests.cs`
- `test/Hexalith.Agents.Server.Tests/PackageVersionCentralizationTests.cs`
- `test/Hexalith.Agents.Contracts.Tests/WideSignedToleranceStatus.cs`
- `tests/tooling/dependency_commit_contract_test.py`
- `tests/tooling/github_release_verification_test.py`
- `tests/tooling/release_source_proof_test.py`
- `tests/tooling/semantic_release_plan_test.py`
- `tests/tooling/story_review_readiness/__init__.py`
- `tests/tooling/verify_nuget_publication_test.py`


##### Current audit policy reconciliation (2026-10-24)

The historical advisory exceptions in this completed specification do not describe
current verification policy. `../../../../implementation-artifacts/spec-five-deferred-build-verification-items.md`
already established all-dependency NuGet auditing with warnings as errors and only
NU1901/NU1902 exemptions; NU1903/NU1904 fail ordinary CI. The later admission and
verification batch removed routine NuGetAudit=false arguments. This supersedes the
old single-advisory wording without changing frozen historical intent or granting
a new exception. Fresh effective-property and controlled verifier evidence is
recorded in [the deferred evidence reconciliation](../../../../implementation-artifacts/deferred-evidence-reconciliation-2026-10-24.md#high-and-critical-nuget-audit-diagnostics).

### spec-5-2-configure-hexa-through-live-eventstore-operations

Original record: _bmad-output/initiative-agents/archive-v6/spec-5-2-configure-hexa-through-live-eventstore-operations.md.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

##### Intent

**Problem:** The historical Story 5.2 delivered live administration and setup projection, but lifecycle events do not advance `ConfigurationVersion`, so read-your-writes polling can confirm pre-transition lifecycle truth.

**Approach:** Evolve lifecycle events additively and propagate their versions through replay, projection, UI polling, and later interaction snapshots.

**Decision (2026-09-13):** Deliver only the lifecycle-version remediation identified by sprint tracking. Defer immutable Party provisioning/link retirement and command-specific projection correlation; keep canonical Story 5.2 `in-progress` after this slice.

</frozen-after-approval>

##### Implementation Notes

- Preserved the one-argument lifecycle-event constructors and added an init-only `ConfigurationVersion`; zero is the legacy sentinel and never causes a synthetic replay increment.
- Updated aggregate emission, state replay, setup projection evidence, UI N+1 catch-up, and interaction-snapshot passthrough evidence. Added the named `AgentLifecycleConfigurationVersionTests` focused suite.
- Aligned the root bUnit pin with the referenced FrontComposer test stack at 2.10.3 so source-mode UI verification remains buildable.
- Verification passed: warning-as-error solution build, 100 directly affected tests, and the complete `eng/verify-story-5.2.ps1` gate including all five owning regression projects.
- Treated this scoped remediation as non-epic work for sprint synchronization: the canonical 5.2 tracker remains `in-progress`, and the full Party/correlation gaps stay deferred.

##### Review Triage Log

Blind Hunter floor: `(41,324-byte diff + 6,716 untracked bytes) / 1,000 = 48.04 kB`; `N = min(floor(sqrt(48.04) + 1), 10) = 7`. Thirteen findings were triaged:

1. **Deferred:** submitted-but-rejected/no-op commands need a terminal-outcome projection contract; captured with the command/outcome/projection correlation item in `../../../deferred-work.md`.
2. **Deferred:** safe re-submission after polling timeout needs the same outcome-aware correlation/rebase contract; captured in that item.
3. **Deferred:** a concurrent command can still satisfy an N+1 threshold; exact command correlation remains explicitly out of this slice.
4. **Rejected:** reducers consistently trust persisted event payloads, while aggregate emission proves exact `current + 1` and projection delivery separately enforces stream sequence continuity. Adding lifecycle-only reducer sequencing would be inconsistent with all other configuration events.
5. **Patched:** negative lifecycle versions now throw before lifecycle or version mutation, with focused coverage; zero alone remains the legacy sentinel.
6. **Patched:** UI fixtures now keep inner/outer configuration versions aligned and lifecycle tests return a real version-4 transitioned projection before confirmation.
7. **Rejected:** the frozen intent claims only bumped-version passthrough into an existing interaction snapshot; it does not claim the deliberately deferred reader binding is live.
8. **Patched:** projection coverage now includes activation and proves the payload configuration version is used when it differs from stream sequence.
9. **Rejected for historical rewrite; current state patched:** the append-only DW-4 record remains historical, while the current sprint comment records the completed lifecycle half and the latest deferred entry isolates the remaining outcome/correlation work.
10. **Patched:** the sprint tracker retains `in-progress` while accurately naming the completed lifecycle slice and remaining canonical scope.
11. **Patched:** the bUnit 2.10.3 root pin is synchronized into the Epic 5 stack baseline and Architecture Spine, and stale Story 5.6 debt wording is removed.
12. **Patched:** disable documentation now distinguishes preserved configuration content/history from the advancing configuration version.
13. **Rejected:** tracked repository C# files currently use LF consistently; normalizing only touched files to CRLF would create isolated mechanical churn rather than improve this bounded change.

### spec-5-2-enforce-complete-launch-readiness-before-callability

Original record: _bmad-output/initiative-agents/archive-v6/spec-5-2-enforce-complete-launch-readiness-before-callability.md.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

##### Intent

**Problem:** Agent configure, response-mode, and lifecycle mutations still hit deferred/unavailable seams, so administrators cannot change durable Agent state through authorized live EventStore commands and see the same current projected truth on API/client and FrontComposer.

**Approach:** Bind the existing public administration surface to a live DomainService/EventStore command-query-projection path for configure, response-mode, and lifecycle; publish one authoritative setup read model with version/freshness; and prove replay, conflict, authorization, and no-disclosure with persisted end-state evidence. Do not claim callability or activation readiness.

##### Boundaries & Constraints

**Always:** Treat `_bmad-output/initiative-agents/archive-v6/epics.md` Story 5.2 as executable authority. Authorize tenant Agent-administration before mutation or lookup-dependent disclosure. Keep aggregate handlers pure; impure work stays in application adapters. Preserve submitted → authoritative-pending → projection-confirmed truth. Keep lifecycle `active` distinct from callability. Reuse Parties/Tenants EventStore Client/projection patterns and existing Agents contracts/orchestrator trusted-extension style. Return structured accepted identities only — no stream, aggregate, workflow, or Provider SDK leakage.

**Ask First:** If Story 5.1 awaiting-operator work is required to keep the Agents DomainService host packageable for this story's verify path, stop and ask before inventing a parallel host. If live conflict semantics require a public ExpectedRevision contract change beyond EventStore envelope revision handling, stop and ask.

**Never:** Do not implement archived launch-readiness Story 5.2 outcomes, nor Stories 5.3–5.7 Provider/Party/readiness/host/activation work. Do not treat lifecycle active, optimistic UI, or partial configuration as callable. Do not disclose another tenant's existence, instructions, counts, diagnostics, or audit summaries. Do not leave deferred dispatcher/gateway as the production administration path for in-scope commands/queries.

##### I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Authorized command | Valid configure, response-mode, or lifecycle command at expected revision | Persist Agent events via DomainService/EventStore; return structured accepted identity; replay reconstructs identical state | Typed validation/conflict; no partial mutation or infra leak |
| Setup query and UI | Accepted events projected | Same authoritative identity/config/lifecycle/response-mode/policy refs + configuration version, projection version, freshness; distinguish submitted / authoritative-pending / projection-confirmed | Never infer callability from lifecycle or optimistic state |
| Duplicate/stale/invalid/replay | Duplicate command, stale revision, invalid fields, or replayed projection delivery | Exact duplicates idempotent; conflicts/validation typed; persisted read-model end state deterministic | Do not overwrite prior state or accept partial/optimistic success as evidence |
| Unauthorized/cross-tenant | Missing Agent-admin authority or other tenant | Deny before mutation, disclosure, or Provider/Party/Conversation/secret side effect | Reveal no target existence, instructions, counts, diagnostics, accessible names, or audit summary |

</frozen-after-approval>

##### Code Map

- `_bmad-output/initiative-agents/archive-v6/epics.md:1213-1260` -- authoritative Story 5.2 scope, ACs, evidence manifest, dependency on 5.1.
- `src/Hexalith.Agents.Contracts/Agent/Commands/{UpdateAgentConfiguration,ConfigureAgentResponseMode,ActivateAgent,DisableAgent,CreateAgent}.cs` -- public write payloads already defined.
- `src/Hexalith.Agents.Contracts/Agent/Queries/{GetAgentConfigurationQuery,GetAgentStatusQuery}.cs` -- setup queries marked deferred; wire live handlers.
- `src/Hexalith.Agents.Contracts/Agent/AgentStatusView.cs:51-75` -- current status DTO; extend or companion for projection version + freshness without leaking instructions text.
- `src/Hexalith.Agents/Agent/{AgentAggregate,AgentState,AgentConfigurationPolicy,AgentInspection}.cs` -- pure handlers/replay/policy/status projection; Level-2 reuse, do not rewrite semantics.
- `src/Hexalith.Agents.Server/Ports/{IAgentCommandDispatcher,DeferredAgentCommandDispatcher}.cs` -- replace deferred throw with live EventStore gateway submit.
- `src/Hexalith.Agents.Server/Application/Agents/AgentResponseModeOrchestrator.cs:54-79` -- authorize → strip/repopulate `actor:agentsAdmin` → dispatch pattern to reuse for update/activate/disable/create.
- `src/Hexalith.Agents.Server/Projections/.gitkeep` -- empty; add Agent setup projection using Parties `PartyDetailSdkProjectionHandler` + `IReadModelStore`/`IReadModelFreshness` pattern.
- `src/Hexalith.Agents.Server/Application/Queries/AgentInteractionAuditQueryHandlerBase.cs` -- auth-before-disclosure query template for setup `IDomainQueryHandler`s.
- `src/Hexalith.Agents.Server/Program.cs:29-31,50,87,202,206-207` -- DomainService already registered; swap deferred DI binds and keep Unavailable client out of live path.
- `src/Hexalith.Agents.Client/IAgentAdministrationOperations.cs` + `UnavailableOperations.cs` -- public ops shape; implement live configure/query/lifecycle without EventStore types on the public surface.
- `src/Hexalith.Agents.Server/Endpoints/AgentsOperationEndpoints.cs:52-83` -- BFF routes already map administration; keep contract, bind live client.
- `src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor` + `IAgentSetupGateway`/`DeferredAgentSetupGateway` -- bind live reads/writes; add truth-flow states; no callability inference.
- Reuse (read-only examples): `references/Hexalith.Parties/.../PartyDetailSdkProjectionHandler.cs`, `HttpPartiesCommandClient`, `references/Hexalith.Tenants/.../TenantQueryHandlerBase.cs`, `references/Hexalith.EventStore/.../EventStoreDomainServiceExtensions.cs`.
- Tests to extend/add: `test/Hexalith.Agents.Tests/AgentStateReplayTests.cs`; new EventStore integration + setup-query + auth/disclosure + UI truth-flow tests; `eng/verify-story.ps1` currently 5.1-only — add `eng/verify-story-5.2.ps1` (or extend parametric verifier) per evidence manifest.

##### Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Agents.Server/Ports/` + `Program.cs` -- bind live `IAgentCommandDispatcher` to EventStore DomainService/gateway submit; keep fail-closed only for out-of-scope seams -- replace deferred throw for in-scope administration.
- [x] `src/Hexalith.Agents.Server/Application/Agents/` -- add/complete authorize-then-dispatch orchestrators for UpdateConfiguration, Activate, Disable, and Create mirroring `AgentResponseModeOrchestrator` trusted-extension rules.
- [x] `src/Hexalith.Agents.Server/Projections/` + Contracts setup view -- implement Agent setup projection/read model with configuration version, projection version, and freshness; wire `IDomainQueryHandler` for `GetAgentConfigurationQuery`/`GetAgentStatusQuery`.
- [x] `src/Hexalith.Agents.Client/` + `AgentsOperationEndpoints` -- implement live `IAgentAdministrationOperations` returning structured accepted identities and the same projected setup truth; no EventStore internals on public types.
- [x] `src/Hexalith.Agents.UI/` (`AgentConfiguration.razor`, `IAgentSetupGateway`) -- bind live gateway; support configure/response-mode/lifecycle writes; render submitted / authoritative-pending / projection-confirmed; never treat lifecycle active as callable.
- [x] `test/` + `eng/verify-story-5.2.ps1` -- add aggregate/replay, live EventStore command-query-projection, duplicate/conflict/replay, cross-tenant auth/no-disclosure, and UI truth-flow tests with persisted read-model end-state assertions; wire verifier to those tests.

**Acceptance Criteria:**
- Given an authorized tenant administrator and a valid configure, response-mode, or lifecycle command, when the public client/API dispatches through the DomainService boundary, then EventStore persists the Agent events, replay reconstructs identical state and safe change evidence, and the response exposes a structured accepted identity rather than infrastructure internals.
- Given accepted Agent events, when the setup query and FrontComposer surface load, then both expose the same authoritative identity/configuration/lifecycle/response-mode/policy/version/freshness state and distinguish submitted, authoritative-pending, and projection-confirmed terminal truth without treating lifecycle active as callable.
- Given duplicate commands, stale expected revisions, invalid fields, or replayed projection deliveries, when focused tests execute, then duplicates are idempotent, failures are typed, prior state is preserved, and the persisted read-model end state remains deterministic with no partial or optimistic success accepted as evidence.
- Given an unauthorized caller or a caller from another tenant, when configuration commands or queries execute, then authorization denies before mutation or lookup-dependent disclosure, produces no Provider/Party/Conversation/secret side effect, and reveals no target-tenant existence or sensitive instructions.

##### Spec Change Log

- 2026-08-05: Human selected current canonical Story 5.2. Replaced the archived launch-readiness collision with the bounded configure-through-EventStore intent.
- 2026-08-09: Re-planned after clean-tree unblock; drained live-binding investigation into Code Map/Tasks (deferred dispatcher, empty projections, unavailable client/UI gateway, missing verify-story-5.2).

##### Design Notes

Filename slug still reflects the archived title; numeric Story 5.2 in `epics.md` is authority. Story 5.1 is `awaiting-operator` for EXT-HOST-1 register updates — treat package/host baseline as already landed unless verify proves otherwise. Mirror Parties projection freshness (`IReadModelFreshness`) rather than inventing Agents-only metadata. Keep `IAgentConfigurationSnapshotReader` consistent with the new setup read model only as needed for non-contradiction; call-path callability remains later stories.

##### Verification

**Commands:**
- `pwsh ./eng/verify-story-5.2.ps1` -- expected: exit 0; focused Story 5.2 tests pass including negative auth/disclosure and persisted read-model assertions.
- `dotnet test test/Hexalith.Agents.Tests test/Hexalith.Agents.Server.Tests test/Hexalith.Agents.UI.Tests --filter "FullyQualifiedName~AgentConfiguration|FullyQualifiedName~AgentSetup|FullyQualifiedName~AgentStateReplay"` -- expected: pass for in-scope suites (adjust filter to final test names).

**Manual checks (if no CLI):**
- After an authorized configure command, API/client and `/agents/configuration` show identical projection-confirmed state; lifecycle Success is not shown as callable.

##### Suggested Review Order

**Live command path**

- Host registers live setup services when EventStore BaseUrl is configured.
  [`Program.cs:210`](../../../../../src/Hexalith.Agents.Server/Program.cs#L210)

- Conditional DI swaps deferred dispatcher/client for EventStore-backed implementations.
  [`AgentSetupServiceCollectionExtensions.cs:32`](../../../../../src/Hexalith.Agents.Server/Composition/AgentSetupServiceCollectionExtensions.cs#L32)

- Gateway submit uses message id as idempotency key for exact duplicates.
  [`EventStoreAgentCommandDispatcher.cs:57`](../../../../../src/Hexalith.Agents.Server/Ports/EventStoreAgentCommandDispatcher.cs#L57)

- Trusted tenant overwrites CreateAgent body before authorize-then-dispatch.
  [`AgentAdministrationOrchestrator.cs:72`](../../../../../src/Hexalith.Agents.Server/Application/Agents/AgentAdministrationOrchestrator.cs#L72)

- Activation revalidates projected provider/approver before aggregate gates.
  [`EventStoreAgentAdministrationOperations.cs:152`](../../../../../src/Hexalith.Agents.Server/Application/Agents/EventStoreAgentAdministrationOperations.cs#L152)

**Setup projection and queries**

- Checkpointed Agent setup projection owns the durable read-model slot.
  [`AgentSetupProjectionHandler.cs:24`](../../../../../src/Hexalith.Agents.Server/Projections/AgentSetupProjectionHandler.cs#L24)

- Pure fold builds redacted setup state without instruction text.
  [`AgentSetupProjectionFold.cs:86`](../../../../../src/Hexalith.Agents.Server/Projections/AgentSetupProjectionFold.cs#L86)

- Auth-before-disclosure query handlers serve identical setup truth.
  [`AgentSetupQueryHandlerBase.cs:32`](../../../../../src/Hexalith.Agents.Server/Application/Queries/AgentSetupQueryHandlerBase.cs#L32)

- Expected-version lag maps to AuthoritativePending vs ProjectionConfirmed.
  [`AgentSetupViewFactory.cs:54`](../../../../../src/Hexalith.Agents.Server/Projections/AgentSetupViewFactory.cs#L54)

**Public contracts and BFF**

- Setup view carries versions, freshness, and truth stage without secrets.
  [`AgentSetupView.cs:22`](../../../../../src/Hexalith.Agents.Contracts/Agent/AgentSetupView.cs#L22)

- Acceptance returns structured identity at Submitted only.
  [`AgentCommandAcceptance.cs:15`](../../../../../src/Hexalith.Agents.Contracts/Operations/AgentCommandAcceptance.cs#L15)

- Path-scoped administration routes pass agentId and expected version.
  [`AgentsOperationEndpoints.cs:25`](../../../../../src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs#L25)

**FrontComposer truth flow**

- Configure/response-mode bump expected version; activate/disable do not.
  [`AgentConfiguration.razor:284`](../../../../../src/Hexalith.Agents.UI/Components/Pages/AgentConfiguration.razor#L284)

- Live UI gateway maps typed read/write outcomes without fabricating state.
  [`AgentsClientSetupGateway.cs:34`](../../../../../src/Hexalith.Agents.UI/Services/Gateways/AgentsClientSetupGateway.cs#L34)

- Hosts opt into live setup gateway via AddAgentsUiSetup when AgentId is set.
  [`AgentsUiServiceCollectionExtensions.cs:53`](../../../../../src/Hexalith.Agents.UI/Services/Gateways/AgentsUiServiceCollectionExtensions.cs#L53)

**Verification**

- Story verifier runs focused gates plus DI composition assertions.
  [`verify-story-5.2.ps1:62`](../../eng/verify-story-5.2.ps1#L62)
