---
epic: "epic-safe-conversation-invocation-and-automatic-replies"
---

# Retrospective — Epic 2: Safe Conversation Invocation And Automatic Replies

- **Date:** 2026-06-24
- **Project:** agents (Hexalith Agents module)
- **Facilitator:** Amelia (Developer)
- **Mode:** Autonomous (#YOLO) — Project Lead input synthesized from sprint-status, story records, architecture spine, and PRD. No live user prompts were taken.
- **Epic status:** Complete — 6 / 6 stories `done`
- **Previous retrospective:** None (Epic 1 retro is `optional` and was not run — this is the first retrospective)
- **Next epic:** Epic 3 — Proposal Review And Approval Workflow (7 stories, `backlog`)

---

## 1. Epic Summary

Epic 2 delivered the complete **explicit conversation-invocation pipeline** for `hexa`: a Conversation Participant can call the Agent from a Source Conversation and, in Automatic Response Mode, receive a governed, attributed reply — with authorization, dependency readiness, context bounds, content safety, and failure handling all enforced before any side effect.

The six stories accreted, one step at a time, onto a single durable owner — the `AgentInteraction` aggregate:

| Story | Step | Outcome |
| --- | --- | --- |
| 2.1 | Request `hexa` from a Source Conversation | `InteractionRequested` + AD-4 snapshot, deterministic idempotent identity |
| 2.2 | Enforce invocation authorization + dependency readiness | 9-check fail-closed gate → `Authorized` / `Denied` / `Blocked` |
| 2.3 | Build Conversation context with safe bounds | `ContextReady` / `ContextBlocked`, never silent truncation |
| 2.4 | Generate + safety-check Agent output | provider-adapter boundary, `Generated` / `GenerationFailed` / `SafetyFailed`, nothing approvable on failure |
| 2.5 | Post automatic responses through Conversations | Agent-Party-authored message, deterministic `MessageId`, `Posted` / `PostingFailed` |
| 2.6 | Conversation invocation UX + call-status feedback | accessible status taxonomy, fail-closed UX gateway, `hexa`-named invocation panel |

### Delivery metrics

- **Stories completed:** 6 / 6 (100%)
- **Test suite growth (passing, Release, `TreatWarningsAsErrors=true`):**
  - After 2.1: 656 → 2.2: 842 → 2.3: ~930 → 2.4: 1009 → 2.5: 1090 → **2.6: 1281**
  - Final split: ~527 domain · 186 contracts · 232 server · 352 UI
- **Build quality:** 0 warnings / 0 errors on every story, every story.
- **Production incidents:** 0 (not yet deployed — see Readiness, §6).
- **Review outcomes:** Every story approved. Findings: **0 Critical**, **1 High** (Story 2.5, fixed before close), the rest Low and predominantly documentation-hygiene.

---

## 2. Deep Story Analysis — Synthesized Patterns

### What went well

**A single, repeatable step-pattern carried the whole epic.** Every step was built the same way:

1. An **orchestrator** (Server, impure) does all I/O — reads, measurement, provider/Conversations calls — then dispatches **exactly one** command.
2. A **pure aggregate handler** (`AgentInteraction.Handle(...)`) emits events only (AD-3). The aggregate grew from 1 handler (2.1) to 5 (through 2.5) without ever reading another aggregate or doing I/O.
3. A **shared twin-policy** (`Evaluate` for the aggregate, `Decide` for the orchestrator's returned status) computes the decision **once**, so the aggregate and the orchestrator can never drift. `InternalsVisibleTo` exposes it to `*.Server` but deliberately **not** to `*.Server.Tests`, forcing tests to assert through the public surface.

This pattern, first crystallised in Story 2.2's gate, was reused almost verbatim for context (2.3), generation (2.4), and posting (2.5). It is the epic's biggest velocity multiplier and its most important reusable asset.

**Fail-closed-by-default is structural, not aspirational.** Every external dependency is bound to a `Deferred*` adapter that returns a safe not-available/unavailable result. The default DI graph **cannot** invoke a provider, read a Tenants/Agent read-model, evaluate content safety, or post to a Conversation — every unwired path resolves to `Denied` / `ContextBlocked` / `GenerationFailed` / `PostingFailed`. Live behaviour is opt-in behind config sections (`Parties`, `Conversations`); the only live adapters authored this epic are `PartiesAgentPartyDirectory` and the config-gated `ConversationClientContextReader` / `ConversationClientResponsePoster`.

**Sensitive content is confined by construction (AD-14).** Prompt and generated content live only on durable success events (`InteractionRequested`, `AgentOutputGenerated`) and aggregate state — never on commands, views, results, rejections, logs, badges, `aria-label`s, or `data-testid`s. This is enforced by assembly-wide `ContractsSecretNonDisclosureTests` plus per-story exact-name no-leak assertions.

**Quality discipline held the whole way.** 1281 green tests, zero build warnings, and adversarial Senior Developer Reviews on every story that found no correctness defects in production code (the one High was a fail-*open* risk caught in review and fixed with a regression test — see below).

### What was hard / where we struggled

- **Toolchain friction, repeatedly.** Parallel `dotnet build`/`restore` returned exit 1 with no diagnostics (fixed with `-m:1` serialized builds), and VSTest could not open its TCP listener in the sandbox (`SocketException (13)`), forcing the team to run built xUnit v3 executables directly. These were re-encountered and re-solved across stories.
- **Analyzer guard ergonomics.** The negative `state is not { IsRequested: true }` pattern was not recognised as a null-guard (CA1062), failing warnings-as-errors. The positive `state is { IsRequested: true } requested` pattern became the mandated idiom from 2.2 onward.
- **Re-reading context (2.3 → 2.4).** Story 2.3 deliberately discards raw conversation text after token measurement (only counts are kept), so Story 2.4 had to re-read content fresh to build model input — a non-obvious coupling surfaced during design.
- **Contract conformance edge cases.** "No custom attributes" assertions tripped on compiler-emitted `Nullable*Attribute`; "no content member" guards using substring matching tripped safe token-count fields. Both were re-scoped to exact-name / namespace-scoped matching.

### The one genuinely dangerous bug we caught

**Story 2.5, High severity — live membership verify failed *open* on a stale projection.** `ConversationClientResponsePoster.EnsureAiAgentParticipantAsync` inspected `ConversationDetailsV1.Participants` without first checking `Freshness.AllowsTrustBearingDecision()`. A visible-but-stale read could have carried a revoked-but-not-yet-projected membership as `Present` and allowed a post to proceed. Fixed by adding the trust-bearing guard (→ `ConversationUnavailable` when stale) and a dedicated regression test. This is the clearest proof that the adversarial review layer earns its keep — the fail-closed *intent* was right everywhere except the one place a live projection's freshness was assumed rather than checked.

### Recurring review feedback (a real pattern)

Across **all six** stories, the dominant Low-severity finding was the same: **the Dev Agent Record drifted from reality** — stale recorded test counts and File List omissions (a missing test file, a missing QA summary). It was auto-corrected every time, but it recurred every time. This is a process signal, not a code-quality signal, and it is the strongest candidate for a systemic improvement (see Action Items).

---

## 3. Continuity (Previous-Retro Follow-Through)

This is the **first retrospective** for the project. Epic 1's retrospective key is `optional` and was not run, so there are no prior action items to audit. That said, the story records show **strong self-directed continuity without a formal retro**: lessons from one story were explicitly carried into the next (CA1062 positive guard, `-m:1` build, VSTest fallback, shared-policy-no-drift, re-read-via-port, exact-name no-leak). The team is already practising the habit a retro is meant to instil — this retro's job is to make that loop explicit and durable.

---

## 4. Next Epic Preview — Epic 3: Proposal Review And Approval Workflow

Epic 3 lets Approvers discover, edit, regenerate, approve, reject, abandon, or expire **Proposed Agent Replies** (Confirmation Response Mode), with all versions preserved and only one approved version postable (AD-5).

### Dependencies on Epic 2 — and how ready they are

| Epic 3 needs | Epic 2 delivered | Ready? |
| --- | --- | --- |
| `AgentInteraction` durable owner with append-only versions | aggregate + 5-step lifecycle, `GeneratedVersions` is a **list** built to append | ✅ Strong |
| Confirmation-mode branch off generation | 2.4 generates a version and (in confirmation mode) does **not** auto-post; `AgentGenerationKind` reserves room for `Edited` / `Regenerated` | ✅ Strong |
| Proposal-distinct-from-message UX | 2.6 status taxonomy already keeps `Generated` ≠ `Posted`; only `Posted` is "Success" | ✅ Strong |
| Safe-version evidence / audit | content-free evidence types + no-leak guards established epic-wide | ✅ Strong |
| Approver authorization | `ApproverPolicy` snapshot + `IApproverPolicyResolver` port exist (deferred binding) | ⚠️ Pattern ready, live binding deferred |

Epic 3 is unusually well-prepared: 2.4 was explicitly built so the confirmation branch and version-history shape already exist. The same pure-aggregate + deferred-fail-closed pattern extends directly to proposal commands (create / edit / regenerate / approve / reject / abandon / expire).

### Preparation gaps / risks

- **The live-binding backlog is real and concentrated.** Across Epics 1–2, *every* live external binding was deferred behind a `Deferred*` placeholder: read-models (Tenants projection, Agent/AgentInteraction readers), the `IAgentCommandDispatcher`, the provider-SDK adapter, the content-safety engine, the Conversations `AddParticipant` seam, and a runnable AppHost topology. The current plan lands most of this in **Epic 4** (4.1 API/client, 4.3 operational). Epic 3 can be fully built on the deferred pattern, but **nothing is end-to-end live yet**, and Epic 4 is accumulating disproportionate integration risk.
- **Conversations `AddParticipant` seam confirmed absent.** Story 2.5 verified the live Conversations module (commit `46df0cd`) exposes no public `AddParticipantAsync`; membership *establish* returns `SeamUnavailable` (fail-closed). The architecture already anticipated this in its Deferred table ("Story 2.0a prerequisite"). It does not block Epic 3, but it remains a prerequisite for any live automatic post.
- **OQ-10 (bounded-context behavior) still open.** 2.3 shipped the bounded-context *shape* but no approved bounded behavior; not on Epic 3's critical path, but unresolved.

---

## 5. Action Items

| # | Category | Action | Owner | Success criteria |
| --- | --- | --- | --- | --- |
| 1 | Process | **Automate Dev Agent Record accuracy.** Recurring across all 6 stories: stale test counts + File List omissions. Add a closing dev step (script or checklist) that regenerates test counts from the latest run and diffs the File List against `git status` before review. | Amelia (Developer) | A story reaches review with test counts and File List matching `git status`/test output with no review correction. |
| 2 | Technical | **Track the deferred live-binding backlog explicitly.** Create a single living checklist of every `Deferred*` adapter and its target live binding (read-models, `IAgentCommandDispatcher`, provider adapter, content-safety engine, `AddParticipant` seam, AppHost topology) so Epic 4 scope is visible and de-risked early. | Winston (Architect) | A checklist exists listing each `Deferred*` → live-binding pairing with its target story; reviewed before Epic 4 planning. |
| 3 | Technical | **Codify the step-pattern as a written convention.** The orchestrator → single-command → twin-policy (`Evaluate`/`Decide`, `InternalsVisibleTo` Server not Server.Tests) pattern is now load-bearing. Document it so Epic 3's proposal commands follow it without re-derivation. | Winston (Architect) | A short pattern note exists and is referenced by the first Epic 3 story. |
| 4 | Documentation | **Reconcile architecture spine with shipped contracts.** AD-4's enumerated snapshot floor omits `ContentSafetyPolicyVersion`, which the shipped `AgentInteractionSnapshot` includes (code self-documents it as "additive beyond AD-4"). Update the spine so the doc matches the contract. | Paige (Tech Writer) | AD-4 lists `ContentSafetyPolicyVersion` as an additive snapshot field; `updated:` date bumped. *(Completed as part of this retro — see §7.)* |
| 5 | Technical | **Decide the capability-version reconciliation (2.3).** The context orchestrator uses the catalog's *current* `CapabilityVersion` and does not re-check it against the snapshot-recorded `ProviderCapabilityVersion`. Confirm whether a context-time floor re-check is wanted (AD-4/AD-10) or formally accept current behaviour. | Winston (Architect) | A recorded decision (re-check added, or behaviour formally accepted in the spine). |

---

## 6. Readiness Assessment

| Dimension | Status | Note |
| --- | --- | --- |
| **Testing & quality** | ✅ Strong | 1281 passing tests, 0W/0E, adversarial review per story. Coverage is unit/contract/component-level; **no live end-to-end integration tests yet** (deferred with the live bindings). |
| **Deployment** | ⚠️ Not deployed | AppHost is still an empty shell (`builder.Build().Run()`); no runnable topology. Expected per AD-16 deferral, but Epic 2 is not running anywhere. |
| **Stakeholder acceptance** | ⚠️ N/A in autonomous run | No live stakeholder sign-off was taken; acceptance is inferred from passing ACs + clean reviews. |
| **Technical health** | ✅ Strong | Clean, uniform, well-tested code; the deferred seams are intentional and fail-closed, not accidental debt. |
| **Unresolved blockers** | ✅ None blocking Epic 3 | The live-binding backlog and `AddParticipant` seam are tracked future work, not blockers for proposal-workflow construction. |

---

## 7. Significant Discoveries & Epic-Update Assessment

**Epic 3 plan does NOT require revision.** Nothing in Epic 2 invalidated an Epic 3 assumption — if anything, 2.4 over-prepared the confirmation/version-history shape, so Epic 3 is *better* positioned than planned. The one cross-epic discovery worth flagging is structural, not a re-plan trigger:

- **The deferred live-binding backlog is concentrating into Epic 4.** This is a *risk to surface early* (Action Item 2), not a reason to change Epic 3's scope.

**Documentation discovery (verified against code):** The architecture spine's **AD-4** enumerated snapshot floor is out of date relative to the shipped `AgentInteractionSnapshot` contract, which adds `ContentSafetyPolicyVersion`. This is a genuine, code-acknowledged doc-vs-code discrepancy and the architecture decision effectively grew during implementation. It has been corrected as part of this retro (Action Item 4). The full documentation audit and its discard rationale are recorded separately in **`evidence-v6/epic-2-doc-audit-2026-06-24.md`**.

---

## 8. Key Takeaways

1. **One disciplined step-pattern (orchestrator → single command → twin-policy) scaled across six stories** and is now the project's core reusable asset — write it down.
2. **Fail-closed by construction works** — the default DI graph is provably safe, and the only fail-*open* gap (2.5 stale projection) was caught by adversarial review.
3. **The recurring weak spot is record-keeping, not code** — Dev Agent Record drift recurred in every story and is the highest-value process fix.
4. **The bill for "deferred everything" comes due in Epic 4** — track the live-binding backlog now so integration risk doesn't surprise the team later.

---

*Generated autonomously by the BMAD retrospective workflow on 2026-06-24. Agent dialogue was synthesized rather than transcribed because this run took no live Project Lead input by design (#YOLO mode).*
