---
id: 13
type: story
title: Reject malformed recovered denial indexes
parent: epic-live-governed-setup-and-honest-readiness
covers: [R8, R10, R13]
context:
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-recovered-denial-records-in-their-original-tenant-and-day.md
  - CONTRIBUTING.md
after: [12]
refined: true
hitl: false
risk: medium
---

# Reject malformed recovered denial indexes

## Description

The local daily security log rejects a malformed recovered observation index before deciding whether to append or resolve a retry. The Agents Runtime Maintainer owns this follow-up to Story 5.12's recovered denial tenant/day isolation.

## Requirements

- **R8 — Bind keys to records.** IF a recovered key differs ordinally from its entry's `SecurityObservationId`, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Reject a null index.** IF the recovered observation index is null, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Reject malformed IDs.** IF a recovered entry has an invalid `SecurityObservationId` under the existing ID rules, THEN the fold shall reject the command as `InvalidObservation`.
- **R10 — Preserve state on rejection.** WHEN the fold rejects the recovered index, the fold shall preserve the original state through handling and rejection replay.
- **R13 — Refuse recording on rejection.** WHEN the fold rejects the recovered index, the fold shall emit zero `SecurityEventRecorded` events.
- **R13 — Append a new observation.** WHEN a valid new observation targets absent state or a valid same-scope index, the fold shall emit one `SecurityEventRecorded`.
- **R13 — Acknowledge a valid exact retry.** WHEN the original observation is retried against a valid same-scope index, the fold shall return a no-op.
- **R13 — Preserve changed-facts conflict.** IF a retry changes facts for a recorded ID in a valid same-scope index, THEN the fold shall reject it as `ObservationConflict`.

## Invariants & Boundaries

- AD-30's private daily `SecurityEventLog(RoutingTenantId, UtcDay)` remains a pure fold with content-free fields, using the existing snapshot and event schemas, routes, and tenant/day checks.
- Acceptance is local fold evidence only. Story 5.4 Live qualification stays blocked and undated. The existing holds on 5.5 and 6.1 and the dependency availability and RQ-1 gates stay in force.

## Verification

| Input | Expected result |
| --- | --- |
| JSON-restored null index, a key bound to a different valid ID, swapped keys, a case-only key difference, or a malformed embedded ID equal to its key | A valid new command receives `InvalidObservation`. Zero `SecurityEventRecorded` events. Serialized state is unchanged after handling and after replaying the rejection. |
| The same malformed indexes with a command that would exactly retry a record in the intact index, including a matching original alongside an unrelated malformed entry | Same typed rejection, event count, and state preservation. |
| No prior fold state and a valid first command | One `SecurityEventRecorded` event. Replay adds the original under its own ID. |
| Valid same-scope multi-entry index after JSON round trip and a new valid ID | One `SecurityEventRecorded` event. Replay adds exactly one record while preserving prior observations. |
| Valid same-scope index after JSON round trip and a retry | Exact retry returns a no-op. Changed facts return `ObservationConflict` and preserve the original. |

### Debug/source commands

From the module root, use `run-with-temp bash` for each phase. Follow [Build and test](../../../../../CONTRIBUTING.md#build-and-test) for the pinned `prepare-build --mode source` setup and `source_dotnet` function, with `source_run_dir="$TMPDIR/source"` and `mkdir -p "$source_run_dir"` in place of the documented `mktemp` assignment. Keep the commands in that shell so the wrapper can read its preparation receipt.

After adding the regression cases, set `phase=red` and run the focused commands against the baseline fold. After the fix, use a fresh wrapper session with `phase=green` and repeat the preparation and focused commands.

```bash
evidence_root="${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-13-recovered-denial-indexes"
mkdir -p "$evidence_root" || exit 1
evidence=$(mktemp -d "$evidence_root/$phase.XXXXXXXX") || exit 1
printf 'Verification directory %s\n' "$evidence"
project=test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj
artifacts="$TMPDIR/artifacts"
test_dll="$artifacts/bin/Hexalith.Agents.Tests/debug/Hexalith.Agents.Tests.dll"

git rev-parse HEAD > "$evidence/$phase-source-revision.txt"
sha256sum src/Hexalith.Agents/SecurityEventLog/*.cs test/Hexalith.Agents.Tests/SecurityEventLogTests.cs \
  > "$evidence/$phase-source-hashes.txt"
cp "$source_run_dir/receipt.json" "$evidence/$phase-preparation-receipt.json"
source_dotnet build "$project" -c Debug -m:1 --artifacts-path "$artifacts" \
  > "$evidence/$phase-build.log" 2>&1
source_dotnet "$test_dll" -class Hexalith.Agents.Tests.SecurityEventLogTests \
  -result-xml "$evidence/$phase.xml" > "$evidence/$phase-test.log" 2>&1
```

Read only the reports in the directory printed for the current phase. A missing report means the run is incomplete. Confirm the red report shows the expected malformed-index regression failures. Confirm the green report passes the focused class with zero skips, then run the full Domain project in the green session.

```bash
source_dotnet test --project "$project" -c Debug --artifacts-path "$artifacts" \
  --no-build --fail-skips on --report-xunit-xml \
  --report-xunit-xml-filename domain.xml --results-directory "$evidence" \
  > "$evidence/domain-test.log" 2>&1
```

Confirm all Domain tests pass with zero skips. Retain the commands with the revision, source hashes, preparation receipt, logs, and xUnit reports outside `TMPDIR`.

## References

- parent — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/epic-live-governed-setup-and-honest-readiness.md, Requirements R8, R10, R13 and Notes
- architecture — _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md, AD-30
- prerequisite — _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-keep-recovered-denial-records-in-their-original-tenant-and-day.md, local tenant/day checks
- build — CONTRIBUTING.md, Build and test

## Notes

- Decision: 2026-12-17 — Approved as a local-only follow-up after Story 5.12. Implementation is scheduled for a separate build session.
- Risk is medium because a misindexed denial could allow a duplicate append or a false acknowledgement.
