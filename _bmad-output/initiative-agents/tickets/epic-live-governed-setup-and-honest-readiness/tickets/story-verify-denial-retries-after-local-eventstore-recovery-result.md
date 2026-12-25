---
title: Verify denial retries after local EventStore recovery
type: chore
ticket: 23
created: '2026-12-25'
status: built
baseline_revision: 'fdf88a7e954f5c0c9c02762b76bf41bc22623a3c'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/spec-story-5-4-dependency-unblock/spec-story-5-4-dependency-unblock.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-replayed-denials-in-one-tenant-and-utc-day.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-stop-replay-of-a-denial-id-stored-under-another-key.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

Prove that a lost acknowledgement cannot cause a second denial recording or hide inconsistent history. Follow the [refined verification matrix](story-verify-denial-retries-after-local-eventstore-recovery.md#verification) through the real in-process EventStore processor.

## Boundaries & Constraints

**Always:** C1 tenant and UTC day, C3 exact-target availability, C4 audit isolation, C5 synthetic local evidence only. Preserve [Story 5.22 precedence](story-stop-replay-of-a-denial-id-stored-under-another-key.md#requirements) and [all qualification holds and withdrawals](../../../advanced-custody-withdrawal-2026-12-08.md).

**Never:** Change production, contracts, routing or dependencies. No snapshot repair, persistence, services, Platform work, Live, Full, Phase 0 or owner qualification. Report discrepancies with the case. Keep RQ-1 NOT READY.

## I/O & Edge-Case Matrix

Use tenant-a and system. A and B have different allowed reasons and prefixed and bare forms of the same digest. Valid histories at sequence 2 are A1+B2, snapshot A+B2 and snapshot AB alone.

| ID | Input | Required processor outcome |
|---|---|---|
| R13, C4 | Independently retry A and B on each valid history | WHEN facts match, the result shall be a no-op with zero events. |
| R13, C4 | Change only the reason of either retry to another valid value | WHEN the reason changes, the only event shall be SecurityEventRejected("ObservationConflict"). |
| R13, C4 | Append a distinct C on each valid history | WHEN C is new, the only event shall be SecurityEventRecorded with C unchanged. |
| R13, C4 | Include that recording as sequence 3 in a fresh recovery | WHEN C retries, the result shall be a zero-event no-op. |
| R8, C1 | Keep snapshot A and stream fixed. Change B’s tenant alone or UTC day and matching timestamp | IF A retries, recovery shall stop with `Security observation daily scope is invalid.` |
| R10, C1 | Snapshot A and B under unused K for B. Supply B3 unchanged or with another valid reason | IF A retries, recovery shall stop with `Security observation ID is stored under another key.` |
| R10, C4 | Same misindexed snapshot without a tail | WHEN A retries independently, the only event shall be SecurityEventRejected("InvalidObservation"). |
| R13, C3, C5 | Every local call | WHEN processing returns or stops, snapshot JSON and event bytes shall remain identical. |

</frozen-after-approval>

## Code Map

- `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — reuse Original, MatchingObservation, RestoreMisplaced and Envelope with serialized command bytes.
- `src/Hexalith.Agents/SecurityEventLog/` — keep the daily aggregate and state unchanged.
- `references/Hexalith.EventStore/src/Hexalith.EventStore.Client/Aggregates/EventStoreAggregate.cs` — ProcessAsync recovers before dispatch. Supply fresh DomainServiceCurrentState with JsonElement snapshots, ordered EventEnvelope JSON bytes and matching sequence numbers.

## Tasks & Acceptance

- [x] `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — retain a passing baseline before edits. Cover both routes, all valid histories and C recovery.
- [x] `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — cover the corrupt histories independently. Verify every matrix row in focused and complete Domain reports.

**Acceptance criteria**

- R8, R10 — WHEN recovery stops, the underlying exception shall be exactly InvalidOperationException with the specified message. Never accept a result or resume.
- R13 — WHEN processing returns, independent replay of the serialized history and returned events into a fresh copy shall preserve the exact keys, count and every field, including B under K on rejection.

## Implementation Notes

The pre-edit baseline passed all 434 focused cases in `baseline.orceZmsp`. The expanded run in `expanded.00YqeCeN` passed 474 focused and 1,722 Domain cases. Both Debug builds had zero warnings and errors. Source preparation reported HXW011 for the missing local Platform release tag. All 13 direct pins matched. Production and contract hashes stayed identical.

The XML audit counted repeated display names and matched all 434 prior cases plus 40 new cases in both reports. It verified 24 A/B retries, six C append and retry pairs, four partition stops, four misplaced-ID stops and two snapshot-only rejections. No failures, skips, unrun cases or runner errors. Only the Domain test file changed in code.

## Plan Change Log

## Review Triage Log

The independent quick review found no issues. It confirmed the processor cases and evidence cover R8, R10 and R13 while preserving C1, C3, C4 and C5. High, medium, low, false and maybe-false counts were all zero. No patches or deferrals.

Ready for Product Owner acceptance of local recovery coverage only. The advanced-custody withdrawal, Live and owner qualification holds, dependency availability and RQ-1 decision remain unchanged.

## Design Notes

Share input preservation checks across the matrix. Keep expected observations separate from deserialized values. Compare serialized facts to include the UTC offset.

## Verification

Run the [Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) using [source_dotnet](../../../../../CONTRIBUTING.md#build-and-test) in separate `run-with-temp bash` sessions with fresh artifacts under `$TMPDIR`.

1. Run SecurityEventLogTests before edits (baseline) and after edits (expanded). Confirm all prior cases remain and every new case ran.
2. Run `source_dotnet test --project test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj` with the linked flags in the expanded session. Require nonempty passing XML with zero failures, skips, unrun cases or runner errors.
3. Save commands, revisions, dependency pins, hashes, preparation receipts, logs, exits and XML in fresh directories under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-23-denial-recovery`.

From the module root, set `root="${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-23-denial-recovery"`. Run `run-with-temp bash "$root/run.h8HJzfMK/verify.sh" baseline` at the recorded baseline. Apply `expanded.00YqeCeN/expanded.patch` from the evidence root and run the same command with `expanded`. The comparison script and its output are in `run.h8HJzfMK/audit.py` and `run.h8HJzfMK/audit.txt`. Pass the baseline and expanded directories in order.
