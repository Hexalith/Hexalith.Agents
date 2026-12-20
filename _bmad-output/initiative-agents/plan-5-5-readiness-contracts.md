---
title: '5.5 independent milestone for Agent and Provider readiness contracts'
type: feature
ticket: ''
created: '2026-12-20'
status: built
baseline_revision: 'f75e8ef53d9c27e17ba2dc38948354fcc13b92f2'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 1
context:
  - _bmad-output/initiative-agents/advanced-custody-withdrawal-2026-12-08.md
  - _bmad-output/initiative-agents/launch-readiness-register.md
  - _bmad-output/initiative-agents/architecture-agents-2026-06-23-2/architecture-agents-2026-06-23-2.md
  - _bmad-output/initiative-agents/ux-agents-2026-06-23/DESIGN.md
  - _bmad-output/initiative-agents/ux-agents-2026-06-23/EXPERIENCE.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** Parent Story 5.5 covers R4, R5, R8, R9, R10, R12, R14, R15, R16, R17, R19. This milestone covers the tenant readiness response only.

**Problem:** A consumer cannot carry one server observation of Agent callability, Provider degradation and freshness without interpreting legacy status values.

**Approach:** Add immutable, additive public read contracts and offline JSON tests. Success means one synthetic tenant result preserves the supplied decision, checkpoint and safe explanation through serialization, including the callable warning case. Invalid evidence cannot yield a callable result.

## Boundaries & Constraints

**Always:** The user's separate authorization permits offline Contracts work from the published schema and synthetic inputs. Preserve all existing edits. Use only supplied server times. Keep lifecycle, suspension, configuration confirmation, callability and release qualification distinct.

