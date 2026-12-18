---
title: Reject malformed or foreign recovered replay records
type: bugfix
ticket: 14
created: '2026-12-18'
status: built
baseline_revision: 'b4cb992914afb46e68779b53f44dcf497238bafb'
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

**Traces:** R8, R10, R13

The private replay fold trusts recovered facts before it decides whether to acknowledge an exact replay or report a conflict. That can hide corrupted retention bounds or misclassify a registration from a different stream.

Reject a recovered registration as `InvalidRegistration` if its issuer or nonce differs ordinally from the command, if its target tenant, logical command ID or signing-key version is blank, or if its digest fails the existing 64-character ASCII hex rule. Reject default timestamps, nonzero offsets and any retention interval other than 604,800 seconds before considering either replay outcome. Rejections emit no `TrustedEnvelopeFirstSeen` and leave serialized state unchanged through handling and rejection replay.

A valid first command against absent or empty state emits one first-seen event that restores the original command. A valid recovered match acknowledges an exact replay without events and retains its original timestamps regardless of later verifier-local values. Changing the authenticated tenant, logical command ID, key version or digest against a valid registration still yields `ReplayConflict`.

Keep the AD-30 fold pure, content-free and private to the reserved `system` issuer/nonce stream. Preserve routing, event and snapshot schemas. Local evidence leaves Live qualification for 5.4 blocked and undated, 5.5 and 6.1 on hold, and the advanced-custody withdrawal, FR-34, dependency and RQ-1 gates unchanged.

</frozen-after-approval>

## Implementation Notes

The fix fits the existing guards in `TrustedEnvelopeReplayAggregate.Handle` and the focused Domain test class. Share field and retention checks across first use and recovery while keeping later verifier-local times outside replay comparison.

The baseline with expanded `TrustedEnvelopeReplayTests` passed 11 controls and failed 22 regressions. Six exact retries bypassed rejection and 16 cases returned `ReplayConflict`. The updated fold binds issuer and nonce to the validated command before comparing the four remaining fields. It validates stored times on recovery and incoming times only on first registration.

The Debug/source build had zero warnings or errors. All 33 focused cases and all 1,152 Domain tests passed with zero skips. The verified/ evidence directory pairs the baseline and fixed runs with identical test source hashes after overlapping edits were reconciled.

After review, the expanded suite reproduced 24 failures on the baseline, including six missed rejections and 18 misclassified conflicts. All 36 focused cases and all 1,155 Domain tests passed on the fixed fold with zero skips, warnings or errors. The final reports under `fold-verification/final/` and `verified/final/` cover the same source hashes.

## Plan Change Log

## Review Triage Log

Quick review found no issues against R8, R10 or R13.

Thorough review found six test gaps across five topics. All were addressed in `TrustedEnvelopeReplayTests`. The edge-case and intent reviews found no discrepancy at the local fold boundary.

- Low. Changed-field retries now also cover default verifier times, which must leave conflict classification intact.
- Low. Malformed incoming fields now exercise the shared validation on empty and recovered state.
- Low. The digest cases now cover 65 characters, a Unicode digit and valid uppercase hex.
- Low. First-use replay now compares serialized registrations because equal instants can have different offsets.
- Low. Wrong tenant, domain and aggregate ID now exercise routing against valid recovered state.
- Low. The independent verification review also identified the digest boundary gap. The added negative cases assert the rejection reason and unchanged state.

## Verification

- Follow the [story commands](story-reject-malformed-or-foreign-recovered-replay-records.md#debugsource-commands) using pinned Debug/source preparation in fresh `run-with-temp bash` sessions. Run `TrustedEnvelopeReplayTests` first against the baseline. Inspect failures for foreign keys, malformed fields and invalid times on matching and changed retries.
- Repeat after the fix. Require zero failures and skips in the focused class and full Domain project. Verify JSON round trips, exact rejection reasons, event counts and state after handling and rejection replay.
- Keep commands, revision, source hashes, receipts, logs and xUnit reports in `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-14-recovered-replay-records/`.
