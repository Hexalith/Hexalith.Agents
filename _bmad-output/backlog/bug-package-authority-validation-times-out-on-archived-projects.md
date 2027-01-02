---
id: 1
type: bug
title: "Package authority validation times out on archived evidence projects"
parent: none
covers: []
invariants: []
context:
  - "AGENTS.md"
  - "Hexalith.Agents.slnx"
  - "eng/package-authority-exclusions.txt"
after: []
assignee: ""
refined: true
hitl: false
risk: medium
severity: P1
---

# Package authority validation times out on archived evidence projects

## Description

Running the mandatory pre-push gate (`python3 references/Hexalith.Builds/check.py`) fails inside `Hexalith.Agents.Server.Tests` because `PackageVersionCentralizationTests.WholeRepositoryShouldHaveOnePackageVersionAuthorityAsync` hits its 10-minute (`600,000 ms`) timeout while evaluating 54 unexcluded historical archived `.csproj` files alongside the 12 active solution projects. The mandatory pre-push check must complete within its existing 10-minute timeout under both idle and concurrent workstation load without weakening package-version centralization, exclusion guards, or CI/CD policy checks.

## Reproduction

Observed twice on clean committed `HEAD` (`79456b96`, rebased onto `origin/main` `85c15026` with `references/Hexalith.Builds` at `v6.27.2` `a075c396`, Linux x64, .NET SDK `11.0.101`, Python `3.14.4`, PowerShell `7.6.2`, under concurrent workstation builds with load average `10`–`24.5`):

1. From the repository root on a clean tree, run:
   ```bash
   python3 references/Hexalith.Builds/check.py
   ```
2. Observe CI/CD guard policy passing, Release build succeeding, `Hexalith.Agents.Client.Tests` passing (`7/7`), and `Hexalith.Agents.Contracts.Tests` passing (`2,277/2,277`).
3. Observe `Hexalith.Agents.Server.Tests` passing `3,240/3,241` tests and failing on the single remaining test after 10 minutes (reproduced twice: `10m 00s 451ms` and `10m 00s 362ms`; `Hexalith.Agents.Tests` and `Hexalith.Agents.UI.Tests` never execute because `check.py` stops on the first failing suite):

```text
failed Hexalith.Agents.Server.Tests.PackageVersionCentralizationTests.WholeRepositoryShouldHaveOnePackageVersionAuthorityAsync (10m 00s 362ms)
  from /home/administrator/projects/hexalith/agents/test/Hexalith.Agents.Server.Tests/bin/Release/net11.0/Hexalith.Agents.Server.Tests.dll (net11.0|x64)
  Xunit.MicrosoftTestingPlatform.XunitException: System.TimeoutException : Whole-repository package authority validation timed out.
    at Hexalith.Agents.Server.Tests.PackageVersionCentralizationTests.WholeRepositoryShouldHaveOnePackageVersionAuthorityAsync() in /home/administrator/projects/hexalith/agents/test/Hexalith.Agents.Server.Tests/PackageVersionCentralizationTests.cs:68
Exit code: 2
```

**Expected output:** `python3 references/Hexalith.Builds/check.py` exits `0` across Stages 1–3 with `WholeRepositoryShouldHaveOnePackageVersionAuthorityAsync` passing within its existing 10-minute (`600,000 ms`) timeout and zero failed or skipped tests.

## Cause Hypothesis

The shared consumer-authority validator enumerates every Git-tracked `.csproj` file (`112` total in `Hexalith.Agents`) and subtracts exact entries from `eng/package-authority-exclusions.txt` (`46` excluded: `40` under `_bmad-output/implementation-artifacts/tests/owner-delivery-2026-10-08/` and `6` under `_bmad-output/implementation-artifacts/tests/deferred-state-dependencies-2026-11-16/`). That leaves **66** projects evaluated sequentially: the **12** active projects declared in `Hexalith.Agents.slnx` plus **54** unexcluded historical archived `.csproj` files — 51 foreign source snapshots (`19` `Hexalith.EventStore.Client.csproj`, `16` `Hexalith.Conversations.Server.csproj`, `16` `Hexalith.EventStore.PayloadProtection.Tests.csproj`) and 3 reviewer probes/harnesses (`count-probe.csproj`, `worker-probe.csproj`, `focused-sdk-harness.csproj`) — all located under `_bmad-output/implementation-artifacts/tests/owner-delivery-2026-10-08/`. Because the validator sequentially spawns separate `dotnet msbuild` and `pwsh` direct children (with nested catalog evaluation) per project (`132` direct child processes / `198` total subprocesses instead of `24` / `36`), those 54 archived files multiply wall-clock runtime by ~5.5x and exceed the 600-second timeout under moderate-to-high host CPU load.

