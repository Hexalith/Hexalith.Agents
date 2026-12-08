---
title: Keep Recovered Denial Records In Their Original Tenant And Day
type: bugfix
ticket: 12
created: '2026-12-08'
status: built
baseline_revision: 'e3d77dc308618d652b73891c0452e9df0d09a3d6'
route: full
route_source: pinned
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/tickets/epic-live-governed-setup-and-honest-readiness/tickets/story-prove-trusted-principal-tenant-party-and-approver-readiness-plan.md
  - CONTRIBUTING.md
  - AGENTS.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R8, R10, R13

**Problem:** A valid command and envelope can currently append to restored foreign state or acknowledge an exact retry in mixed-scope state, because the handler checks only the incoming route and the retried ID.

**Approach:** Require every restored observation to match the validated tenant/day before any append or retry decision in the private daily fold.

## Boundaries & Constraints

**Always:** Keep AD-30's private exact-target `SecurityEventLog(RoutingTenantId, UtcDay)` contract, content-free result fields, and pure fold. Verify the decision and rehydrated end state locally.

**Never:** Change the snapshot or event schema, routing, public operations, Platform spool/worker/credentials, backup/restore ownership, or host wiring. Do not run Live, the Full qualification lane, Phase 0, or owner qualification. Do not advance 5.4 Live acceptance, 5.5, 6.1, dependency availability, or RQ-1.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R8 | Foreign restored scope | New valid ID, JSON-restored foreign tenant, wrong day, or mixed scope | If any observation is outside the validated tenant/day, the fold shall reject with `InvalidObservation`. | Do not accept the incoming record. |
| R8 | Exact retry in mixed scope | Exact original and an unrelated foreign observation after JSON restore | When the original is retried in mixed state, the fold shall reject with `InvalidObservation`. | No no-op acknowledgement. |
| R10 | No successful event on refusal | Either restored-scope rejection | When the fold rejects the restored scope, it shall emit zero `SecurityEventRecorded` events. | Emit only the typed rejection. |
| R10 | Preserve rejected state | Apply the emitted scope rejection to restored state | When the rejection is replayed, the serialized folded state shall remain identical. | No mutation or repair. |
| R13 | Append in matching scope | New valid ID, JSON-restored matching observation | When a new observation targets matching state, the fold shall emit one `SecurityEventRecorded`. | Applying it shall add exactly one new observation. |
| R13 | Recover the original | Exact original against matching JSON-restored state | When the original is retried, the fold shall return a no-op. | Preserve the original and emit no event. |
| R13 | Changed retry | Same ID with changed valid facts against matching JSON-restored state | If retry facts differ, the fold shall reject with `ObservationConflict`. | Preserve the original. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs` — `Handle` validates the incoming command and envelope, then chooses append/no-op/conflict. Reuse its exact string semantics and `InvalidObservation` result before that branch.
- `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogState.cs` — `Observations.Values` carries the restored tenant and day. Replay the existing rejection `Apply`, which preserves state. No state-file edit needed.
- `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — reuse `Original`, `Envelope`, and JSON serialization. Existing null-state route and digest cases stay in the focused test class.
- `CONTRIBUTING.md` — the pinned Builds CLI and `source_dotnet` define Debug/source preparation. Direct dependencies are already at recorded revisions, and the Domain project does not build the UI.

## Tasks & Acceptance

**Execution:**
- [x] `test/Hexalith.Agents.Tests/SecurityEventLogTests.cs` — cover the restored-state matrix, then save failing focused xUnit XML against unchanged production code.
- [x] `src/Hexalith.Agents/SecurityEventLog/SecurityEventLogAggregate.cs` — check every restored entry's tenant/day before deciding append, exact retry, or conflict.
- [x] `test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj` — rebuild in Debug/source, save green focused XML, and run and record the full Domain project without skips.

**Acceptance Criteria:**
- WHEN verification finishes, the evidence directory shall retain the canonical source revision, preparation receipt, commands, build logs, and `red.xml`, `green.xml`, and `domain.xml` outside `TMPDIR`.

## Implementation Notes

