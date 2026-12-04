---
type: migration
title: Hexalith.Agents BMad Method v6 to v7
status: done
created: 2026-12-04
---

# Hexalith.Agents BMad Method v6 to v7

**Approved 2026-12-04.** The user approved the plan, retaining the current repository and scope defaults, and separately authorized the verifier path updates for the moved external-dependency register. Approved story carry-over: 5.4, 5.11, and 6.1 remain in progress.

## Decisions and source inventory

- The user chose to carry work to v7 now. Keep 5.4, 5.11, and 6.1 `in-progress`, with their current owner gates and evidence intact. This is a structure migration, not acceptance or release qualification.
- Proposed defaults for approval: only the configured planning, implementation, and related artifacts below; one initiative, no separate store repository or workspace; keep all dated and numbered document variants; fold unstarted records into entries; preserve unnumbered past build specs as direct build inputs at their existing paths.
- Method 7.2.0 is installed. The old `epics.md` and `sprint-status.yaml`, dated document runs, numbered v6 build specs, and two `SPEC.md` bundles match migration 1. No active initiative or preview-layout ticket breakdown was found. There are no `stories.yaml` bundles or same-stem pre-release spec folders. Recheck migration 2 after verification.
- `_bmad-output/implementation-artifacts/`: 15,436 files in the verified backup.
- `_bmad-output/party-mode/`: 1 files in the verified backup.
- `_bmad-output/planning-artifacts/`: 333 files in the verified backup.
- `_bmad-output/specs/`: 8 files in the verified backup.
- `_bmad-output/story-automator/`: 7 files in the verified backup.
- Full pre-migration file inventory and file contents: `.v6-v7-migration-backup-20261204-2045/_bmad-output/` and `.v6-v7-migration-backup-20261204-2045/_bmad/`. The backup is ignored by Git and was verified against both source trees with `diff -qr`. Keep it out of all commits.
- The two v6 trackers agree on 60 story identifiers across 8 epics: 29 done, 3 in progress, and 28 backlog. The preparatory 5.9 record explicitly preserves the full story in backlog, so its local done status does not supersede the tracker.

## Document and evidence moves

Relative paths in this table are under `_bmad-output/`. Move tracked files with Git and keep document runs together, including hidden files and dated variants.

