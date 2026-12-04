---
epic: "epic-tenant-agent-setup-and-governance"
---

# Retrospective - Epic 1: Tenant Agent Setup And Governance

- **Date:** 2026-06-26
- **Project:** agents (Hexalith Agents module)
- **Facilitator:** Amelia (Developer)
- **Mode:** Autonomous - Project Lead selected Epic 1; findings synthesized from sprint-status, story records, QA summaries, senior reviews, the PRD, architecture spine, UX artifacts, and project context. No live team prompts were taken.
- **Epic status:** Complete - 8 / 8 stories `done`
- **Previous retrospective:** None - this is the first epic in the plan.
- **Next epic:** Epic 2 - Safe Conversation Invocation And Automatic Replies
- **Participants (configured roster):** Amelia (Senior Software Engineer), Winston (System Architect), Murat (Master Test Architect), John (Product Manager), Paige (Technical Writer), Sally (UX Designer), Administrator (Project Lead)

---

## 1. Epic Summary

Epic 1 delivered the full setup and governance foundation for `hexa`: a buildable `Hexalith.Agents` module, governed provider catalog, durable Agent configuration, Party identity link, provider/model selection, response mode, approver policy, content-safety policy, and the first FrontComposer setup UI.

| Story | Step | Outcome |
| --- | --- | --- |
| 1.1 | Buildable module shell and public boundaries | `Hexalith.Agents` scaffold, `.slnx`, build guards, public contract boundary tests |
| 1.2 | Govern Provider Catalog entries | Pure `ProviderCatalog` aggregate, safe provider/model contracts, secret-free inspection |
| 1.3 | Configure and manage `hexa` lifecycle | Pure `Agent` aggregate, lifecycle/configuration/instructions gates, safe status view |
| 1.4 | Link `hexa` to a Party identity | Stable `PartyId` reference only, Parties adapter port, explicit replacement, readiness gate |
| 1.5 | Select provider and model | Provider readiness verdict, provider/model snapshot fields, replay-derived capability version |
| 1.6 | Configure response mode and approver policy | Automatic/Confirmation mode, approver policy sources, disclosure category, policy version |
| 1.7 | Configure content safety policy and activation gate | Active content-safety policy, final Epic 1 activation blocker, safe status booleans |
| 1.8 | Admin setup UI and readiness overview | FrontComposer Agents domain, overview/config/provider/approver surfaces, badges, localization, a11y tests |

### Delivery Metrics

- **Stories completed:** 8 / 8 (100%)
- **Final passing test footprint after Epic 1:** 592 passing tests: domain 262, contracts 81, server 93, UI 156.
- **Build quality:** every story closed with Release build at 0 warnings / 0 errors.
- **Production incidents:** 0. The module was not deployed; live runtime and topology were intentionally deferred.
- **Review outcomes:** every story approved. No critical issues remained.

---

## 2. Deep Story Analysis - Synthesized Patterns

### What Went Well

**The team built readiness incrementally without reshaping earlier work.** Each story appended one gate to the same `Agent` aggregate and status contract: base lifecycle, Party identity, provider/model, response mode, approver policy, then content safety. Existing enum ordinals were preserved, new fields were additive, and earlier activation tests were updated when a new gate correctly made an older "ready" fixture incomplete.

**Fail-closed verdicts became a repeatable safety pattern.** External readiness checks were fed into pure aggregate handlers through server-populated extensions: `party:linkValidation`, `provider:selectionValidation`, and `approver:policyValidation`. Reviews hardened those parsers to exact canonical enum names so numeric or aliased values fail closed to `Unknown`.

**Deferred seams were explicit rather than accidental.** Live command dispatch, ProviderCatalog reading, approver resolution, UI read gateways, and AppHost topology were deferred behind named placeholders. The placeholders return safe unavailable/not-authorized behavior or throw clear "not wired yet" errors. That let Epic 1 build a strong foundation without pretending integration was already live.

**Sensitive data boundaries held.** Agent instructions, content-safety policy text, provider configuration references, and Party PII stayed out of status views, rejections, accessible names, logs, and test IDs. The public contracts remained provider-SDK-free and secret-value-free.

**Story 1.8 turned the setup state into a usable operator surface.** The UI made the important distinction explicit: active lifecycle is not the same as callable readiness. Success is only used when the Agent is active and has no blockers.

### What Was Hard

**Story 1.8 was broad, and the risk was real.** It bundled navigation, overview, provider grid, configuration form, approver policy, badges, localization, and accessibility. The team compensated with one bUnit suite per acceptance criterion and a senior review that found a meaningful AD-12 issue.

**Unknown dependency state was easy to overstate.** The review fix in Story 1.8 changed approver-policy source rows from affirmative "Available" to neutral "not yet evaluated." That is the clearest Epic 1 lesson: when the live read path is deferred, the UI must not render uncertainty as readiness.

**Every new gate forced fixture churn.** Activation tests from earlier stories had to be revisited as Party, provider, response-mode, approver, and content-safety gates landed. That churn was expected and healthy, but it is a signal that readiness fixture helpers must be treated as shared infrastructure, not copied per test.

**Dev Agent Record drift started here.** Several senior reviews corrected stale test counts or incomplete File Lists. Later retrospectives show this became a repeated process failure, so Epic 1 is where the pattern first became visible.

### Breakthroughs Worth Repeating

- The `ProviderCatalog` replay-derived `CapabilityVersion` solved AD-4 snapshot needs without reshaping Story 1.2 events.
- The content-safety gate was stronger than a verdict gate: because it is pure Agent state, direct activation cannot bypass it by omitting or forging an external verdict.
- The FrontComposer setup surfaces used the existing display contracts instead of inventing UI-only DTOs, preserving AD-15 UI/API parity.

