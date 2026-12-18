---
title: Reject malformed recovered denial facts
type: bugfix
ticket: 16
created: '2026-12-18'
status: done
baseline_revision: '83481190563d753b2902a1ca35aa293e755d25e8'
route: oneshot
route_source: auto
risk: medium
review: thorough
review_source: pinned
lenses_ran: [quick, blind-hunter, edge-case-hunter, verification-gap, intent-alignment]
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

## Code Review

### 2026-12-19

**Code review complete.** 0 `decision-needed`, 4 `patch`, 0 `defer`, 1 rejected.

Independent thorough review of `8348119..90c2570` (same tree as merge `959a842`). Blind and verification reviewers identified test improvements. The intent reviewer found no divergence. The edge-case reviewer returned an empty list. Direct inspection found no production defect. Locations below refer to `90c2570`.

- [x] [Review][Patch] Medium — Cover a different month with the same day number. The next-day case alone would pass if the full date comparison became a day-of-month comparison. [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:276]
- [x] [Review][Patch] Medium — Exercise malformed incoming facts against absent and valid state, including the same-instant offset retry. The restored-record matrix alone cannot detect removal of the shared command guard. [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:266]
- [x] [Review][Patch] Low — Compare serialized state after successful append handling and before replay. Idempotent replay could hide an early insertion in the six valid cases. [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:321]
- [x] [Review][Patch] Low — Extend changed-reason conflicts to valid changes in timestamp, version and digest case to detect partial equality or normalization. [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:330]

#### Acceptance evidence

- R8 and R10 — The validated command binds tenant and invariant UTC day to the route. Each restored entry must match ordinal key, ID, tenant, day and full date. Both paths reject default or offset timestamps, unsupported reasons, blank versions and anything except 64 ASCII hex characters. The scan precedes lookup, including for same-instant retries. [src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs:18–65]
- R13 — JSON recovery covers 16 defects × four operations × both orders. The helper requires one typed `InvalidObservation` rejection, zero recordings and unchanged serialized state after handling and rejection replay. All six allowed reasons and mixed-case digests exercise first recording, append, exact no-op and changed-reason conflict. Existing tests cover replay including the explicit null-index stop. [test/Hexalith.Agents.Tests/SecurityEventLogTests.cs:13–151,256–332,380–405]
- C1, C3, C4 and C5 — The pure fold checks format only. Routing, contracts, recorded replay and disclosure are unchanged. No key access, recomputation, external execution or repair. All Live and dependency holds remain in force, including blocked undated 5.4, gated 5.5, held Live 6.1 and RQ-1 NOT READY.
- Checked source hashes, preparation receipts and XML in the retained red and green directories. The baseline had 32 appends, 34 acknowledgements (including both offset orders) and 62 conflicts instead of refusals. All 54 controls passed. Fresh Debug/source run `review.PiHrOxmb` reproduced the green results with 182 focused and 1,300 Domain passes, zero skips, warnings or errors.

#### Resolution

All four test patches applied and reviewed in `42dfc42` on 2026-12-19. No open findings. The recovery matrix adds eight wrong-month cases. Each of the 17 incoming cases covers first recording, append and retry. Three more cases isolate valid time, version and digest-case conflicts. All six valid paths now compare state before replay. Production code remains identical to `90c2570`.

Debug/source run `patch.OMt6vqul` passed 210 focused and 1,328 Domain tests with zero skips, warnings or errors. Verified hashes and XML include every previous focused case and all 28 additions. Source preparation succeeded with the existing advisory about the missing local Platform release tag. Local evidence only.

#### Rejected

- **False** — The story and plan already override Story 5.13’s example evidence directory and describe the expected malformed-fact failures.
