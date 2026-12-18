---
title: Stop denial replay on an explicitly null index
type: bugfix
ticket: 15
created: '2026-12-18'
status: built
baseline_revision: 'becc71381975136624cea9e6b7560360f1018269'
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
  - _bmad-output/initiative-agents/deferred-work.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

Recovery can replay a recorded denial before the command handler inspects the restored daily log. If the snapshot explicitly sets `Observations` to null, replay dereferences it. Rebuilding the index would risk losing evidence or recording a denial twice.

Stop `SecurityEventRecorded` replay before mutation with an exact `InvalidOperationException` and a fixed, content-free message distinct from the existing history conflict. Preserve the serialized snapshot, including after rejection replay. Commands must still yield `InvalidObservation` without recording anything on a null index.

Omitted and empty indexes accept a first record. A valid same-scope index gains one entry per new ID, preserves the original on exact replay and throws on conflicting history. Exact command retries remain no-ops and changed retries return `ObservationConflict`.

Keep the daily fold pure. Preserve routing and schemas. Never repair a snapshot, skip an accepted event, synthesize a rejection or acknowledge failed recovery. Evidence stays local to the Domain project. Live execution and qualification remain on hold.

</frozen-after-approval>

## Implementation Notes

The change fits in `SecurityEventLogState.Apply(SecurityEventRecorded)` and `SecurityEventLogTests`. The existing command guard and rejection replay already cover the command path.

The baseline run `red.Ht1ua964` reproduced four null dereferences across two scopes, directly and after rejection. A fifth test showed that exact replay replaced the restored entry with an equal record. The other 43 focused cases passed with zero skips.

`SecurityEventLogState.cs` now checks for an unavailable index before lookup and adds only new IDs. A duplicate keeps the original instance. Changed facts retain the existing conflict diagnostic. `SecurityEventLogTests.cs` checks both fixed messages, state preservation and the omitted and empty index controls.

The pinned Debug/source run `green.s71rA25f` built with zero warnings or errors. The xUnit reports show all 48 focused and 1,166 Domain tests passed with zero skips. Source preparation succeeded with an advisory about the Platform revision lacking a local release tag. Neither run exercised Live dependencies.

## Plan Change Log

## Review Triage Log
Quick review found no issues. No patches or deferrals.

## Verification

Follow the [story verification matrix](story-stop-denial-replay-on-an-explicitly-null-index.md#verification) and [pinned source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh Debug artifacts.

1. Run the focused class with the new tests on the baseline. Inspect XML for the null dereference before any command and after rejection.
2. Rebuild with the fix. Require zero failures and skips for the focused class and full Domain project. Check the reports for distinct tenant/day fixtures, preserved state, first and subsequent appends, duplicates, conflicts and command retries.
3. Save commands, revision, source hashes, preparation receipt, logs and XML per run under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-15-null-index-replay`.

## Code Review

### 2026-12-18

**Code review complete.** 0 `decision-needed`, 1 `patch`, 0 `defer`, 3 rejected.

- [x] [Review][Patch] Updated the deferred finding to record the fix and local verification [_bmad-output/initiative-agents/deferred-work.md:1144]

Commit `fcfdbf9` meets the local recovery and state preservation criteria. The baseline report and source hashes confirm four null dereferences and one duplicate replacement. A fresh Debug/source run (`green.2cLg3wxJ`) passed all 48 focused and 1,166 Domain tests with zero skips. The edge-case reviewer returned an empty list. Direct inspection confirmed the null guard precedes mutation and conflicting replay preserves the original. All Live qualification holds remain unchanged.

#### Rejected

- **False** — The conflict test detects changed facts through serialized state. `TryAdd` preserves the existing entry and the duplicate test checks object identity.
- **Low** — The four reported parameter combinations map directly to two distinct fixtures in the verified source. Expanding the theory solely to print fixture fields would add unnecessary complexity.
- **False** — The story and plan already specify the evidence directory and baseline failures for this use of the Story 5.13 commands.
