---
title: "Verify trusted envelope retries on local EventStore recovery"
ticket: 24
status: built
interactive: true
review: "medium"
baseline_revision: "7f66b63d66d3072c2c6bda6012a96a145d96b63a"
---

# Verify trusted envelope retries on local EventStore recovery

## Summary

Added 43 in-process EventStore processor recovery tests in [TrustedEnvelopeReplayTests.cs](../../../../../test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs) exercising `TrustedEnvelopeReplayAggregate.ProcessAsync` across empty streams, event-only recovery, snapshot-only recovery, snapshot-plus-duplicate recovery, foreign/invalid snapshots, missing registrations, malformed first events, and contradictory history. Production code, contracts, schemas, routing, dependencies, and all fail-closed guards remain unchanged (`RQ-R0`/`RQ-R1` remain NOT READY under [scope-amendment-2026-12-26-staged-v1-claim-check.md](../../../scope-amendment-2026-12-26-staged-v1-claim-check.md)).

## Verification & AC Proof

Evidence root: `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-24-trusted-envelope-recovery` (`run.652JeMQq`, `baseline.mPhVf8oA`, `expanded.DdYEj9ry`).

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| R13 — First delivery | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:87` | `ProcessorRegistersFirstUseOnEmptyStreamAsync` via `run-with-temp bash ".../run.652JeMQq/verify.sh" expanded` | PASS (1 case): emitted 1 `TrustedEnvelopeFirstSeen`; round-tripped replay restored all fields of A and both `+00:00` UTC offsets. |
| R13 — Lost acknowledgement | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:107` | `ProcessorAcknowledgesMatchingRetryAcrossRecoveryHistoriesAsync` (3 histories × 4 timestamp variants) | PASS (12 cases): returned zero-event `IsNoOp` across `events-only`, `snapshot-only`, and `snapshot-plus-duplicate` for unchanged, `+1h`, default, and `+01:00` retries; original retention stayed fixed. |
| R8 — Nonce reuse | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:142` | `ProcessorRejectsChangedDeliveryAcrossRecoveryHistoriesAsync` (3 histories × 4 valid field mutations) | PASS (12 cases): returned only `TrustedEnvelopeReplayRejected("ReplayConflict")` verified after JSON round-trip; original registration JSON and offsets stayed unchanged. |
| R8 — Foreign registration | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:167` | `ProcessorRejectsInvalidOrForeignSnapshotAloneAsync` (`issuer-case`, `nonce-case` × matching and `tenant-b` retry) | PASS (4 cases): returned only `TrustedEnvelopeReplayRejected("InvalidRegistration")` verified after JSON round-trip; corrupt snapshot JSON stayed unchanged. |
| R10 — Invalid snapshot | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:167` | `ProcessorRejectsInvalidOrForeignSnapshotAloneAsync` (`short-digest`, `short-retention` × matching and `tenant-b` retry) | PASS (4 cases): returned only `TrustedEnvelopeReplayRejected("InvalidRegistration")` before comparing retry facts; corrupt snapshot JSON stayed unchanged. |
| R10 — Missing registration | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:194` | `ProcessorStopsOnMissingFirstSeenRegistrationAsync` (seq 1 and post-snapshot × `{}`, `{"Registration":null}`) | PASS (4 cases): accepted no `DomainResult`; stopped with underlying `InvalidOperationException("First-seen replay event registration is missing.")`. |
| R10 — Malformed first event | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:211` | `ProcessorStopsOnMalformedFirstSeenEventAtSequenceOneAsync` | PASS (1 case): accepted no `DomainResult`; stopped with underlying `InvalidOperationException("First-seen replay event registration is malformed.")`. |
| R10 — Contradictory history | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:231` | `ProcessorStopsOnConflictingFirstSeenEventAfterSnapshotAsync` (`tenant`, `short-digest`, `both-times-tick`, `first-offset`, `retention-offset`) | PASS (5 cases): accepted no `DomainResult`; stopped with underlying `InvalidOperationException("Replay history conflicts with the original registration.")`. |
| R13 — Original evidence | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:107`, `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:142`, `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:837` | `snapshot-plus-duplicate` cases in `ProcessorAcknowledgesMatchingRetryAcrossRecoveryHistoriesAsync` and `ProcessorRejectsChangedDeliveryAcrossRecoveryHistoriesAsync` | PASS (8 duplicate-history cases): synthetic exact duplicate at seq 2 preserved original registration JSON and UTC offsets unchanged; zero first-seen events emitted on retry. |
| R13 — Preservation | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:806` | `ProcessHistoryAsync` `finally` byte-for-byte assertions across all 43 new processor cases | PASS (43 cases): snapshot raw JSON bytes, every `EventEnvelope.Payload` byte array, and `CommandEnvelope.Payload` bytes stayed identical on both normal returns and stops. |
| C1 — issuer and nonce scope | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:769`, `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:806` | Fixed `system` / `trusted-envelope-replay` / `TrustedEnvelopeReplayIdentity.Create(issuer, nonce)` stream in all 43 processor cases | PASS: stream identity stayed fixed across all commands and events; case-changed snapshot issuer/nonce rejected as `InvalidRegistration`. |
| C3 — exact-target availability | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:1` | `git diff --stat 7f66b63d66d3072c2c6bda6012a96a145d96b63a` and `audit.py` hash verification | PASS: zero production, contract, routing, or dependency changes; 13 direct pins matched; no unavailable external seam executed. |
| C4 — audit isolation | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:87`–`259` | All 43 processor cases with synthetic content-free fixtures and `AssertReplayedRegistration` | PASS: synthetic content-free inputs only; no retry emitted `TrustedEnvelopeFirstSeen`; original and corrupt snapshot facts preserved intact. |
| C5 — local evidence only | `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs:806` | In-process `TrustedEnvelopeReplayAggregate.ProcessAsync` only; zero persistence/service/Live calls | PASS: local EventStore processor recovery evidence only; `RQ-R0`/`RQ-R1` remain NOT READY. |
| Verify 1 — Baseline capture | `run-with-temp bash ".../run.652JeMQq/verify.sh" baseline` | Debug/source `TrustedEnvelopeReplayTests` pre-edit run in `baseline.mPhVf8oA` | PASS: 0 warnings, 0 errors, exit codes all `0`, 166/166 passed (0 failures, skips, unrun, or errors). |
| Verify 2 — Expanded focused & full Domain parity | `run-with-temp bash ".../run.652JeMQq/verify.sh" expanded` and `audit.py` | Debug/source `TrustedEnvelopeReplayTests` + full `Hexalith.Agents.Tests` in `expanded.DdYEj9ry` | PASS: 0 warnings, 0 errors, exit codes all `0`; 209/209 focused passed (all 166 baseline + 43 new), 1,770/1,770 full Domain passed with exact 209-case parity for `TrustedEnvelopeReplayTests`. |
| Verify 3 — Retained provenance | `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-24-trusted-envelope-recovery/` | `audit.py` comparing `baseline.mPhVf8oA` and `expanded.DdYEj9ry` (`run.652JeMQq/audit.txt`) | PASS: retained revision `7f66b63d66d3072c2c6bda6012a96a145d96b63a`, 13 pins (EventStore `da3f8ac975d63163b68ec90eb1a037c28b29cadc`), source/contract SHA-256 hashes, preparation receipts (`HXW011`), commands, logs, exit codes, and XML outside `$TMPDIR`. |
| Release package-mode suites / pre-push `check.py` | Repository CI / Release package boundary | Not executed during Story 5.24 local Debug/source verification | NOT VERIFIED (Story 5.24 specifies Story 5.14's Debug/source commands only; run `python3 references/Hexalith.Builds/check.py` on the clean committed tree before pushing). |

## Review

- **Level:** `medium` (independent two-pass review following `review-two-pass.md`).
- **Reviewer target:** Default host read-only `research` subagent on the session model (`inherit`; no custom `review_model` configured).
- **Verdict:** `PASS` — 0 findings across Pass 1 (cold diff + callers/rehydrator/sibling trace) and Pass 2 (requirements, invariants, standards, and saved verification evidence).
- **Coverage gaps:** None for the diff and local verification scope. Post-commit `python3 references/Hexalith.Builds/check.py` and Release package-mode suites were noted as unrun on the uncommitted diff.
- **Rejected findings:** None.

## Reproduction

From the repository root, set `root="${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-24-trusted-envelope-recovery"`:

1. At baseline `7f66b63d66d3072c2c6bda6012a96a145d96b63a`: `run-with-temp bash "$root/run.652JeMQq/verify.sh" baseline`
2. With `expanded.DdYEj9ry/expanded.patch` applied (or on the Story 5.24 commit): `run-with-temp bash "$root/run.652JeMQq/verify.sh" expanded`
3. Audit both directories: `python3 "$root/run.652JeMQq/audit.py" "$root/baseline.mPhVf8oA" "$root/expanded.DdYEj9ry"` (saved output in `run.652JeMQq/audit.txt`).
