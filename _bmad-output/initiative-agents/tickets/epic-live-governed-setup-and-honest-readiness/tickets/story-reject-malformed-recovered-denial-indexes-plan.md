---
title: Reject malformed recovered denial indexes
type: bugfix
ticket: 13
created: '2026-12-17'
status: built
baseline_revision: '12bb978af67e799b5f593bac48b9a3db4885560c'
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-recovered-denial-records-in-their-original-tenant-and-day.md
  - CONTRIBUTING.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13

The private daily security log can append or acknowledge a retry against malformed recovered state because its scope scan examines values without checking index membership. An explicitly null index can also throw during handling.

Validate the entire recovered index before deciding whether to append, acknowledge an exact retry, or reject changed facts. A null index, an invalid embedded observation ID, or a key that differs ordinally from its embedded ID yields the existing `InvalidObservation` rejection. Handling and rejection replay preserve the serialized state and emit zero `SecurityEventRecorded` events. Existing tenant/day and null-entry checks still apply.

In the absence of prior state or with a valid same-scope index, a fresh observation emits one `SecurityEventRecorded` that replays under its own ID. An exact retry is a no-op. Changed facts for a recorded ID yield `ObservationConflict` and preserve the original.

AD-30's private fold, content-free fields, snapshot and event schemas, and routing define the local acceptance boundary. Story 5.4 Live qualification stays blocked and undated. The holds on 5.5 and 6.1 and the dependency availability and RQ-1 gates stay in force.

</frozen-after-approval>

## Implementation Notes

The change fits in the existing recovered-state check in `SecurityEventLogAggregate.Handle` and the focused Domain test class. The tests use JSON-restored dictionaries for each malformed case and reuse the existing rejection and multi-entry controls.

The Debug/source baseline built with zero warnings and errors. The focused run reported 10 expected failures and 27 passes with zero skips. Null indexes threw, the swapped-key retry returned `ObservationConflict`, and the other malformed cases bypassed rejection. The captured production hashes match the baseline revision.

The guard validates every recovered key and embedded ID before lookup, alongside the existing tenant/day and null-entry checks. The Debug/source rebuild reported zero warnings and errors. The focused class passed all 37 tests and the full Domain project passed all 1,128 tests, both with zero skips.

## Plan Change Log

## Review Triage Log

Quick review found one medium issue. The full-index scan called the ID validator for each entry, and the validator copied the digest part of each prefixed ID. The Platform recorder uses that prefix. The patch checks the digest with a span and keeps the existing lowercase ASCII hex and exact length rules.

The follow-up review found no remaining issues. The retained green build and both green test reports were regenerated with the span change.

## Verification

- Add the focused regressions first. Use the approved [ticket commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) with pinned source preparation in separate `run-with-temp bash` sessions for red and green. Inspect red XML for null-index, wrong valid ID, swapped keys, case-only mismatch, and malformed embedded ID failures on both a new observation and a retry.
- Apply the fold fix after confirming red. Require a passing focused class and a passing full Domain project with zero skips. Inspect state after handling and rejection replay, and verify first append, recovered multi-entry append, exact retry, and changed-facts conflict.
- Retain commands, canonical revision, source hashes, preparation receipts, logs, and xUnit reports in `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-13-recovered-denial-indexes/`.