---

## 3. Previous-Retro Continuity

There is no previous epic retrospective to audit. This run fills the gap that later retrospectives noted: Epic 2 was originally treated as the first retro because Epic 1's retro remained `optional`.

That said, Epic 1 already had strong local continuity. Lessons from one story flowed directly into later stories: exact-name verdict parsing from Story 1.4, no live dependency reads in `AgentInspection`, activation blocker ordering, deferred seam naming, and safe status surfaces.

---

## 4. Next Epic Preview - Epic 2

Epic 2 depends on Epic 1's setup foundation to create governed Conversation-originated Agent calls and automatic replies. The prerequisites are mostly strong:

| Epic 2 needs | Epic 1 delivered | Readiness |
| --- | --- | --- |
| Configured `Agent` aggregate with stable versions | Agent state, configuration version, instructions version | Strong |
| Agent Party identity | stable `PartyId` reference and readiness blocker | Strong for Agent config; Conversation membership still separate |
| Provider/model readiness | ProviderCatalog, selection verdict, capability version | Strong for config; live provider adapter deferred |
| Response mode | Automatic/Confirmation modes and future-only config | Strong |
| Approver policy snapshot | policy sources, disclosure category, version | Strong for config; live resolver deferred |
| Content safety policy | active policy and activation gate | Strong for setup; enforcement engine deferred |
| Admin visibility | FrontComposer setup surfaces | Strong for setup; live read gateway deferred |

### Preparation Gaps for Epic 2

- The Conversation membership seam remains outside Epic 1. Before automatic posting can be live, Agents must prove or establish the Agent Party as a Conversation AI participant through a Conversations-owned boundary.
- The exact Conversation invocation affordance was still an open product/UX decision in the readiness report. Story 2.6 can normalize several entry points into one command, but the UI flow should not pretend the decision is closed.
- Live read/dispatch bindings were intentionally deferred. Epic 2 can keep using fail-closed placeholders for implementation, but any live scenario needs an explicit binding map.
- Content-safety configuration exists; generated-output enforcement belongs to Epic 2 and must not rely on configuration presence alone.

**Plan assessment:** Epic 2 does not need a scope rewrite. The foundation is sound, but the team must keep "configured" separate from "live and callable."

---

## 5. Action Items

| # | Category | Action | Owner | Success criteria |
| --- | --- | --- | --- | --- |
| 1 | Documentation | Record the static-vs-live readiness contract: which readiness facts come from durable Agent state, which require live dependency verdicts, and which UI states must render as "not evaluated" until live read models are bound. | Paige (Tech Writer) + Winston (Architect) | A referenced note exists and Story 2+ UI/read-model work uses it; no unknown dependency state is rendered as ready. |
| 2 | Architecture | Decide the module placement path for `Hexalith.Agents`: keep as workspace folder, promote to its own submodule/repository, or document the current folder layout as the V1 production layout. | Winston (Architect) | The decision is recorded before production binding work changes repository or release topology. |
| 3 | Technical | Create an Epic 2 seam map pairing every Epic 1 deferred setup seam (`IAgentCommandDispatcher`, `IProviderCatalogReader`, `IApproverPolicyResolver`, UI gateways, AppHost topology, and Conversations membership) with its live owner and fail-closed fallback. | Winston (Architect) + Amelia (Developer) | Each seam has an owning story or explicit deferral note before work depends on live invocation/posting behavior. |

---

## 6. Readiness Assessment

| Dimension | Status | Note |
| --- | --- | --- |
| Testing and quality | Strong | 592 passing tests, zero-warning Release builds, adversarial review per story, and broad contract/server/domain/UI coverage. |
| Deployment | Not deployed | AppHost and live topology remain deferred by design. |
| Stakeholder acceptance | Inferred | No live stakeholder sign-off was taken in this autonomous run; acceptance is inferred from done stories and review outcomes. |
| Technical health | Strong | The codebase is uniform: pure aggregates, additive contracts, fail-closed seams, and secret/PII-safe surfaces. |
| Unresolved blockers | Manageable | No blocker prevents Epic 2 construction. Live invocation/posting still depends on explicit live bindings and Conversation membership work. |

---

## 7. Significant Discoveries And Plan-Update Assessment

No significant discovery invalidates Epic 2. The main discoveries are operational:

- **Readiness has two layers.** Durable state can say which setup fields exist, but live callability still depends on fresh external verdicts. The UI and status contracts must keep those layers separate.
- **Deferred seams are now part of the architecture, not temporary clutter.** They are safe only while they remain explicit, tested, and mapped to live owners.
- **Record accuracy needs enforcement.** Epic 1 already shows stale File List/test-count drift, and later retrospectives confirm the pattern continued.

**Epic update required:** No.

---

## 8. Key Takeaways

1. Epic 1 succeeded because setup readiness was built as additive gates on a pure `Agent` aggregate, not as scattered UI or orchestration state.
2. The server-populated verdict-extension pattern is useful, but every verdict parser must be exact-name and fail-closed.
3. Unknown dependency state must stay visibly unknown; Story 1.8 proved how easy it is to accidentally render deferred data as available.
4. Epic 2 can proceed, but live invocation/posting must be treated as a separate binding concern, not as an implied result of completed setup.

---

*Generated autonomously by the BMAD retrospective workflow on 2026-06-26. Agent dialogue was synthesized rather than transcribed because this run took no live Project Lead input beyond selecting Epic 1.*