| Source | Destination and treatment |
| --- | --- |
| `planning-artifacts/briefs/brief-agents-2026-06-23/` | `initiative-agents/brief-agents-2026-06-23/`. Rename `brief.md` to `brief-agents-2026-06-23.md`. |
| `planning-artifacts/prds/prd-agents-2026-06-23/` | `initiative-agents/prd-agents-2026-06-23/`. Rename `prd.md` to `prd-agents-2026-06-23.md`. |
| `planning-artifacts/architecture/architecture-agents-2026-06-23-2/` | `initiative-agents/architecture-agents-2026-06-23-2/`. Rename `ARCHITECTURE-SPINE.md` to `architecture-agents-2026-06-23-2.md`. |
| `planning-artifacts/ux-designs/ux-agents-2026-06-23/` | `initiative-agents/ux-agents-2026-06-23/`. Add `ux-agents-2026-06-23.md` as a router. Keep `DESIGN.md`, `EXPERIENCE.md`, and mockups. |
| `planning-artifacts/research/technical-dapr-ai-agents-research-2026-06-23.md` | `initiative-agents/technical-dapr-ai-agents-research-2026-06-23/technical-dapr-ai-agents-research-2026-06-23.md`. Keep report basename. |
| `planning-artifacts/epics.md` | `initiative-agents/archive-v6/epics.md`. Keep exact bytes, including historical rules and supersession notes. |
| `implementation-artifacts/sprint-status.yaml` | `initiative-agents/archive-v6/sprint-status.yaml`. Keep exact bytes. Copy open or in-progress action items with owner and epic to initiative Notes. |
| `implementation-artifacts/epic-{5,6}-context.md` | `initiative-agents/archive-v6/epic-{5,6}-context.md`. Archive caches without regenerating them. |
| `planning-artifacts/{external-dependency-register,launch-readiness-register}.md` | `initiative-agents/{external-dependency-register,launch-readiness-register}.md`. Preserve as live registers, with path-only edits where needed. |
| `planning-artifacts/epic-5-superseded-2026-08-01.md` | `initiative-agents/epic-5-superseded-2026-08-01.md`. Keep the non-executable supersession record and link it from the initiative. |
| `specs/spec-agents/` | `initiative-agents/spec-agents/`. Move whole, rename SPEC.md to spec-agents.md. This is an initiative companion, not an extra epic. |
| `specs/spec-story-5-4-dependency-unblock/` | `initiative-agents/spec-story-5-4-dependency-unblock/`. Move the whole companion, rename SPEC.md to spec-story-5-4-dependency-unblock.md and link it from 5.4. |
| `implementation-artifacts/deferred-work.md` | `initiative-agents/deferred-work.md`. Retain full ledger and identifiers; no triage. |
| `implementation-artifacts/tests/test-summary.md` | `initiative-agents/test-summary.md`. Move only this roll-up; keep test archive paths fixed. |
| `implementation-artifacts/epic-{1,2,3,4}-retro-*.md` | `initiative-agents/tickets/epic-<matching-slug>/epic-<matching-slug>-retrospective.md`. Preserve contents, add epic metadata and evidenced verdict only, and link from epic Notes. |
| `planning-artifacts/implementation-readiness-report-2026-06-23.md` | `initiative-agents/implementation-readiness-report-2026-06-23/implementation-readiness-report-2026-06-23.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-01.md` | `initiative-agents/implementation-readiness-report-2026-08-01/implementation-readiness-report-2026-08-01.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-01.pre-rerun-2.md` | `initiative-agents/implementation-readiness-report-2026-08-01.pre-rerun-2/implementation-readiness-report-2026-08-01.pre-rerun-2.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-01.pre-rerun.md` | `initiative-agents/implementation-readiness-report-2026-08-01.pre-rerun/implementation-readiness-report-2026-08-01.pre-rerun.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-02.md` | `initiative-agents/implementation-readiness-report-2026-08-02/implementation-readiness-report-2026-08-02.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-02.pre-rerun.md` | `initiative-agents/implementation-readiness-report-2026-08-02.pre-rerun/implementation-readiness-report-2026-08-02.pre-rerun.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-03.md` | `initiative-agents/implementation-readiness-report-2026-08-03/implementation-readiness-report-2026-08-03.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-03.pre-rerun.md` | `initiative-agents/implementation-readiness-report-2026-08-03.pre-rerun/implementation-readiness-report-2026-08-03.pre-rerun.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-04.md` | `initiative-agents/implementation-readiness-report-2026-08-04/implementation-readiness-report-2026-08-04.md`. Keep its dated name and history. |
| `planning-artifacts/implementation-readiness-report-2026-08-04.previous.md` | `initiative-agents/implementation-readiness-report-2026-08-04.previous/implementation-readiness-report-2026-08-04.previous.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-06-23.md` | `initiative-agents/sprint-change-proposal-2026-06-23/sprint-change-proposal-2026-06-23.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-06-26-eventstore-security-aspire-host.md` | `initiative-agents/sprint-change-proposal-2026-06-26-eventstore-security-aspire-host/sprint-change-proposal-2026-06-26-eventstore-security-aspire-host.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-06-26-test-root.md` | `initiative-agents/sprint-change-proposal-2026-06-26-test-root/sprint-change-proposal-2026-06-26-test-root.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-06-26.md` | `initiative-agents/sprint-change-proposal-2026-06-26/sprint-change-proposal-2026-06-26.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-07-31.md` | `initiative-agents/sprint-change-proposal-2026-07-31/sprint-change-proposal-2026-07-31.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-01-readiness-rerun.md` | `initiative-agents/sprint-change-proposal-2026-08-01-readiness-rerun/sprint-change-proposal-2026-08-01-readiness-rerun.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-01.md` | `initiative-agents/sprint-change-proposal-2026-08-01/sprint-change-proposal-2026-08-01.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-02-readiness-remediation.md` | `initiative-agents/sprint-change-proposal-2026-08-02-readiness-remediation/sprint-change-proposal-2026-08-02-readiness-remediation.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-02.md` | `initiative-agents/sprint-change-proposal-2026-08-02/sprint-change-proposal-2026-08-02.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-03-readiness-rerun-follow-up.md` | `initiative-agents/sprint-change-proposal-2026-08-03-readiness-rerun-follow-up/sprint-change-proposal-2026-08-03-readiness-rerun-follow-up.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-03.md` | `initiative-agents/sprint-change-proposal-2026-08-03/sprint-change-proposal-2026-08-03.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-04-dev-agent-record-gate.md` | `initiative-agents/sprint-change-proposal-2026-08-04-dev-agent-record-gate/sprint-change-proposal-2026-08-04-dev-agent-record-gate.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-04-live-integration-tier.md` | `initiative-agents/sprint-change-proposal-2026-08-04-live-integration-tier/sprint-change-proposal-2026-08-04-live-integration-tier.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-08-04.md` | `initiative-agents/sprint-change-proposal-2026-08-04/sprint-change-proposal-2026-08-04.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-09-09-2.md` | `initiative-agents/sprint-change-proposal-2026-09-09-2/sprint-change-proposal-2026-09-09-2.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-09-09-3.md` | `initiative-agents/sprint-change-proposal-2026-09-09-3/sprint-change-proposal-2026-09-09-3.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-09-09-prd-validation-follow-through.md` | `initiative-agents/sprint-change-proposal-2026-09-09-prd-validation-follow-through/sprint-change-proposal-2026-09-09-prd-validation-follow-through.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-09-09.md` | `initiative-agents/sprint-change-proposal-2026-09-09/sprint-change-proposal-2026-09-09.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-09-16.md` | `initiative-agents/sprint-change-proposal-2026-09-16/sprint-change-proposal-2026-09-16.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-10-28-mvp-custody.md` | `initiative-agents/sprint-change-proposal-2026-10-28-mvp-custody/sprint-change-proposal-2026-10-28-mvp-custody.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-11-20.md` | `initiative-agents/sprint-change-proposal-2026-11-20/sprint-change-proposal-2026-11-20.md`. Keep its dated name and history. |
| `planning-artifacts/sprint-change-proposal-2026-11-22.md` | `initiative-agents/sprint-change-proposal-2026-11-22/sprint-change-proposal-2026-11-22.md`. Keep its dated name and history. |

