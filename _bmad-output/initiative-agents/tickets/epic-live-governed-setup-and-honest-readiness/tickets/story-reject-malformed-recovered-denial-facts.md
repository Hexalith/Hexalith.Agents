---
id: 16
type: story
title: "Reject malformed recovered denial facts"
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
invariants: [C1, C3, C4, C5]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: [13]
refined: true
hitl: false
risk: medium
---

# Reject malformed recovered denial facts

## Description

The Agents Runtime Maintainer will extend Story 5.13’s index checks to the facts in every restored denial. A malformed record elsewhere in the daily log must prevent the log from acknowledging a valid retry or accepting another denial.

## Requirements

- **R8 — Bind the day.** IF any restored `ObservedAt` falls outside its recorded `UtcDay`, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Require UTC.** IF any restored `ObservedAt` is default or has a nonzero offset, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Check the reason.** IF any restored `ReasonCode` falls outside the command allowlist, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Check the digest.** IF any restored `UntrustedFieldsHmac` is not exactly 64 ASCII hexadecimal characters, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Require a version.** IF any restored `DigestKeyVersion` is null, empty or whitespace, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Resolve retries last.** IF any restored facts are invalid, THEN the fold shall return `InvalidObservation` before deciding an exact retry or conflict.
- **R13 — Refuse recording.** WHEN rejecting malformed restored facts, the fold shall emit zero `SecurityEventRecorded` events.
- **R13 — Preserve evidence.** WHEN handling the refusal or replaying its rejection, the fold shall preserve the serialized state.
- **R13 — Record once.** WHEN a valid command targets a new ID in a valid daily log, the fold shall emit one `SecurityEventRecorded`.
- **R13 — Preserve exact retries.** WHEN a valid command exactly retries an original in a valid log, the fold shall return a no-op.
- **R13 — Preserve conflicts.** IF a valid retry changes facts in a valid log, THEN the fold shall reject it as `ObservationConflict`.

## Invariants & Boundaries

- C1 — tenant scope. C3 — dependency availability. C4 — audit isolation. C5 — local evidence limits.
- Keep the private daily fold pure. Preserve incoming command rules, ordinal ID and tenant/day checks, schemas, routing and recorded-event replay, including Story 5.15’s null-index stop.
- Check stored field format only. No key lookup, HMAC recomputation, normalization, snapshot repair, migration or new disclosure. No external calls, Live evidence or change to qualification holds.

## Verification

Round-trip each snapshot through JSON. Keep keys, IDs, tenant and day valid. Vary one stored field at a time. Use the existing reason codes `invalid-tag`, `scope-mismatch`, `unknown-principal`, `stale-authority`, `replay-conflict` and `unavailable-owner`.

| Restored facts and command | Expected observable result |
| --- | --- |
| Default timestamp with all records and the command on `0001-01-01` (use a nondefault command time), nonzero offset on the same day, or UTC instant on a different day | Require the refusal below. Include an offset-only change representing the same instant as a valid retry. |
| Null, blank, unknown or case-changed reason. Null, empty or whitespace key version. Null, 63-character, 65-character or 64-character nonhex digest, including a nonhex final character | Require the same refusal for each defect. |
| Each defect alongside a valid original, before and after it in the index. Submit a new ID, an exact retry of the intact original and a valid changed-facts retry | Each returns only `SecurityEventRejected("InvalidObservation")`. Zero recorded events. Compare serialized state before handling, after handling and after rejection replay for exact equality. |
| The command names the malformed entry’s ID with otherwise valid facts | Same refusal, including the same-instant offset case. Neither a no-op nor `ObservationConflict` takes precedence. |
| Valid records covering all six command reasons, mixed-case hex digests and nonblank versions. First command against absent state, then append to a restored same-scope log | One recording per new ID. Replay adds only that original. Existing records remain intact. |
| Valid restored log, then exact retry or retry changing one allowed reason to another | No events on exact retry. Changed facts yield only `ObservationConflict`. Both preserve serialized state. |

Verify: Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) and the [Story 5.13 Debug/source commands](story-reject-malformed-recovered-denial-indexes.md#debugsource-commands) with evidence root `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-16-recovered-denial-facts`. Use separate `run-with-temp bash` sessions and fresh artifacts under `$TMPDIR`. First show the baseline accepts an append, acknowledges a retry or reports a conflict over malformed facts. After the fix require nonempty, passing `SecurityEventLogTests` and full `Hexalith.Agents.Tests` reports with zero skips. Retain revision, source hashes, commands, preparation receipt, logs and XML outside the temporary workspace.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13 and Notes
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md, Requirements and Debug/source commands
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- scope — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- build — CONTRIBUTING.md, Build and test

## Notes

- Risk is medium because a false acknowledgement could conceal malformed denial evidence.
- Decision: 2026-12-18 — Approved the local requirements and verification for a separate build after Story 5.13. No Live prerequisite or qualification change.