**Never:** Start or claim Live 5.5, complete 5.4, change dependency or recorder status, run qualification, or invoke adapters. Exclude authority lookup, matrix execution, aggregate writes, decision publication, projection, migration, API routes, client or UI wiring, host composition (5.6) and activation (5.7). No runtime planning-file reads.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R4, R5 | Provider | Ready/Callable/None or Degraded/Callable/NonBlockingOperationalWarning | Preserve exact triple | Other combinations require Blocked/Blocked and a defined blocker |
| R10 | Freshness | Future observation, expiry at evaluation, lapsed grace or unknown reason | No callable state | Preserve safe stale or lapsed reasons, otherwise fail closed |
| R8, R9, R19 | Disclosure | Six platform-only faults | Tenant receives PlatformNotReady | Denied result carries no readiness data |
| R12, R14, R16 | Setup | Active with no explicit proof, suspended, stale or unresolved | Cannot report Callable | Keep independent states visible |
| R15, R17 | Registry | Old/unknown matrix, absent checkpoint, invalid gate or non-pass evidence | Cannot report Callable | Preserve safe blockers including OpenDecision |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents.Contracts/Agent/AgentSetupView.cs` excludes callability. Preserve it and both shipped `Operations/*ReadinessStatus.cs` enums. Reuse `AgentLifecycleStatus` and `Serialization/UnknownFallbackEnumConverter.cs`.
- `test/Hexalith.Agents.Contracts.Tests/AgentOperationContractsTests.cs` discovers new public enums. Keep the historical ordinal snapshot intact.
- `test/Hexalith.Agents.Server.Tests/InferenceBureau/InferenceBureauLocalReadinessFixtureTests.cs` is a synthetic oracle only. Leave it independent.

## Tasks & Acceptance

**Execution:**
- [x] In `src/Hexalith.Agents.Contracts/Readiness/`, add `ReadinessFreshness.cs` with AD-17 basis, version, evaluation instant, revisions and expiry. Require validity windows for readiness.
- [x] Add `ProviderReadinessResult.cs` there with the register's exact ten fields and explicit state, callability and reason enums. Enforce triple, version and exclusive window consistency during construction and deserialization. Mask private reasons at the tenant boundary.
- [x] Add `AgentReadinessStatus.cs` in the new namespace as the AD-10 composite with the selected Provider and sibling ActiveNotProvenCallable, Stale and AuthorityUnresolved fields. Add `AgentReadinessResult.cs` for tenant inspection, with lifecycle, suspension, explicit verdict, projection identity/version, freshness, environment profile, gate set, matrix v8, one read revision, gate states and typed blockers. Defensively copy collections. Reject contradictory proof. Omit private evidence.
- [x] In `test/Hexalith.Agents.Contracts.Tests/`, add `ProviderReadinessContractTests.cs` and `AgentReadinessContractTests.cs` covering the matrix, direct and JSON construction, missing fields, unknown enum values, mutation, exact wire keys and pinned new ordinals.

**Acceptance Criteria:**
- R12. When a tenant response round-trips, it shall retain the original server evaluation instant and registry revision.
- R8. When a denial is serialized, it shall expose no Provider identity, record, count or reason detail.
- R10. When a consumer receives malformed proof, the contract shall block or reject it without promoting any state to success.

## Implementation Notes

Added 14 types under `src/Hexalith.Agents.Contracts/Readiness/` and two contract test files. The tenant response accepts the register spelling `SecretUnavailable` and ordinal 10 and returns `PlatformNotReady`. The CLR name `PlatformAccessUnavailable` preserves the existing ban on public member names containing Secret. No existing product or test files changed.

After review the implementation includes 16 Contracts types. Use ReadinessJson.ReadAgent and ReadinessJson.ReadProvider for untrusted input. Both enforce unique fields and explicit UTC instants. The gate set is AgentCallAcceptance for this tenant callability view.

## Plan Change Log

Review 1 requires the following corrections to the non-frozen tasks. KEEP the ten-field Provider schema, tenant masking, existing enum ordinals, immutable copies, independent lifecycle flags, denial shape, clock-free validation and regression coverage. Prior iteration files are preserved for reuse in the active disposable job at /tmp/hexalith-job.SfAuLQ1j/first/ until the run ends. Reuse those files as the starting point for the corrections.

- In AgentReadinessView use the existing GateSet field for the server-supplied name AgentCallAcceptance. Validate Gates against the exact 12 unique IDs of that v8 set (register line 201, inherited by v8). This is structural validation only. The server still owns evaluation and authorization. Require the InsufficientEvidence blocker whenever that gate state occurs. Test omission, substitution, duplicates, unknown name and unrelated blocker.
- Reject callable Provider validity that extends beyond the exclusive grace deadline and callable Agent validity beyond Provider expiry. Test both boundaries including equality. Preserve safe blocked results for already expired terms.
- Require duplicate rejection at the supported JSON read boundary. In src/Hexalith.Agents.Contracts/Readiness/ReadinessJson.cs provide simple explicit strict wire reads for AgentReadinessResult and ProviderReadinessResult with AllowDuplicateProperties false. Document on both roots that untrusted wire data must use these reads. Exercise raw repeated flags and conflicting nested fields, including Web casing, plus the positive round trips. Avoid custom reimplementation of the serializer.

## Review Triage Log

First quick review found three high and one medium issue, with zero low, false or uncertain findings.

- High, bad plan. AgentReadinessView accepted LR-PROVIDER alone when both lists omitted the remaining gates. The UX requires gate-set identity and the register defines AgentCallAcceptance.
- High, patch during rebuild. The wire test advertised one hour of callable evidence with one tick of grace. Agent expiry could also outlast Provider validity.
- Medium, patch during rebuild. AgentReadinessView allowed OpenDecision alone to explain InsufficientEvidence.
- High, bad plan. Default and Web JSON readers accept duplicate names. A second false suspension flag can replace true before construction. Specify strict wire reading.

The second quick review found two high and two medium issues, with zero low, false or uncertain findings. All four were patched.

- High. A .NET 11 probe changed a validated array via ICollection.SyncRoot. AgentReadinessView now copies gates and blockers into immutable lists.
- High. The same offset-free timestamp read differently in UTC and Europe/Paris. ReadinessUtcConverter requires Z or +00:00 in both strict readers.
- Medium. Delayed evaluation could extend grace beyond 30 days from the observation. ProviderReadinessResult checks both bounds. The producer owns the first pending terms timestamp.
- Medium. The old mutation fixture omitted ActiveNotProvenCallable with insufficient gate evidence. Active Agents now require the flag for missing, blocking or insufficient evidence.

## Design Notes

The separate namespace preserves source and wire compatibility for existing consumers. The caller supplies authoritative evidence. Structural checks cannot establish whether the producer actually consulted every required authority. The untouched Live story owns that proof.

## Verification

Use `run-with-temp` and the `CONTRIBUTING.md` Debug source preparation with fresh artifacts under `$TMPDIR`.

- `source_dotnet test --project test/Hexalith.Agents.Contracts.Tests/Hexalith.Agents.Contracts.Tests.csproj -c Debug --artifacts-path "$TMPDIR/artifacts" --fail-skips on` must pass all Contracts tests.
- `git diff --check` and inspect status for changes outside the authorized files.

Debug/source verification passed all 2,221 cases with zero skips, including 25 readiness cases. The detailed output confirmed all five rows through OnlyPublishedTriplesAreValid, InvalidWindowsAndLapsedTermsBlockWithSafeReasons, PlatformFaultsNeverReachTenants, FailedReadsNeverCarryEvidence, ActiveIsInsufficientWithoutExplicitProof, IncompleteOrConflictingRegistryEvidenceIsRejected and SnapshotPreservesSafeBlockersAndPreventsMutation.

The workspace whitespace check reports 37 pre-existing CRLF lines in `test/Hexalith.Agents.Tests/TrustedEnvelopeReplayTests.cs`. The CRLF-aware check of the full diff including new files passed.

The revised Debug/source run passed all 2,234 cases with zero skips, including all 38 readiness cases. The new tests cover both expiry boundaries, duplicate raw JSON including casing variations, missing gate IDs, unknown gate set names and missing InsufficientEvidence explanations.

Final verification after patches passed 49 focused readiness tests and all 2,245 Contracts cases with zero skips. Earlier review findings are resolved. Existing workspace files retained their original hashes. Live acceptance remains unchanged.

The shared Builds commitlint 21.3.0 validator accepted the exact local commit message with zero problems and zero warnings.
