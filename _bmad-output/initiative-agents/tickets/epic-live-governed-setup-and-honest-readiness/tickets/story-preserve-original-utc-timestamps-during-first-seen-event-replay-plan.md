---
title: Preserve original UTC timestamps during first-seen event replay
type: bugfix
ticket: 17
created: '2026-12-19'
status: built
baseline_revision: '2962859a0d05ece97d3e62a332c87cb8e2323f96'
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-or-foreign-recovered-replay-records.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

A second first-seen event can replace either UTC offset while preserving the instant. That makes a legitimate retry fail recovered-state validation.

Store the exact first registration. Accept an independently restored duplicate unchanged. If a recorded event changes any of the six authenticated fields, either instant or either offset, throw `InvalidOperationException` with the message `Replay history conflicts with the original registration.` Preserve the full state JSON on conflict.

After recovery, a matching command must still produce a no-op with zero events regardless of verifier-local times. Changing only the target tenant on the same stream must produce exactly one `TrustedEnvelopeReplayRejected` with reason `ReplayConflict`. Preserve the original JSON through handling and rejection replay.

Keep the private system stream keyed by issuer and delivery nonce. Preserve command validation, the 604,800-second UTC interval and all event and snapshot schemas. Exclude normalization, snapshot repair, external calls and Live qualification. All existing holds remain in force.

</frozen-after-approval>

## Implementation Notes

The change fits one guard in `TrustedEnvelopeReplayState.Apply` and the existing `TrustedEnvelopeReplayTests` fixtures. Record equality already covers the authenticated fields and instants. Only recorded events require both offsets to match.

The new tests reproduced all three offset overwrites on the original fold. The exact duplicate and the other 37 controls passed. The fold now assigns only on first use and checks both offsets before accepting a duplicate. The command handler and schemas are unchanged.

The same test source passed all 41 focused cases and all 1,333 Domain cases with zero skips on the local branch (`2962859`+fix, committed as `47a3dc7`; `red.*`, `green.*`, `domain.xml`) and all 41 focused and 1,305 Domain cases with zero skips on PR #13 commit `0c088f6` (`pr/green.*`, `pr/domain.xml`, `pr-check.log`, branched from `959a842` prior to Story 5.16's 28 test patches `42dfc42`/`4de815d`). Source SHA-256 hashes match across both green runs (`TrustedEnvelopeReplayState.cs` `64d9835e...`, `TrustedEnvelopeReplayAggregate.cs` `343d0454...`, `TrustedEnvelopeReplayTests.cs` `cc08b841...`). The Debug/source builds had zero warnings and errors, with only the non-blocking `HXW011` source-preparation advisory for the missing local Platform release tag. The module has no AppHost, and this verification covers local replay only.

## Plan Change Log

## Review Triage Log
Quick review found no issues against R8, R10, R13 or the four invariants. No findings were deferred.

## Verification

