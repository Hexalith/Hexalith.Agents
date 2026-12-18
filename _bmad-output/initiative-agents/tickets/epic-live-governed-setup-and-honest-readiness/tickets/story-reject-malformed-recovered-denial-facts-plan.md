---
title: Reject malformed recovered denial facts
type: bugfix
ticket: 16
created: '2026-12-18'
status: built
baseline_revision: '83481190563d753b2902a1ca35aa293e755d25e8'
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
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13, C1, C3, C4, C5

A malformed denial anywhere in a restored daily log can go unnoticed when the log accepts another observation or acknowledges a retry. Validate every restored observation before deciding whether to append, acknowledge or report a conflict.

Reject a default timestamp, a nonzero offset or a timestamp outside the recorded UTC day. Require one of the six existing reasons, exactly 64 ASCII hexadecimal characters of either case in the digest and a nonblank key version. Any defect must yield only `SecurityEventRejected("InvalidObservation")`. Handling and rejection replay must leave the serialized evidence unchanged.

In a valid log, record each new ID once, acknowledge exact retries without events and reject changed facts as `ObservationConflict`. Preserve the existing command, ordinal ID, tenant and day rules, schemas, routing and recorded-event replay, including the null-index stop. Keep the fold pure and check format only. No key access, digest recomputation, normalization, repair, migration or additional disclosure. Local evidence leaves Live qualification and dependency holds unchanged.

</frozen-after-approval>

## Implementation Notes

The existing scan in `SecurityEventLogAggregate.Handle` can share the command's field checks before looking up a retry. The change fits in that aggregate and `SecurityEventLogTests`, which already supplies JSON restoration and state comparisons through rejection replay.

The new JSON recovery cases in `SecurityEventLogTests.cs` reproduced all 128 failures on the unchanged aggregate. The baseline accepted appends, acknowledged exact retries including a same-instant offset change, and reported conflicts over malformed facts. All 54 controls passed with zero skips.

In `SecurityEventLogAggregate.cs`, the command and restored records now share a check for UTC timestamps, reasons, key versions and ASCII hex digests. The scan compares dates against the validated UTC command date after the exact day and scope checks. This avoids formatting a date string for each restored entry. Replay is unchanged.

The Debug/source build had zero warnings and errors. All 182 focused and 1,300 Domain tests passed with zero skips. The evidence directories are `red.7hXLTe49` and `green.GhycEisf` under the verification root below.

## Plan Change Log

## Review Triage Log

Quick review found no issues. No patches or deferrals.

## Verification

- Follow the [Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) in separate `run-with-temp bash` sessions with fresh artifacts. Run the new tests against the baseline first and inspect the focused XML for an incorrect append, acknowledgement or conflict.
- Vary one field at a time in both index orders. Check new IDs, intact exact and changed retries, and valid commands for the malformed ID. Isolate the default timestamp on day 0001-01-01 and the same instant at a nonzero offset. Exercise all six valid reasons, mixed-case digests, first and subsequent recordings, replay, no-op and conflict.
- After the fix, require nonempty passing `SecurityEventLogTests` and full `Hexalith.Agents.Tests` reports with zero skips. Retain revision, hashes, commands, receipts, logs and XML under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-16-recovered-denial-facts`.
