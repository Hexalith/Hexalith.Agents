---
id: 14
type: story
title: Reject malformed or foreign recovered replay records
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md
  - CONTRIBUTING.md
after: []
refined: true
hitl: false
risk: medium
---

# Reject malformed or foreign recovered replay records

## Description

The local trusted-envelope replay fold rejects a malformed or foreign recovered registration before acknowledging an exact replay or reporting a replay conflict. The Agents Runtime Maintainer owns this local AD-30 slice in the retained identity and operational-security milestone.

## Requirements

- **R8 — Bind recovered issuer and nonce.** IF a recovered issuer or nonce differs ordinally from the command, THEN the fold shall reject as `InvalidRegistration`.
- **R10 — Reject blank recovered identity fields.** IF a recovered target tenant, logical command ID, or signing-key version is blank, THEN the fold shall reject as `InvalidRegistration`.
- **R10 — Reject malformed recovered digests.** IF a recovered canonical-and-tag digest fails the existing digest rule, THEN the fold shall reject as `InvalidRegistration`.
- **R10 — Reject invalid recovered retention bounds.** IF recovered timestamps are default, non-UTC, or not 604800 seconds apart, THEN the fold shall reject as `InvalidRegistration`.
- **R10 — Preserve state on rejection.** WHEN the fold rejects a recovered registration, the fold shall preserve serialized state through handling and rejection replay.
- **R13 — Refuse recording on rejection.** WHEN the fold rejects a recovered registration, the fold shall emit zero `TrustedEnvelopeFirstSeen` events.
- **R13 — Record a valid first registration.** WHEN a valid first registration targets absent or empty state, the fold shall emit one `TrustedEnvelopeFirstSeen` event.
- **R13 — Acknowledge a valid exact replay.** WHEN an exact replay targets a valid recovered registration, the fold shall return a no-op ignoring verifier-local timestamps.
- **R13 — Preserve changed-field conflict.** IF a replay changes authenticated fields on a valid recovered registration, THEN the fold shall reject as `ReplayConflict`.

## Invariants & Boundaries

- AD-30's private reserved-`system` `TrustedEnvelopeReplay(Issuer, DeliveryNonce)` remains a pure fold with content-free fields, existing event and snapshot schemas, existing 604,800-second UTC retention rule, and existing routing.
- Verifier-local timestamps on a later delivery against a valid matching recovered registration remain uncompared and never overwrite stored first-seen or retention values.
- Acceptance is local fold evidence only. Story 5.4 Live qualification stays blocked and undated. The existing holds on Stories 5.5 and 6.1, the 2026-12-08 advanced-custody withdrawal, FR-34, dependency availability gates, and RQ-1 stay in force.

## Verification

| Input after JSON round trip | Expected result |
| --- | --- |
| Foreign issuer (including case-only mismatch) or foreign delivery nonce with an incoming command | `InvalidRegistration`, zero `TrustedEnvelopeFirstSeen` events, serialized state unchanged after handling and after replaying the rejection. |
| Blank `TargetTenantId`, blank `LogicalCommandId`, blank `SigningKeyVersion`, or invalid `CanonicalAndTagDigest` on recovered state | `InvalidRegistration`, zero `TrustedEnvelopeFirstSeen` events, serialized state unchanged after handling and rejection replay. |
| Default `FirstSeenAt`, non-UTC `FirstSeenAt`, non-UTC `RetainUntil`, or retention delta differing from 604,800 seconds on recovered state, tested with both exact replay and changed-field retry | `InvalidRegistration` rather than a no-op or `ReplayConflict`, zero `TrustedEnvelopeFirstSeen` events, serialized state unchanged after handling and rejection replay. |
| Absent or empty prior fold state (`Registration == null`) and a valid first command | One `TrustedEnvelopeFirstSeen` event. Replay populates `Registration` with the original command. |
| Valid matching recovered registration and an exact later replay, including default, non-UTC, or altered verifier-local timestamps on the incoming command | No-op, zero events, original `FirstSeenAt` and `RetainUntil` preserved. |
| Valid matching recovered registration and a retry changing `TargetTenantId`, `LogicalCommandId`, `SigningKeyVersion`, or `CanonicalAndTagDigest` | `ReplayConflict`, zero `TrustedEnvelopeFirstSeen` events, original registration preserved. |

### Debug/source commands

From the module root, use `run-with-temp bash` for each phase. Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) for the pinned `prepare-build --mode source` setup and `source_dotnet` function, with `source_run_dir="$TMPDIR/source"` and `mkdir -p "$source_run_dir"` in place of the documented `mktemp` assignment. Keep the commands in that shell so the wrapper can read its preparation receipt.

After adding the regression cases, set `phase=red` and run the focused commands against the baseline fold. After the fix, use a fresh wrapper session with `phase=green` and repeat the preparation and focused commands.

```bash
evidence="${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-14-recovered-replay-records"
mkdir -p "$evidence"
project=test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj
artifacts="$TMPDIR/artifacts"
test_dll="$artifacts/bin/Hexalith.Agents.Tests/debug/Hexalith.Agents.Tests.dll"

git rev-parse HEAD > "$evidence/$phase-source-revision.txt"
sha256sum src/Hexalith.Agents/TrustedEnvelopeReplay/*.cs test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs \
  > "$evidence/$phase-source-hashes.txt"
cp "$source_run_dir/receipt.json" "$evidence/$phase-preparation-receipt.json"
source_dotnet build "$project" -c Debug -m:1 --artifacts-path "$artifacts" \
  > "$evidence/$phase-build.log" 2>&1
source_dotnet "$test_dll" -class Hexalith.Agents.Tests.TrustedEnvelopeReplayTests \
  -result-xml "$evidence/$phase.xml" > "$evidence/$phase-test.log" 2>&1
```

Confirm the red report shows the expected malformed and foreign recovered-record failures. Confirm the green report passes the focused class with zero skips, then run the full Domain project in the green session.

```bash
source_dotnet test --project "$project" -c Debug --artifacts-path "$artifacts" \
  --no-build --fail-skips on --report-xunit-xml \
  --report-xunit-xml-filename domain.xml --results-directory "$evidence" \
  > "$evidence/domain-test.log" 2>&1
```

Confirm all Domain tests pass with zero skips. Retain the commands with the revision, source hashes, preparation receipt, logs, and xUnit reports outside `TMPDIR`.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13 and Notes
- decision — _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md, Retained milestone
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- sibling pattern — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-reject-malformed-recovered-denial-indexes.md, Verification
- build — CONTRIBUTING.md, Build and test

## Notes

- Decision: 2026-12-18 — Approved as an independent local AD-30 slice in the retained identity and operational-security milestone. Implementation is scheduled for a separate build session.
- Risk is medium because accepting corrupted or foreign recovered replay state silently bypasses AD-30 retention bounds or misclassifies corruption as a replay conflict.