Add missing `type`, `title`, and `created` to main documents, sourcing the date from the run or document. Keep all other planning files in the renamed initiative with their relative tree intact. Create `archive/` and `backlog/`, with `.gitkeep` where empty.

## Ticket tree and epic acceptance

Write the initiative envelope from the PRD, with numbered `R<n>` lines keyed back to each original FR and references to its companion documents. Use the current active FR Coverage Map for Epics 5–8, and the historical coverage listed under Epics 1–4 (historical only). Each epic gets its own requirement IDs and each story maps its source acceptance criteria to those IDs. Carry the approved custody amendment, explicit prerequisite links, and replacement authority into the relevant live tickets. Do not infer dependencies from order or turn an external seam into a completed internal ticket. Preserve 6.1 as ongoing while respecting the Epic 5 setup/readiness dependency and the separately approved Goal A scope. Do not turn RQ-1 or superseded Epic 5 into a ticket.

| Epic ID | v7 folder under `initiative-agents/tickets/` | Epic status | Proposed Done when |
| --- | --- | --- | --- |
| 1 | `epic-tenant-agent-setup-and-governance` | done | Tenant admins can configure and inspect lifecycle, Party linkage, provider/model, response mode, approver policy, and active safety policy under the historical acceptance set. |
| 2 | `epic-safe-conversation-invocation-and-automatic-replies` | done | An explicit in-Conversation call yields one governed automatic reply or the recorded authorized failure before unsafe effects under the historical acceptance set. |
| 3 | `epic-proposal-review-and-approval-workflow` | done | Approvers can discover, change, approve, reject, or expire proposals with versions preserved and only the selected approved version posted under the historical acceptance set. |
| 4 | `epic-operational-visibility-audit-integration-and-launch-readiness` | done | The historical API/UI parity, evidence inspection, launch controls, and module integration completion are evidenced without claiming live qualification. |
| 5 | `epic-live-governed-setup-and-honest-readiness` | in-progress | Authorized tenant setup is usable over live operations, with authoritative readiness and current provider state, trusted identity, fail-closed protection and host gates, and reproducible qualification evidence. |
| 6 | `epic-one-safe-automatic-conversation-response` | in-progress | The sole Conversation invocation action yields exactly one safe attributed automatic reply or a precise refusal, with deterministic recovery and authorized context, safety, cost, capacity, and posting gates before side effects. |
| 7 | `epic-complete-confirmation-and-approval` | backlog | The confirmation flow preserves every version and supports guarded discovery, editing, regeneration, approval and resolution; only the selected version posts exactly once, including recovery and expiry cases. |
| 8 | `epic-governance-operations-and-release-qualification` | backlog | Governance and release operators have protected retain/hold/export/delete/inspection operations and current bounded operational, accessibility and performance evidence. RQ-1 remains a separate release decision. |

### Story mapping

An entry retains its original numeric ID within its epic, its full v6 key, original acceptance clauses, and explicitly declared prerequisites. The target plan path in the table is relative to that epic’s `tickets/` directory. Earlier builds move unchanged to `initiative-agents/archive-v6/` and contribute criteria and history under `Prior builds`. For competing records use the highest numbered revision suffix, then latest Git change, preferring the canonical title in a tie. A missing build record gets a minimal plan only when the tracked status is past backlog. A known baseline is a recorded baseline revision or equivalent and must resolve as a commit in the owning repo. A result SHA or current HEAD is not a baseline.

