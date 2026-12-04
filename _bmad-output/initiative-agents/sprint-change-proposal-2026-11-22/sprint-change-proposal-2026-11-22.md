---
type: "change-proposal"
title: "Sprint change proposal for November 22, 2026"
created: "2026-11-22"
---

# Sprint change proposal for November 22, 2026

**Decision.** Apply a direct correction to the existing Agents sprint. The November 20 scope decision already added Story 5.11. The November 22 planning run exposed a stale story count, conflicting handoffs for Stories 5.4 and 6.1, and a tracker refresh that shortened Story 5.9’s published key and discarded story annotations. This correction uses the existing acceptance criteria and the parent revision `412528ed47dfa9bd33453784e70aaedc6dc2214d`. [November scope decision](../sprint-change-proposal-2026-11-20/sprint-change-proposal-2026-11-20.md) · [Epic breakdown](../archive-v6/epics.md) · [Sprint tracker](../archive-v6/sprint-status.yaml)

## Changes applied

| Area | Previous guidance | Corrected guidance and reason |
| --- | --- | --- |
| Backlog and UX inventory | The breakdown still said 33 forward stories. The Epic 5 handoff ended at 5.10. | Epics 5–8 contain 34 stories, including build and host verification in 5.11. Epics 1–4 contain 26 historical stories. The UX inventory identifies 5.11 as engineering work without a new user surface. |
| Story 5.4 and dependent stories | The story result still said ready for development. Several consumer rows described accepted commitments as Uncommitted. | Story 5.4 is in progress. Parties, Conversations AI, Secrets and Host have committed. Each live use requires the applicable owner qualification. Backlog rows now describe the live evidence they lack. Stories 5.2 and 5.3 retain their recorded delivery outcomes and deferred work. |
| Story 6.1 | The result said backlog and the handoff described Workflow as unused and Dapr 1.18.7 as current. | The approved Goal A covers deterministic Level 2 intake and replay. Server references Dapr Workflow through explicit opt-in. Builds `fe68718b` supplies Dapr 1.19.1. Governed decision v2 is Open on the older tuple. Goal B migration, runtime approval and live restart evidence are outstanding. |
| Story 5.11 | The handoff cited CI at `2b21256` and a past failure to fetch ten pinned commits. | An empty-cache checkout fetched all 13 direct pins at `412528e`. Its hosted Release CI passed. Debug built cleanly and all 6,667 source-mode tests passed. The 37 Conversations adapter cases passed on an additional focused run. Pair the rehearsal receipt with CI from its exact source. [Source verification receipt](../../implementation-artifacts/tests/story-5-11-2026-11-22/source-verification.json) |
| Debug build instructions | Building the CLI locally produced a timestamped development identity. The pinned Builds check rejected it with `HXW009`. | The contributor procedure now installs the released module CLI selected by the committed Builds tag. Version 6.4.4 produced the source-mapping receipt for this checkout. [Build procedure](../../../CONTRIBUTING.md#build-and-test) |
| Tracker refresh | The generator treated the existing Story 5.9 key as an orphan, emitted a shortened replacement and discarded comments attached to status entries. | A refresh reuses the recorded key and annotations. A fresh tracker can identify the full key from the matching specification. The preparatory spec leaves full-story status at backlog. |

The PRD already defines dependency admission in FR-21 and release qualification in FR-28. The architecture assigns Workflow adoption and recovery to Story 6.1. The UX contract already distinguishes pending operations from authoritative results. These corrections align the story inventory, implementation handoffs and readiness register with those decisions. [PRD](../prd-agents-2026-06-23/prd-agents-2026-06-23.md) · [Architecture stack](../architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md#stack) · [UX inventory](../ux-agents-2026-06-23/EXPERIENCE.md#known-gaps)

## Execution and handoff

| Order | Responsible role | Next action and completion evidence |
| --- | --- | --- |
| 1 | Agents developer and CiCd release owner, Story 5.11 | The Agents developer recorded the exact-pin build and adapter results. CiCd supplies a supported nonpublishing rehearsal and a receipt naming the source SHA, Builds revision, command or run and outcome. The delivered release caller accepts a delivered SHA and can publish. [Story checklist](../tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-restore-reproducible-build-and-host-verification-plan.md) · [Hosted CI](https://github.com/Hexalith/Hexalith.Agents/actions/runs/44922636989) |
| 2 | Parties, Conversations and Platform maintainers, Story 5.4 | Parties and Host need qualifying verifiers with a passing path. Conversations needs the installed Live manifest. Platform owns the Secrets trust anchors and installed inputs plus the Host bindings. For any replacement contract, record owner acceptance of its immutable target and exact command, then run that command and attach its result before changing availability. [Recorded owner attempts](../../implementation-artifacts/tests/story-5-4-owner-qualification-2026-10-18/README.md) · [Authoritative contract register](../external-dependency-register.md) |
| 3 | Agents developer, Security and Builds Maintainer, Story 6.1 | Continue the approved deterministic recovery work alongside owner qualification. Security and Builds own the exact-tuple Workflow decision. Platform and the relevant dependency owners supply the live restart evidence. The approved Goal B deferral and operation-specific decisions still govern execution. [Story scope](../tickets/epic-one-safe-automatic-conversation-response/tickets/story-start-and-recover-an-automatic-interaction-plan.md) · [Epic 6 handoff](../archive-v6/epic-6-context.md) |

**Scope and timing.** This is a minor correction within the current sprint. Reverting completed stories would discard their review history. Reducing MVP scope would remove established identity and qualification requirements. The local corrections fit within one engineering day. The release date depends on the CiCd rehearsal and owner deliveries and has no new committed date.

**Completion checks.** All 60 stories appear once. The tracker reports 29 done, 3 in progress and 28 in backlog. Refreshing it preserves the 18 retrospective action items and the existing Story 5.9 key. Release gate RQ-1 remains **NOT READY**. Four of the twelve dependency records are Committed, eight are Uncommitted, and none is Available. All 18 minimum release gates still record insufficient evidence. [Launch decision](../launch-readiness-register.md#current-release-decision)