- The production change is confined to the private aggregate's handler. An ordinal tenant/day mismatch anywhere in the restored entries returns only the existing `InvalidObservation` rejection before append, retry, or conflict handling. Existing rejection replay leaves state unchanged.
- `red.xml` recorded 9 expected regressions and 14 passes before the product change. All 23 focused tests passed afterward. The full Debug/source Domain project passed 1,114 tests with no skips. Both builds reported zero warnings and errors.
- After review, the guard also treats an unscoped null observation as nonmatching. The tests now check both mixed observation orders, multi-entry matching controls, and rejection purity before and after replay. Final focused Debug/source verification passed all 26 tests and the full Domain project passed all 1,117 tests. No failures, skips, build warnings, or build errors. Nothing was deferred from the approved scope.
- The evidence directory specified below holds both source revisions and source hashes, pinned preparation receipts, commands, build logs, and xUnit reports. No Live, Full qualification, Phase 0, or owner qualification ran.

## Plan Change Log

## Review Triage Log

### Thorough review

Four lenses ran. Verdicts: 0 high, 0 medium, 7 low, 3 false, 0 maybe-false. The auditor also confirmed the private fold is the acceptance surface.

| Lens | Finding | Verdict | Route and evidence |
|---|---|---|---|
| Blind | TEA config drift in staged review input | false | The unrelated edit preceded this story and was explicitly preserved. The implementation changed neither its content nor its staging state. |
| Blind | A null restored value can interrupt the scope scan | low | Patch. A valid JSON dictionary can contain a null value before a foreign entry. Treat it as nonmatching and prove the typed rejection with that ordering. |
| Blind | Mixed snapshots only put the foreign entry last | low | Patch. A last-only check would pass. The mixed append and exact retry cases now run in both orders. |
| Blind | Matching controls do not distinguish a valid multi-entry state from blanket multi-entry refusal | low | Patch. Matching append and exact retry both use three restored entries. |
| Blind | Rejection purity asserted only after replay | low | Patch. Compare serialized state after `Handle` and again after `Apply`. |
| Edge case | Null entry or null dictionary can throw | low | Patch the new null-entry dereference. A null dictionary already threw at lookup and contains no foreign observation to evaluate. Do not change that separate malformed-snapshot behavior in this story. |
| Verification gap | R8 misses a foreign entry followed by a matching entry | low | Patch. The order tests above cover the append and exact-retry consumers of the private fold. |
| Verification gap (other) | EventStore can deserialize a null entry before a foreign entry | low | Patch, same root as the null-entry finding. EventStore's rehydrator deserializes and sets the public dictionary property, so the scope predicate now handles that value without throwing. |
| Intent alignment | Local fold evidence does not exercise a worker or installed EventStore restore | false | The ticket expressly specifies JSON round trip and local fold evidence only. A worker or installed restore is not a missing test for this story. |
| Intent alignment | Evidence artifacts are not in the diff | false | The ticket requires them outside the repo's build workspace. The canonical revision, commands, receipts, logs, and reports were verified in the requested user-state directory. |

### Follow-up quick review

No findings. The independent lens confirmed that the scope check precedes append and retry, rejection preserves state, and matching-state behavior is covered. The retained Debug/source reports match the aggregate and test hashes at commit `7e23e49f22512222078fda7cf401666d02d0fae2` and show 26 focused and 1,117 Domain tests passed with no skips. No product code changed in this review.

## Verification

- Use `run-with-temp` and the documented pinned `prepare-build` and `source_dotnet`. Keep transient build outputs under `TMPDIR` and evidence under `${XDG_STATE_HOME:-$HOME/.local/state}/hexalith-agents/story-5-12-security-event-log-scope/`.
- `source_dotnet build test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/artifacts"`, then `source_dotnet "$test_dll" -class Hexalith.Agents.Tests.SecurityEventLogTests -result-xml "$evidence/red.xml"` before the fix and the same commands with `green.xml` afterward. The red must fail on foreign restored scope, including the exact retry. The green must pass with no skips.
- `source_dotnet test --project test/Hexalith.Agents.Tests/Hexalith.Agents.Tests.csproj -c Debug --artifacts-path "$TMPDIR/artifacts" --no-build --fail-skips on --report-xunit-xml --report-xunit-xml-filename domain.xml --results-directory "$evidence"`. Expect all Domain tests to pass with no skips.