| Epic.entry | v6 key | v7 status | v7 plan | v6 primary record / resolution |
| --- | --- | --- | --- | --- |
| 1.1 | `1-1-buildable-agents-module-shell-and-public-boundaries` | done | `story-buildable-agents-module-shell-and-public-boundaries-plan.md` | `1-1-buildable-agents-module-shell-and-public-boundaries.md` |
| 1.2 | `1-2-govern-provider-catalog-entries` | done | `story-govern-provider-catalog-entries-plan.md` | `1-2-govern-provider-catalog-entries.md` |
| 1.3 | `1-3-configure-and-manage-hexa-lifecycle` | done | `story-configure-and-manage-hexa-lifecycle-plan.md` | `1-3-configure-and-manage-hexa-lifecycle.md` |
| 1.4 | `1-4-link-hexa-to-a-party-identity` | done | `story-link-hexa-to-a-party-identity-plan.md` | `1-4-link-hexa-to-a-party-identity.md` |
| 1.5 | `1-5-select-provider-and-model-for-hexa` | done | `story-select-provider-and-model-for-hexa-plan.md` | `1-5-select-provider-and-model-for-hexa.md` |
| 1.6 | `1-6-configure-response-mode-and-approver-policy` | done | `story-configure-response-mode-and-approver-policy-plan.md` | `1-6-configure-response-mode-and-approver-policy.md` |
| 1.7 | `1-7-configure-content-safety-policy-and-activation-gate` | done | `story-configure-content-safety-policy-and-activation-gate-plan.md` | `1-7-configure-content-safety-policy-and-activation-gate.md` |
| 1.8 | `1-8-admin-setup-ui-and-readiness-overview` | done | `story-admin-setup-ui-and-readiness-overview-plan.md` | `1-8-admin-setup-ui-and-readiness-overview.md` |
| 2.1 | `2-1-request-hexa-from-a-source-conversation` | done | `story-request-hexa-from-a-source-conversation-plan.md` | `2-1-request-hexa-from-a-source-conversation.md` |
| 2.2 | `2-2-enforce-invocation-authorization-and-dependency-readiness` | done | `story-enforce-invocation-authorization-and-dependency-readiness-plan.md` | `2-2-enforce-invocation-authorization-and-dependency-readiness.md` |
| 2.3 | `2-3-build-conversation-context-with-safe-bounds` | done | `story-build-conversation-context-with-safe-bounds-plan.md` | `2-3-build-conversation-context-with-safe-bounds.md` |
| 2.4 | `2-4-generate-and-safety-check-agent-output` | done | `story-generate-and-safety-check-agent-output-plan.md` | `2-4-generate-and-safety-check-agent-output.md` |
| 2.5 | `2-5-post-automatic-responses-through-conversations` | done | `story-post-automatic-responses-through-conversations-plan.md` | `2-5-post-automatic-responses-through-conversations.md` |
| 2.6 | `2-6-conversation-invocation-ux-and-call-status-feedback` | done | `story-conversation-invocation-ux-and-call-status-feedback-plan.md` | `2-6-conversation-invocation-ux-and-call-status-feedback.md` |
| 3.1 | `3-1-create-proposed-agent-replies-in-confirmation-mode` | done | `story-create-proposed-agent-replies-in-confirmation-mode-plan.md` | `3-1-create-proposed-agent-replies-in-confirmation-mode.md` |
| 3.2 | `3-2-discover-pending-proposals-in-product` | done | `story-discover-pending-proposals-in-product-plan.md` | `3-2-discover-pending-proposals-in-product.md` |
| 3.3 | `3-3-edit-proposed-reply-versions` | done | `story-edit-proposed-reply-versions-plan.md` | `3-3-edit-proposed-reply-versions.md` |
| 3.4 | `3-4-regenerate-proposed-reply-versions` | done | `story-regenerate-proposed-reply-versions-plan.md` | `3-4-regenerate-proposed-reply-versions.md` |
| 3.5 | `3-5-approve-a-selected-version-and-post-it` | done | `story-approve-a-selected-version-and-post-it-plan.md` | `3-5-approve-a-selected-version-and-post-it.md` |
| 3.6 | `3-6-reject-abandon-and-expire-proposals` | done | `story-reject-abandon-and-expire-proposals-plan.md` | `3-6-reject-abandon-and-expire-proposals.md` |
| 3.7 | `3-7-proposal-detail-version-history-and-accessibility` | done | `story-proposal-detail-version-history-and-accessibility-plan.md` | `3-7-proposal-detail-version-history-and-accessibility.md` |
| 4.1 | `4-1-stable-api-and-client-contracts-for-agent-operations` | done | `story-stable-api-and-client-contracts-for-agent-operations-plan.md` | `4-1-stable-api-and-client-contracts-for-agent-operations.md` |
| 4.2 | `4-2-query-audit-evidence-safely` | done | `story-query-audit-evidence-safely-plan.md` | `4-2-query-audit-evidence-safely.md` |
| 4.3 | `4-3-expose-operational-status-and-admin-workflows` | done | `story-expose-operational-status-and-admin-workflows-plan.md` | `4-3-expose-operational-status-and-admin-workflows.md` |
| 4.4 | `4-4-define-and-enforce-launch-readiness-gates` | done | `story-define-and-enforce-launch-readiness-gates-plan.md` | `4-4-define-and-enforce-launch-readiness-gates.md` |
| 4.5 | `4-5-verify-end-to-end-governance-and-contract-conformance` | done | `story-verify-end-to-end-governance-and-contract-conformance-plan.md` | `4-5-verify-end-to-end-governance-and-contract-conformance.md` |
| 5.1 | `5-1-establish-build-package-boundary-and-basic-ci-gates` | done | `story-establish-build-package-boundary-and-basic-ci-gates-plan.md` | `spec-5-1-establish-build-package-boundary-and-basic-ci-gates.md` (+2 prior) |
| 5.2 | `5-2-configure-hexa-through-live-eventstore-operations` | done | `story-configure-hexa-through-live-eventstore-operations-plan.md` | `spec-5-2-configure-hexa-through-live-eventstore-operations-3.md` (+3 prior) |
| 5.3 | `5-3-govern-provider-models-and-pricing-through-live-operations` | done | `story-govern-provider-models-and-pricing-through-live-operations-plan.md` | `spec-5-3-govern-provider-models-and-pricing-through-live-operations-2.md` (+2 prior) |
| 5.4 | `5-4-prove-trusted-principal-tenant-party-and-approver-readiness` | in-progress | `story-prove-trusted-principal-tenant-party-and-approver-readiness-plan.md` | `spec-5-4-prove-trusted-principal-tenant-party-and-approver-readiness.md` (+18 prior) |
| 5.5 | `5-5-publish-authoritative-readiness-and-provider-state-contracts` | backlog | — | No build plan |
| 5.6 | `5-6-compose-agents-in-the-platform-owned-production-like-host` | backlog | — | No build plan |
| 5.7 | `5-7-activate-hexa-only-when-setup-gates-pass` | backlog | — | No build plan |
| 5.8 | `5-8-protect-sensitive-agent-content-at-the-eventstore-boundary` | backlog | — | No build plan |
| 5.9 | `5-9-reject-prohibited-cost-control-postures-at-readiness-recording` | backlog | — | Fold preparatory scope into the entry; archive `spec-5-9-reject-prohibited-cost-control-postures-at-readiness-recording.md` |
| 5.10 | `5-10-retire-prohibited-safety-and-caller-policy-inputs` | backlog | — | No build plan |
| 5.11 | `5-11-restore-reproducible-build-and-host-verification` | in-progress | `story-restore-reproducible-build-and-host-verification-plan.md` | `spec-5-11-restore-reproducible-build-and-host-verification.md` |
| 6.1 | `6-1-start-and-recover-an-automatic-interaction` | in-progress | `story-start-and-recover-an-automatic-interaction-plan.md` | `spec-6-1-start-and-recover-an-automatic-interaction.md` |
| 6.2 | `6-2-use-the-complete-authorized-conversation-or-block` | backlog | — | No build plan |
| 6.3 | `6-3-block-unsafe-prompt-context-or-output` | backlog | — | No build plan |
| 6.4 | `6-4-generate-within-hard-cost-reservations` | backlog | — | No build plan |
| 6.5 | `6-5-enforce-capacity-backpressure-and-tenant-fairness` | backlog | — | No build plan |
| 6.6 | `6-6-join-and-post-exactly-once-as-hexa` | backlog | — | No build plan |
| 6.7 | `6-7-call-hexa-and-follow-automatic-status-accessibly` | backlog | — | No build plan |
| 6.8 | `6-8-add-missing-fail-closed-runtime-contract-members` | backlog | — | No build plan |
| 7.1 | `7-1-create-and-discover-a-pending-proposal` | backlog | — | No build plan |
| 7.2 | `7-2-edit-an-immutable-proposal-version` | backlog | — | No build plan |
| 7.3 | `7-3-regenerate-under-fresh-gates` | backlog | — | No build plan |
| 7.4 | `7-4-approve-and-post-one-selected-version` | backlog | — | No build plan |
| 7.5 | `7-5-reject-or-abandon-a-proposal` | backlog | — | No build plan |
| 7.6 | `7-6-expire-a-proposal-deterministically` | backlog | — | No build plan |
| 7.7 | `7-7-restore-posting-failed-recovery-and-proposal-state-parity` | backlog | — | No build plan |
| 8.1 | `8-1-retain-sensitive-content-and-apply-legal-holds` | backlog | — | No build plan |
| 8.2 | `8-2-export-authorized-audit-content-securely` | backlog | — | No build plan |
| 8.3 | `8-3-delete-protected-content-and-purge-projections` | backlog | — | No build plan |
| 8.4 | `8-4-operate-safety-cost-and-governance-policies` | backlog | — | No build plan |
| 8.5 | `8-5-calculate-runtime-and-product-metrics-deterministically` | backlog | — | No build plan |
| 8.6 | `8-6-prove-accessible-localized-responsive-and-performant-ui` | backlog | — | No build plan |
| 8.7 | `8-7-inspect-launch-evidence-and-blockers` | backlog | — | No build plan |
| 8.8 | `8-8-inspect-audit-evidence-under-durable-compliance-governance` | backlog | — | No build plan |

