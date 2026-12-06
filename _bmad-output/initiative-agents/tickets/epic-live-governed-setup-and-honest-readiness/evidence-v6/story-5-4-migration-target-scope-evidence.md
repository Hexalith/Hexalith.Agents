# Story 5.4 migration target scope evidence

Verified on 2026-12-06 against Agents baseline `6a3fff95b9026b2ddbeb7be983aa95dc432b25da`.

A target projection returned under a requested key must independently name the platform tenant and catalog, or pass the tenant enablement scope check for the exact tenant. Migration checks that evidence at preflight, while polling for command projection, on refresh after confirmation, and in final revalidation. A mismatch stops the migration without looking up another target head, submitting another command, or claiming confirmation. Already-submitted counts are preserved as `AuthoritativePending`. Before any submission, a mismatched model returns `Unavailable` without identifying the foreign scope. A genuinely absent preflight target still goes through the original exact stream-head check.

The 12 new tests target the platform tenant and catalog fields, foreign and unscoped tenant enablement models, and substitutions during polling, both platform refresh branches, tenant refresh, and final revalidation. Post-submission tests verify the retained counts and serialized target state after a substituted result. Existing controls for true absence, exact retry, authority loss, request cancellation, and concurrent mutation remain in the migration suite.

## Verification

- Built the Release/package Server test project with `dotnet build test/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj -c Release -m:1 --artifacts-path <job>/red` and ran only the 12 new rows against unchanged production code. All 12 reproduced the incorrect outcome.
- The complete `ProviderCatalogMigrationTests` class passed 73 of 73 tests in both Debug/source and Release/package runs. Each direct test-assembly invocation used `-class Hexalith.Agents.Server.Tests.ProviderCatalogMigrationTests -failSkips`.
- `pwsh -NoProfile -File ./eng/verify-story-5.4.ps1 -Mode Local -ArtifactsPath <job>/local` passed 6,381 Debug/source tests across four warning-free builds before the UI build. The pinned FrontComposer source rejects EventStore `6.0.0` as unqualified at `Directory.Build.targets:88`, so the full Debug Local gate is not green.
- The first full Release attempt placed artifacts outside any Agents checkout. The solution built with no warnings or errors, and all 62 Server failures were conformance tests that could not find the workspace relative to the test assembly. The rerun used `dotnet build Hexalith.Agents.slnx -c Release -m:1 --artifacts-path <checkout>/obj/verification` in a disposable local clone and invoked all five Release test assemblies individually with `-failSkips`. That build passed without warnings or errors. All 7,651 tests passed with no skips or not-run cases (2,035 Contracts, 7 Client, 1,104 Domain, 3,142 Server, 1,363 UI).
- `pwsh -NoProfile -File ./eng/verify-story-5.4.ps1 -Mode Live -ArtifactsPath <job>/live` refused as expected. The result names `EXT-PARTIES-1`, `EXT-CONV-AI-1`, `EXT-SECRETS-1` and `EXT-HOST-1` with `ExternalCalls: 0` and `StoryComplete: false`.

The logs and test XML are retained under `~/.local/state/hexalith-agents/story-54-migration-scope/`. Disposable workspaces ran under `run-with-temp`.

No owner command, production binding, dependency-status change, or live qualification was performed. Full Story 5.4 remains in progress.