- Follow the [Debug/source commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts. Keep the commands, revision, source hashes, preparation receipts, logs and XML under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-17-first-seen-replay`.
- On the baseline show the passing exact duplicate and the overwrites for +01:00 on first seen, −01:00 on retention and both together. After the fix verify the [replay matrix](story-preserve-original-utc-timestamps-during-first-seen-event-replay.md#verification) including one-tick shifts separately and together. Require nonempty `TrustedEnvelopeReplayTests` and full `Hexalith.Agents.Tests` reports with zero failures and skips.

## Code Review

### 2026-12-19

**Code review complete.** 0 `decision-needed`, 5 `patch`, 1 `defer`, 3 rejected.

Independent four-lens review (`blind-hunter`, `edge-case-hunter`, `verification-gap`, `intent-alignment`) of Story 5.17 (`959a842..0e2bf7b` / commit `0c088f6` / PR #13, unchanged on `HEAD` `2afb104`). Verification-gap returned zero gaps. No regression was introduced by the Story 5.17 offset guard; one pre-existing null-registration replay edge case was deferred by user decision, plus four test-coverage improvements and one plan-traceability note.

- [x] [Review][Patch] Medium — Missing reverse-direction offset conflict test (valid UTC event replayed over a corrupt non-UTC snapshot) to enforce the explicit "No snapshot repair" boundary and verify `Handle` still rejects with `InvalidRegistration` [test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:44-66]
- [x] [Review][Patch] Low — Duplicate replay test does not verify original `Registration` reference is retained without reassignment (`ShouldBeSameAs`) [test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:30-41]
- [x] [Review][Patch] Low — Offset-conflict tests omit sub-hour/opposite-sign offsets and skip JSON round-trip on the conflicting event in `AssertHistoryConflict` [test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:44-55, test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:255-264]
- [x] [Review][Patch] Low — Fact-change conflict cases are collapsed into one `[Fact]` loop and omit a case-only digest mutation (`'A'` vs `'a'`) [test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:69-89]
- [x] [Review][Patch] Low — Plan `Implementation Notes` omits evidence artifact provenance, PR #13 Domain count (`1,305` vs local `1,333`), and the `HXW011` source-preparation advisory [_bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-preserve-original-utc-timestamps-during-first-seen-event-replay-plan.md:39-55]
- [x] [Review][Defer] Medium — Missing null guard on `item.Registration` lets a null-registration `TrustedEnvelopeFirstSeen` event silently succeed on empty state [src/Hexalith.Agents/TrustedEnvelopeReplay/TrustedEnvelopeReplayState.cs:13-29] — deferred: Pre-existing empty-state null-registration replay edge case; keep Story 5.17 production code identical to merged PR #13 0c088f6 and define the malformed-event exception contract in a dedicated follow-up slice.

#### Acceptance evidence

- **R8, R10, R13 & C1, C3, C4, C5:** `TrustedEnvelopeReplayState.Apply(TrustedEnvelopeFirstSeen)` assigns `Registration` only when empty (`Registration is null`) and compares record equality plus both `FirstSeenAt.Offset` and `RetainUntil.Offset` on replay, throwing `InvalidOperationException("Replay history conflicts with the original registration.")` without mutating state. `TrustedEnvelopeReplayAggregate.Handle`, contracts, routing, and schemas are unchanged; all Live and dependency holds remain in force.
- **Retained Debug/source evidence verified** under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-17-first-seen-replay`:
  - Separate `run-with-temp bash` sessions (`invocations.txt`, `commands.sh`, `pr/commands.sh`) with distinct `$TMPDIR` workspaces (`/tmp/hexalith-job.SNHy82nK`, `/tmp/hexalith-job.AH31yPwl`, `/tmp/hexalith-job.sQKzsXFb`). All three source-preparation receipts report `status: prepared`, `exitCode: Success`, `mode: source`, `mappingHash: 8cbcf9a74dfa57634d00d142ca63bc487de285f5025bb9b591db271c45170978`, with only the non-blocking `HXW011` Platform-tag advisory.
  - **Baseline (`red.xml`):** revision `2962859a0d05ece97d3e62a332c87cb8e2323f96` (baseline `TrustedEnvelopeReplayState.cs` SHA-256 `7e503118...`, identical to `959a842`), 0 build warnings/errors; 41 total, 38 passed, 3 failed, 0 skipped — `ExactFirstSeenEventPreservesRestoredState` passed, and all three offset cases (`+01:00`, `-01:00`, both) failed on serialized offset overwrites.
  - **Local post-fix (`green.xml`, `domain.xml`):** local branch `2962859`+fix (committed as `47a3dc79bf50e732e6be9f21cf8efd512415cfa2`), 0 build warnings/errors; 41/41 focused and 1,333/1,333 Domain tests passed with 0 skips; source hashes (`TrustedEnvelopeReplayState.cs` `64d9835e...`, `TrustedEnvelopeReplayAggregate.cs` `343d0454...`, `TrustedEnvelopeReplayTests.cs` `cc08b841...`) match `0c088f6` and `HEAD` byte-for-byte.
  - **PR #13 post-fix (`pr/green.xml`, `pr/domain.xml`, `pr-check.log`):** exact revision `0c088f6543959efe39e2e896543e6f1b63cf4557` with identical source hashes, 0 build warnings/errors; 41/41 focused and 1,305/1,305 Domain tests passed with 0 skips (28 fewer than local `domain.xml` because `0c088f6` branched from `959a842`, before Story 5.16's 28 test patches `42dfc42`/`4de815d`); `pr-check.log` passed all 5 Release test suites and commit-validation logs report 0 problems.

#### Resolution

All 5 `patch` items applied on 2026-12-19 (4 test improvements in `TrustedEnvelopeReplayTests.cs` + 1 `Implementation Notes` provenance update in this plan); the 1 `decision-needed` item (pre-existing empty-state null `item.Registration` guard) was deferred to `_bmad-output/initiative-agents/deferred-work.md`. Production code (`TrustedEnvelopeReplayState.cs`, SHA-256 `64d9835e...`) remains identical to merged PR #13 `0c088f6`. Fresh Debug/source run retained under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-17-first-seen-replay/review-patch` built with 0 warnings/errors and passed **57/57** focused `TrustedEnvelopeReplayTests` and **1,349/1,349** full `Hexalith.Agents.Tests` with 0 skips (`TrustedEnvelopeReplayTests.cs` SHA-256 `9be66715...`). Local evidence only.

#### Rejected

- **False** (`R8`, `intent-alignment`) — `TrustedEnvelopeReplayAggregate` was not modified, Story 5.17 scopes verification to the pure fold (`Apply`/`Handle` + JSON snapshot restoration) matching Story 5.14 and `SecurityEventLogTests`, and `TrustedEnvelopeReplayState.Apply` preserves its EventStore replay signature.
- **False** (`R10`, `intent-alignment`) — Checking offset mismatches on any non-null `Registration` is required by Story 5.17's explicit "No snapshot repair" boundary, and keeping full field validation in `Handle` rather than empty-state `Apply` is intentional per Story 5.14/5.17 scope (null `item.Registration` is tracked separately above).
- **False** (`R11`, `intent-alignment`) — Omitting runtime/server wiring is mandated by C3/C5 holds, and retaining Debug/source evidence outside the repo under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-17-first-seen-replay` is required by Story 5.17's Verification section and independently verified intact.