Prior records to archive unchanged:

- 5.1: `spec-5-1-adopt-hexalith-builds-as-the-sole-package-version-authority.md`, `spec-5-1-correct-platform-hosting-boundary-and-quality-gates.md`.
- 5.2: `spec-5-2-configure-hexa-through-live-eventstore-operations-2.md`, `spec-5-2-configure-hexa-through-live-eventstore-operations.md`, `spec-5-2-enforce-complete-launch-readiness-before-callability.md`.
- 5.3: `spec-5-3-fix-review-readiness-gate.md`, `spec-5-3-govern-provider-models-and-pricing-through-live-operations.md`.
- 5.4: `spec-5-4-apply-365-day-lifecycle.md`, `spec-5-4-apply-pragmatic-mvp-custody-scope.md`, `spec-5-4-apply-retention-recommendation.md`, `spec-5-4-bind-caller-party-validation-to-current-human-authority.md`, `spec-5-4-complete-conversations-internal-catalog.md`, `spec-5-4-conversations-client-review-fix.md`, `spec-5-4-conversations-owner-implementation.md`, `spec-5-4-custody-registration-publication.md`, `spec-5-4-identity-completion-and-readiness-fixes.md`, `spec-5-4-owner-prerequisites.md`, `spec-5-4-parties-review-fixes.md`, `spec-5-4-platform-host-gates.md`, `spec-5-4-platform-signing-prerequisites.md`, `spec-5-4-prepare-owner-validation-deliveries.md`, `spec-5-4-read-only-reserved-manifest-original.md`, `spec-5-4-reconcile-owner-deliveries.md`, `spec-5-4-sdk-history-review-fixes.md`, `spec-5-4-update-eventstore-to-3-119-0.md`.