## Acceptance Criteria

- **BUG-01 — Whole-repository authority test passes:** WHEN `python3 references/Hexalith.Builds/check.py` runs on a clean committed tree, the whole-repository package-authority test in `Hexalith.Agents.Server.Tests` shall pass within its existing 10-minute (`600,000 ms`) timeout.
- **BUG-02 — Full pre-push gate passes:** WHEN `python3 references/Hexalith.Builds/check.py` runs on a clean committed tree, the pre-push gate shall exit `0` across Stages 1–3 (CI/CD guard, Release build, and all five test projects) with zero failed or skipped tests.
- **BUG-03 — Active-only solution coverage:** WHEN whole-repository package-authority validation runs, the validator shall evaluate all and only the 12 active projects declared in `Hexalith.Agents.slnx` against the authoritative `Hexalith.Builds` package catalog.
- **BUG-04 — Exclusion boundary guard:** IF an exclusion entry targets any active solution project, uses wildcards or parent-traversal segments, references a missing file, or falls outside the approved `owner-delivery-2026-10-08/` historical archive prefix or the six exact approved frozen Platform snapshots, THEN the exclusion guard tests shall fail.
- **BUG-05 — Consumer override refusal:** IF a consumer project or wrapper declares a consumer `PackageVersion`, inline `Version`, `VersionOverride`, or authoritative version property override, THEN the shared package-authority validator shall fail with the matching diagnostic.
- **BUG-06 — Tooling exclusion parity:** WHEN `python3 -m unittest discover -s tests/tooling -p '*_test.py'` runs, the package-authority exclusion suite shall pass with zero failures or skips.
- **BUG-07 — Policy perimeter and archive preservation:** WHEN the CI/CD guard and diff check evaluate the commit, the fix shall keep all `Hexalith.CiCd`-owned files, `references/Hexalith.Builds`, dependency audit settings, the existing 10-minute (`600,000 ms`) timeout bound, the 54 historical archived `.csproj` files under `_bmad-output/implementation-artifacts/tests/owner-delivery-2026-10-08/`, and runtime fail-closed guards unchanged.
- **BUG-08 — Regression failure on baseline:** WHEN new or updated regression tests run against the unpatched baseline (`79456b96`), those regression tests shall fail on the defect.
- **BUG-09 — Regression pass on fix:** WHEN those same regression tests run against the fixed tree, every regression test shall pass with zero skips.
- **BUG-10 — No-change proof:** IF the defect does not reproduce on unpatched `HEAD` (`79456b96`) — both `python3 references/Hexalith.Builds/check.py` exits `0` with zero failed or skipped tests under comparable concurrent load and no unexcluded historical evidence project inflates validation past the active 12-project set — THEN the implementer shall record verified proof in `bug-package-authority-validation-times-out-on-archived-projects-result.md` without editing this ticket file (superseding `BUG-01` through `BUG-09`).

## References

- parent — none
- pre-push policy — AGENTS.md, Hexalith.CiCd ownership block and Running and verifying
- exclusion inventory — eng/package-authority-exclusions.txt
- active solution — Hexalith.Agents.slnx

## Notes

- Decision: 2027-01-02 — User selected Option 2 during push triage after `python3 references/Hexalith.Builds/check.py` reproduced the timeout twice on `HEAD` (`79456b96`): file this backlog bug first, fix the root cause in a fresh `bmad-agent-dev` chat, pass `check.py`, and then push `main`.
- Decision: 2027-01-02 — User approved Bug #1 criteria (`refined: true`), confirmed `risk: medium` and `severity: P1`, confirmed retaining all 54 historical `.csproj` files under `_bmad-output/implementation-artifacts/tests/owner-delivery-2026-10-08/` in Git as historical evidence, and confirmed requiring whole-repository validation to evaluate only the 12 active projects in `Hexalith.Agents.slnx`.
