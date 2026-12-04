---
epic: "epic-proposal-review-and-approval-workflow"
---

# Retrospective - Epic 3: Proposal Review And Approval Workflow

- **Date:** 2026-06-26
- **Project:** agents (Hexalith Agents module)
- **Facilitator:** Amelia (Developer)
- **Mode:** Autonomous (#YOLO) - Project Lead input synthesized from sprint-status, story records (3.1-3.7), QA summaries, the Epic 2 retrospective, the architecture spine, PRD, and Epic 4 follow-through evidence. No live user prompts were taken.
- **Epic status:** Complete - 7 / 7 stories `done`
- **Sprint-status note:** Story 3.7 is marked done under a misspelled key (`3-7-proposal-detail-version-histopstory-and-accessibility`); the story file itself uses `history`.
- **Previous retrospective:** Epic 2 (`../epic-safe-conversation-invocation-and-automatic-replies/epic-safe-conversation-invocation-and-automatic-replies-retrospective.md`)
- **Next epic:** Epic 4 - Operational Visibility, Audit, Integration, And Launch Readiness. Epic 4 is already complete, so this retro evaluates both planned readiness and actual follow-through.

---

## 1. Epic Summary

Epic 3 delivered the full confirmation-mode proposal workflow for `hexa`. Approvers can discover proposals, inspect detail/version history, edit, regenerate, approve exactly one version for posting, reject, abandon, or route expired proposals safely. The proposal lifecycle stayed on the existing `AgentInteraction` aggregate, preserving AD-2/AD-5: append-only versions, exact selected-version approval, terminal-state safety, deterministic retry behavior, and no direct Conversation stream writes.

| Story | Outcome |
| --- | --- |
| 3.1 | Confirmation-mode generation creates a pending Proposed Agent Reply outside the Conversation. |
| 3.2 | Proposal queue read contracts and UI surface, with fail-closed deferred gateway and no content disclosure. |
| 3.3 | Edit appends immutable edited versions with safe evidence and authorization gates. |
| 3.4 | Regeneration appends immutable regenerated versions and fixed edit/regenerate symmetry. |
| 3.5 | Approval freezes exactly one selected version and reuses deterministic posting identity. |
| 3.6 | Reject, abandon, and expire move proposals to terminal states that cannot later post. |
| 3.7 | Proposal detail, version history, keyboard/focus behavior, and live-region safety complete the approver workspace. |

### Delivery Metrics

- **Stories completed:** 7 / 7
- **Post-Epic-3 passing test baseline:** Contracts 297, UI 682, domain 651, Server 335 - about 1,965 total
- **Build quality:** Release build clean with 0 warnings / 0 errors at story close
- **Production incidents:** 0; the module is not deployed and still has deferred runtime/read-model seams
- **Review quality:** No Critical defects surfaced in the story review records; Medium findings were fixed before close

---

## 2. What Went Well

**The Epic 2 step-pattern scaled.** Epic 3 reused the orchestrator -> single trusted command -> pure aggregate handler -> twin policy pattern across create, edit, regenerate, approve/post, and terminal-state transitions. This kept side effects out of aggregates and made no-drift tests practical.

**The proposal lifecycle stayed append-only.** Generated, edited, and regenerated versions were preserved as immutable versions. Approval freezes one selected `VersionId`; terminal states preserve history and prevent later posting. Story 3.7 then rendered the full version history without treating proposals as Conversation Messages.

**Fail-closed behavior was consistent.** Deferred gateways and ports return `NotAuthorized`, `Unavailable`, or blocked states instead of partial success. Proposal queue/detail pages do not render ready bodies on denied, unavailable, stale, or not-found reads. Cross-tenant and unauthorized disclosure is avoided through empty lists, zero counts, safe error states, and content-free accessible names.

**Accessibility and UI contract discipline matured.** Story 3.7 closed the hosted-control responsibilities deferred by 3.3-3.6: focusable route heading, keyboard-selectable version history, compare-before-approve, Esc without commit, selected-version lock, terminal "start a new call" routing, and a live-region politeness matrix.

**QA automation found real coverage gaps and closed them.** Story 3.1 added full command-chain proposal lifecycle tests. Story 3.4 added failure/no-drift edge tests. Story 3.5 added approval lifecycle gap tests. Story 3.6 added terminal cross-action guards and UI presentation coverage. Story 3.7 added live-region, focus, compare, expiry, and version-selection tests.

---

## 3. What Was Hard

**The live read/runtime path stayed deferred by design.** Story 3.2 and 3.7 shipped stable read contracts and UI gateways, but no server projection, query handler, BFF/client binding, live `NeedsCurrentUserAction`, or audit-producing read authorization. This was intentional and fail-closed, but it meant Epic 3 produced a strong proposal surface over placeholder data seams.

**The retryability model was easy to get subtly wrong.** The review of Story 3.4 fixed edit/regenerate asymmetry so regenerated proposals remain editable. Story 3.7 still carried a known trap: after `ProposalEditFailed` or `ProposalRegenerationFailed`, coarse status can block editing even when proposal sub-state is retryable. The right design rule is to gate affordances on proposal sub-state (`Pending`, `Edited`, `Regenerated`), not coarse interaction status.

**Toolchain friction repeated.** Restore sometimes failed with no surfaced MSBuild errors. VSTest hit `SocketException (13)`, so story records repeatedly switched to built xUnit v3 executables. Serialized Release builds with `-m:1` remained reliable, but the workflow cost kept recurring.

**Record accuracy remained the process weak spot.** Epic 2 already committed to fixing stale Dev Agent Record counts and File List omissions. Epic 3 still had review corrections in 3.2 and 3.7, and similar drift appears in other story notes. The checklist did not eliminate the issue.

---

## 4. Previous Retro Follow-Through

Epic 2 committed five action items. Epic 3 evidence, plus the later Epic 4 status updates, shows mixed follow-through:

| Epic 2 Action | Epic 3 / Later Evidence | Status |
| --- | --- | --- |
| Automate Dev Agent Record accuracy | Checklist wording appeared in Epic 3 stories, but stale counts and File List omissions still recurred. Epic 4 later confirmed the same pattern. | Not effective; keep open and convert to a mechanical gate. |
| Track deferred live-binding backlog | Epic 3 kept the backlog visible as deferred read/projection/runtime seams; Epic 4 later delivered a stronger enumerated report. | Completed later by Epic 4. |
| Codify the step-pattern | Pattern was reused heavily in Epic 3, but still mostly lives in Dev Notes/story records rather than a standalone convention. | In progress. |
| Reconcile AD-4 snapshot fields | Already completed in the Epic 2 doc audit; Epic 3 relies on the reconciled snapshot. | Done. |
| Decide capability-version reconciliation | No Epic 3 evidence closed the decision. Epic 4 still lists it open. | Open. |

Continuity lesson: implementation patterns carried forward well when embedded in story templates. One-off process and architecture decisions did not close unless enforced by code, tests, or a tracked planning artifact.

---

## 5. Next Epic Preparation / Actual Follow-Through

Epic 4 was the planned next epic and is already complete. Epic 3 prepared Epic 4 well in these areas:

- Public proposal workflow contracts existed before Epic 4 API/client work.
- Proposal queue/detail UI had stable fail-closed gateways for Epic 4 to bind.
- Audit evidence view contracts existed for edit, regeneration, approval, and terminal states.
- AD-14 content confinement had broad tests before audit/status surfaces were added.

The important Epic 3 warning also proved true: live data remained absent. Epic 4 completed the public surface and conformance proof over deferred seams, but `Projections/`, live runtime owners, provider adapter, content-safety engine, Conversations `AddParticipant`, and AppHost topology remained future production-binding work.

No Epic 4 re-plan was required by Epic 3. The plan was directionally sound. The only structural adjustment is now post-roadmap: plan the live-binding work as its own production-readiness effort rather than treating it as leftover story cleanup.

---

## 6. Readiness Assessment

| Dimension | Status | Notes |
| --- | --- | --- |
| Testing and quality | Strong | Broad unit/contract/server/UI coverage, QA gap tests, Release 0 warnings / 0 errors. No live integration tier yet. |
| Deployment | Not deployed | Runtime owner, provider binding, projections, content-safety engine, AppHost topology, and Conversations membership seam remain deferred/fail-closed. |
| Stakeholder acceptance | Not captured in this autonomous run | Acceptance is inferred from completed ACs, clean builds, QA summaries, and reviews. |
| Technical health | Strong with explicit deferred seams | Proposal lifecycle is coherent and tested. Deferred seams are intentional, visible, and fail closed. |
| Unresolved blockers | Present but contained | Proposal expiry defaults, active notifications, live read projection, live posting membership seam, and capability-version reconciliation remain unresolved or deferred. |

---

## 7. Significant Discoveries

**No Epic 4 scope revision was required.** Epic 3 validated the planned proposal workflow and gave Epic 4 the contracts/UI surfaces it needed.

**A process discovery is significant:** Dev Agent Record accuracy cannot be fixed by adding a reminder to story tasks. It needs a mechanical pre-review gate that compares recorded counts and File List entries against actual test output and `git status --short`.

**A domain discovery should be recorded:** proposal action eligibility must be defined primarily by proposal sub-state, not by coarse `AgentInteractionStatus`. This avoids retryability traps after edit/regeneration failures.

**A production-readiness discovery is now explicit:** V1 is proposal-workflow complete and later contract-complete, but not live. The remaining work is binding deferred seams under governance decisions and adding live integration tests when each seam is bound.

---

## 8. Action Items

| # | Category | Action | Owner | Success Criteria |
| --- | --- | --- | --- | --- |
| 1 | Process | Replace the Dev Agent Record checklist with a mechanical pre-review gate that fails when recorded test counts or File List entries drift from actual test output and `git status --short`. | Amelia (Developer) | A story cannot enter review while counts or File List are stale. |
| 2 | Architecture / documentation | Publish a standalone proposal lifecycle convention covering orchestrator -> command -> twin-policy, proposal sub-state eligibility, terminal-state behavior, and hosted action-control boundaries. | Winston (Architect) + Paige (Tech Writer) | Future proposal/runtime stories reference one convention instead of copying per-story Dev Notes. |
| 3 | Technical | Close the edit-failed retryability trap: either update edit eligibility to follow proposal sub-state after recorded failures or document the accepted behavior with tests. | Amelia (Developer) + Winston (Architect) | Editing/regeneration/approval affordances and aggregate gates behave consistently after recorded edit/regeneration failures. |
| 4 | Product / governance | Decide and record proposal expiry and active-notification policy (OQ-3 and OQ-4), including what "in-product visibility only" means for launch readiness. | John (PM) + Winston (Architect) | Proposal expiry and notification behavior are explicit before live proposal operation is enabled. |
| 5 | Quality | When the live proposal read/projection seam binds, add integration tests for proposal queue/detail authorization, freshness, tenant non-disclosure, and content-safe rendering. | Murat (Test Architect) | The first live proposal projection binding ships with integration coverage for the same fail-closed guarantees proven by the deferred UI tests. |

---

## 9. Key Takeaways

1. Epic 3 successfully completed the full confirmation-mode proposal lifecycle without breaking the EventStore aggregate purity or content-safety boundaries.
2. The team is strongest when a pattern is embedded in code and tests; it is weakest when a process rule lives only as a checklist.
3. Deferred seams are acceptable only because they fail closed and are visible. Epic 3 kept that bargain.
4. The next real risk is not proposal workflow correctness; it is binding live runtime/read/projection/provider seams without weakening the proven fail-closed behavior.

---

*Generated autonomously by the BMAD retrospective workflow on 2026-06-26. Agent dialogue was synthesized from project artifacts rather than transcribed because this run took no live Project Lead input.*