Initial baseline inventory: no explicit baseline field found for . Check the actual record for a trustworthy equivalent and disclose the remaining gaps in the verification report. The 5.9 preparation baseline will stay in its archived record, never in the full-story status.

### Evidence and files retained in place

- Retain `party-mode/` for the installed memory, and `story-automator/` as another module’s historical run record. Do not migrate TEA or BMAD Loop as part of this request.
- Retain the implementation `tests/` tree other than `test-summary.md`. Its retained harness projects, receipts, copies, and XML case inventories are addressed by exact repository paths from package policy and tooling tests. Do not move the compiled binaries, snapshots, or ignored test output into Git.
- Propose retaining `implementation-artifacts/4-5-governance-conformance-report.md` at its existing path as a historical fixture for the 5.9 verifier. Link it from the Epic 4 envelope. Other implementation evidence directories `lifecycle-review-2026-10-07/`, `owner-commitment-2026-10-07/`, `parties-continuation-review-2026-10-07/`, and `retention-review-2026-10-06/`, plus root `story-5-4-*` evidence, go under the Epic 5 folder as `evidence-v6/`, preserving the grouping. Move `epic-2-doc-audit-*` and `epic-4-doc-audit-*` to the matching epic’s evidence folder. Retain the archived ledger `deferred-work-archive.md` at its existing path if other unchanged archived reports point to it; otherwise place it beside the ledger as a historical companion. Other recognized deferred-work reports move into initiative `evidence-v6/`. Do not normalize frozen excerpts or captured test outputs.
- Keep these 57 loose implementation specs as direct build input. No new standalone backlog ticket, status change, deduplication, or history loss:
  - `spec-add-hexalith-builds-submodule.md`
  - `spec-add-hexalith-submodules.md`
  - `spec-codify-orchestrator-single-command-twin-policy.md`
  - `spec-deferred-nuget-publication-race.md`
  - `spec-deferred-operation-route-correlation-headers.md`
  - `spec-deferred-provider-write-correlation-echo.md`
  - `spec-deferred-provider-write-identity-precedence.md`
  - `spec-deferred-setup-empty-write-identity.md`
  - `spec-dev-agent-record-readiness-gate.md`
  - `spec-ext-provider-1-adapter-qualification.md`
  - `spec-five-deferred-admission-and-verification-items.md`
  - `spec-five-deferred-attempt-context-evidence-items.md`
  - `spec-five-deferred-build-verification-items.md`
  - `spec-five-deferred-ci-release-followups.md`
  - `spec-five-deferred-command-admission-and-replay-items.md`
  - `spec-five-deferred-context-budget-items.md`
  - `spec-five-deferred-context-readiness-checks.md`
  - `spec-five-deferred-contract-and-release-safety-items.md`
  - `spec-five-deferred-contract-and-setup-items.md`
  - `spec-five-deferred-conversation-timeline-checks.md`
  - `spec-five-deferred-evidence-reconciliation-items.md`
  - `spec-five-deferred-exact-context-measurement-checks.md`
  - `spec-five-deferred-generation-catalog-checks.md`
  - `spec-five-deferred-generation-context-checks.md`
  - `spec-five-deferred-governance-planning-items.md`
  - `spec-five-deferred-host-qualification-items.md`
  - `spec-five-deferred-identity-verification-items.md`
  - `spec-five-deferred-ingress-and-consumer-items.md`
  - `spec-five-deferred-interaction-intake-recovery-items.md`
  - `spec-five-deferred-lease-and-inspection-items.md`
  - `spec-five-deferred-owner-and-setup-verification-items.md`
  - `spec-five-deferred-package-integrity-items.md`
  - `spec-five-deferred-package-tooling-items.md`
  - `spec-five-deferred-planning-reconciliation-items.md`
  - `spec-five-deferred-platform-setup-integration-items.md`
  - `spec-five-deferred-projection-verification-items.md`
  - `spec-five-deferred-proposal-and-readiness-items.md`
  - `spec-five-deferred-provider-recovery-and-context-items.md`
  - `spec-five-deferred-provider-refusal-items.md`
  - `spec-five-deferred-published-setup-status-items.md`
  - `spec-five-deferred-readiness-verifier-items.md`
  - `spec-five-deferred-release-verification-items.md`
  - `spec-five-deferred-setup-boundary-items.md`
  - `spec-five-deferred-setup-ux-and-review-items.md`
  - `spec-five-deferred-state-and-dependency-items.md`
  - `spec-five-deferred-terminal-setup-items.md`
  - `spec-five-deferred-workflow-boundary-items.md`
  - `spec-five-deferred-workflow-hardening-items.md`
  - `spec-fix-all-test-failures.md`
  - `spec-fix-ci-package-mode-for-release.md`
  - `spec-implement-agents-ci-cd.md`
  - `spec-move-submodules-to-references.md`
  - `spec-resolve-original-draft-release.md`
  - `spec-setup-projection-polling.md`
  - `spec-sync-update-and-release-2026-11-15.md`
  - `spec-synchronize-second-2026-09-09-prd-downstream-planning.md`
  - `spec-trusted-nuget-publication-2026-11-15.md`
- Any other unmatched or ignored artifact stays at its backup-relative path; the inventory verification will list such files or disjoint path groups and report their reason. No path is deleted merely because the migration does not recognize it.

## Path consumers and configuration

- Set `[core].active_initiative = "initiative-agents"` in `_bmad/custom/config.user.toml`, preserving existing personal settings. Set `[modules.core-tools].design_system = "{project-root}/_bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md"` in `_bmad/custom/config.toml`. Leave `core.output_folder` and the installer-owned v6 folder keys in place. No stale PO customization file was found, so do not run the installer cleanup.
- Build a verified source-to-destination file map before moves. Rewrite live store references so root-relative, store-relative, and document-relative links still reach their original target; recompute relative paths across folder moves. Preserve link anchors and absolute paths to genuinely external inputs. Leave unchanged archives and intentionally fixed historical artifacts alone; list broken links already present before migration separately. Search config overrides and preflight for path collisions.
- **Active verification impact:** `eng/verify-story-5.4.ps1` line 14 and `eng/verify-story-6.1.ps1` line 15 read the external-dependency register from the old planning path unconditionally. Moving it breaks real runs of both scripts until their references are updated. The Story 5.4 tooling test creates a fixture at the old register path (line 97); align that fixture if the script changes. The Method migration does not edit these outside-store files. Recommended separate scope: authorize the register-path changes and the affected tooling fixture, and verify those paths together with the artifact move.
- The proposed retention of the old 4.5 report protects `eng/verify-story-5.9.ps1` line 155 and its fixture in `tests/tooling/story_59_verifier_test.py` lines 72 and 144. The tested implementation evidence paths stay stable for `eng/package-authority-exclusions.txt` lines 3–53, `test/Hexalith.Agents.Server.Tests/PackageVersionCentralizationTests.cs` lines 20–21, `scripts/deferred-dependency-case-inventories.json` lines 3, 862, 1721, 1980 and 2035, `tests/tooling/package_authority_exclusions_test.py` lines 11–12, and `tests/tooling/deferred_dependency_cohort_test.py` line 18.
- Other outside-store references to report: `AGENTS.md` lines 70, 81–82 need the new architecture, live ticket tree and register paths; `CONTRIBUTING.md` line 315 points to moved evidence, lines 274 and 357 point to retained fixtures, and line 343 is a submodule reference outside scope. `.bmad-loop/operator/5-1-correct-platform-hosting-boundary-and-quality-gates.json` lines 3 and 9 are a v6 operator record. `.agents/skills/bmad-loop-resolve/SKILL.md` line 36 is a legacy example, and the project-brief sample files at line 27 contain a generic legacy path. Confirm exact lines again at execution. Do not edit any of these in the Method migration.

## Execution and verification

- Recheck the approved plan, baseline Git state, and backup. On the existing local branch, use narrowly scoped conventional checkpoint and migration commits, first recording the migration plan against the current repository state. Preserve any intervening unrelated user changes. Separate history-preserving move commits from rewrites where necessary so `git log --follow` can recover the v6 file. Do not stage the backup, build outputs, CI/CD-owned files, or unrelated work. Do not push.
- Use the installed Method ticket reader to check status for `initiative-agents` and find each plan. Compare story and status counts, identify missing plans and baselines, and validate requirement references against the original coverage map. Test path-only changes in isolation when separately authorized.

| BMad checklist item | Result |
| --- | --- |
| Each source file maps to an initiative, backlog, archive, or documented unchanged location. | Passed. All 15,785 backed-up output files were accounted for, including 453 tracked moves and the specifically retained evidence. |
| Each migrated document run keeps its files and has its main file or router. Required root folders exist. | Passed. Document runs retain their copied files, matching main document or UX router, and the archive/backlog roots are present. |
| Every dated or numbered document version is retained. | Passed. The dated and numbered versions were retained under their own names. |
| The installed tickets status command succeeds and matches the archived tracker counts. | Passed. The active v7 repo store reports 8 epics and 60 stories: 29 done, 3 in progress, 28 backlog. No parsing or ticket-tree problems. |
| Every story resolves to one entry and the correct plan or intentionally no plan. No epic story leaf files. | Passed. All 60 find lookups resolve to the right entry. Exactly 32 existing plans join by ID. No epic story leaf files. |
| Plan types and statuses are mapped without upgrading readiness. Baselines and retrospective verdicts are evidence-backed. | Passed. All 32 plan statuses and build types are valid and all plans retain a resolvable recorded baseline. Four retrospectives carry their epic association without inventing a verdict. |
| Every epic and entry coverage ID resolves to its parent requirement; all FR-map coverage is represented. | Passed. The installed Method trace command is clean. All 34 initiative requirements are covered, with no dangling epic or story IDs. |
| No pre-release spec folder remains, and any pre-release capability or memlog fold is verified. Ordinary SPEC.md bundles are preserved as companion documents. | Not applicable for pre-release folds. No same-stem pre-release spec or stories.yaml existed. The two ordinary spec bundles were preserved as companion document runs. |
| All live references resolve to the original target after path rebasing. Pre-existing dead paths and unchanged historical evidence are separately reported. | Passed for the mapped live references. The 2,253 reference rewrite cases resolve to existing destinations. The local legacy-reference candidates are recorded separately and no new missing target was found in the move map. |
| Personal config selects the initiative and the configured output still resolves to this store. | Passed. Status without an explicit folder resolves initiative-agents from the ignored local override and the original output folder. |
| Every moved effective config path is updated via an override. | Passed. The effective design-system key now points to the retained UX DESIGN.md via the committed team override. Installer-owned v6 settings were not edited. |
| The store remains in the project Git repo; no files are tracked by a second repo. | Passed. No separate store or workspace repository was created and the tool reports the repo store. |
| The backup is complete and no migration commit contains it. | Passed. A complete copy was verified before movement, every backed-up output file was matched to its destination or unchanged source, and Git does not track the backup. |
| The plan records answers, every file disposition, the backup path, and the result of each verification item. | Passed. This plan records the answers, the source dispositions, backup, verification and follow-ups. A local file-move inventory records all 453 exact source-to-destination mappings. |


## Verified outcome

Method 7.2.0 now reads the repo store at _bmad-output/initiative-agents/ and selects it automatically in this checkout. Stories 5.4, 5.11, and 6.1 remain in progress. Story 5.9 remains backlog with its completed preparation preserved separately. There is no remaining v7 preview-layout migration to apply.

Each of the 453 tracked moves was checked with git log --follow against its pre-migration commit. Both original trackers, earlier build records and two context caches are in archive-v6/ unchanged. The retained Story 4.5 report, historical test evidence and legacy standalone build specs stay at their earlier paths. These are not a second live ticket board.

The active register path was updated in both approved verifiers and their affected fixture. The Story 5.4 verifier suite passed all 8 tests. The Story 6.1 Live-mode check read the moved register and returned its expected dependency refusal with 12 blockers and zero external calls; it establishes no live qualification.

Full tooling suite: 235 tests passed in 686.676 seconds (unittest discovery under tests/tooling), including the approved verifier fixture and seven isolated package consumers.


The ignored local artifacts directory artifacts/bmad-method-migration-20261204-2045/ contains the exact file-move inventory and the pre-existing unresolved-reference candidates, including external or historical paths that could not be resolved locally. The verified backup remains at .v6-v7-migration-backup-20261204-2045/. It is yours to remove after checking the new tree.

### Remaining references outside the BMad store

The approved Story 5.4 and 6.1 verifier references are already fixed. AGENTS.md lines 70 and 81–82, CONTRIBUTING.md line 315, and the historical BMAD Loop operator record still mention v6 paths. These files were outside the approved edits. Refresh the project context and any still-used outside-store references separately. The CONTRIBUTING.md and packaging checks that address retained test archives still use their original valid paths.

Use Sofia (bmad-agent-po) for the ticket board and slicing in place of the old sprint-planning, create-epics-and-stories, ticket, spec and correct-course flows. For implementation, bmad-build can use a v7 ticket reference directly. Review can use the migrated historical plans, and the retrospective workflow can use the epic directory. The bmad-project-context skill can update repository instructions in a separate pass.

No product source, CI/CD-owned configuration or Git submodule pointer changed. All migration commits are local. Nothing was pushed.
