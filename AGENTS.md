# AI assistant instructions

Before working in this repository, read
[`hexalith-llm-instructions.md`](./references/Hexalith.AI.Tools/hexalith-llm-instructions.md)
(in the `references/Hexalith.AI.Tools` submodule) and follow it.

## Git Submodules

- Initialize root-declared submodules only, using the `references/...` paths declared in the root `.gitmodules` file.
- Avoid recursive submodule commands unless they are explicitly scoped so that nested submodules are not initialized.
- If nested submodules are initialized accidentally, deinitialize them before continuing.
<!-- hexalith-cicd:begin -->
CI/CD is owned by Hexalith.CiCd.

Hexalith.CiCd owns `.github/workflows/**`, `.github/hexalith-ci.json`,
`.github/dependabot.yml`, the `references/Hexalith.Builds` gitlink and its
`.gitmodules` section, the delivered CI/CD instruction blocks in `AGENTS.md`,
`CLAUDE.md` and `.github/copilot-instructions.md`, and the required
`permissions.deny` entries in `.claude/settings.json`. Do not edit those owned
files or portions from a module. Propose policy changes in Hexalith.CiCd.
Preserve instructions, settings and submodule sections outside those portions.

At the repository root, the guard forbids release configuration
(`.releaserc*`, `release.config.*`) and commitlint configuration
(`commitlint.config.*`, `.commitlintrc*`). In the root `package.json` it forbids the
top-level `release` and `commitlint` keys and dependency entries for
`semantic-release`, `@semantic-release/*` and `@commitlint/*` under
`dependencies`, `devDependencies`, `optionalDependencies` and
`peerDependencies`. It also forbids commitlint lines in `.husky/commit-msg`
and files matching `**/Directory.Build.rsp` or `**/bmad-testarch-ci/**`
throughout the repository.

When CI fails, fix the product code, tests or dependencies. If the pipeline is
defective, report the failure and run link to Hexalith.CiCd without working
around it. Before every push, run `python3 references/Hexalith.Builds/check.py`
from the module root and require success. Do not disable or suppress dependency
audits, skip or filter out test projects, weaken checks, or add CI skip markers
(including `[skip ci]` variants) or `skip-checks` commit trailers. Do not write
tests that assert workflow YAML text.

Keep product gates: compilation, tests, security and dependency scans, commit
format and package publishing. Module-specific product checks belong in custom
actions enabled through Hexalith.CiCd. Checks of CI itself, agent tooling, story
evidence or workflow YAML do not belong in module CI. Releases follow the
centrally scheduled nightly process.

Start each product branch from current `main`: fetch `origin main` immediately
before creating the branch from `origin/main`. Do not reuse an older base that
predates delivered CI/CD changes. Use the restricted module credential. Report
permission refusals without switching credentials or broadening access.
GitHub permits PR Update branch with the restricted module credential even
when it imports changed workflows. Do not use it to import owned CI/CD changes.
Fetch current `main`, create a new product branch, and reapply only product
changes instead.

Launch Claude Code from the module root. The project-local `Edit` deny rules
protect the whole-owned workflow/config files and Builds subtree while keeping
reads available. File rules cannot target JSON keys or instruction marker
ranges: these instructions and the shared guard protect the owned portions of
settings, instruction files and `.gitmodules`. Never install these denies in
machine-wide settings or work around them through another tool.
<!-- hexalith-cicd:end -->

<!-- bmad:context -->
<!-- Verified 2026-12-04 against 5ddb358. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## Hexalith.Agents

Hexalith.Agents implements event-sourced agent interactions and provider governance on .NET 11 (C# 15), Hexalith.EventStore, Blazor Fluent UI V5, and xUnit v3 (`Microsoft.Testing.Platform`).
Use `_bmad-output/planning-artifacts/architecture/architecture-agents-2026-06-23-2/ARCHITECTURE-SPINE.md` for design decisions and `_bmad-output/implementation-artifacts/sprint-status.yaml` for current story status.

## Policy

- Stay infrastructure-agnostic via `Hexalith.EventStore` and DAPR abstractions (`Dapr.Workflow` in `Hexalith.Agents.Server` is the only direct DAPR SDK dependency); never add direct database/ORM, cloud, or LLM provider SDK packages.
- Never re-implement capabilities owned by sibling Hexalith modules (`EventStore`, `FrontComposer`, `Conversations`, `Parties`, `Tenants`, `Memories`, `McpCli`); consume their public contracts/clients at the Server or UI boundary, and keep memory, tools, and MCP/CLI out of V1.
- Prefer simple, direct implementations over speculative abstractions or unrequested extensibility.
- Consult `https://docs.dapr.io/` and `https://learn.microsoft.com/` for DAPR, .NET, and Blazor APIs instead of guessing or relying on outdated framework patterns.

## Where things are

- Changing aggregates or Server orchestrators: read `_bmad-output/planning-artifacts/architecture/architecture-agents-2026-06-23-2/IMPLEMENTATION-CONVENTIONS.md` for pure-aggregate and fail-closed orchestrator rules.
- Checking `EXT-*` integration prerequisites or qualification state: read `_bmad-output/planning-artifacts/external-dependency-register.md`.

## Running and verifying

- Use the .NET SDK selected by `global.json` (11.0.100 with `latestPatch`).
- For Debug builds, follow "Build and test" in `CONTRIBUTING.md`. The published `hexalith-module prepare-build` checks direct dependencies against the parent's recorded revisions. Use a separate checkout at those revisions when the working copy must stay on upstream `main`.
- Run Debug builds and per-project tests with the documented `source_dotnet` wrapper. Regenerate its build environment after moving the checkout or changing a submodule pin. Release builds use NuGet packages.
- Never run solution-level `dotnet test` or legacy VSTest `--filter` (`global.json` selects `Microsoft.Testing.Platform`); run `dotnet test --project <path.csproj>` or invoke the built test `.dll` with single-dash `-class` / `-method` flags, using `--artifacts-path <fresh-dir>` when switching between source and package modes.
- `python3 references/Hexalith.Builds/check.py` requires Python >= 3.12 and a completely clean git tree, and covers Stages 1–3 only. Run `python3 scripts/check-built-packages.py` (from repo root after a Release package-mode build), `pwsh -NoProfile -File eng/verify-eventstore-package-floor.ps1`, `python3 -m unittest discover -s tests/tooling -p '*_test.py'`, and `node --test tests/tooling/pending_provider_storage_test.mjs` separately when packaging, EventStore floor, or tooling/storage changes.

## Conventions that differ from defaults

- For provider-catalog writes, authorize first, then validate caller-supplied `CorrelationId` / `IdempotencyKey` (only `null` is omitted; non-canonical ULIDs fail `ValidationFailed`), then check `SupportsScope("system", "provider-catalog")`, and dispatch only when supported.
- When copying an `AgentCommandIntent` during trusted admission, preserve its exact `Authority` object, identifiers, payload bytes, and existing metadata, adding only authenticated `trust:` entries; re-check `AgentAuthorityValidity` across awaits and fail closed while letting cancellation propagate.
- In query handlers and read orchestration, resolve callers via `IAgentAdministrationContextProvider.GetQueryContext()` (not `GetContext()`), bind tenant grants with `TenantAccessReadResult.BindCurrentActor(...)`, and verify embedded scope fields on every returned projection/stream rather than trusting read keys.
- Route context readiness, generation, and proposal regeneration through `GenerationCatalogRead` + `GenerationContext` — verify catalog readiness before calling `IConversationContextTokenMeasurer` on the exact serialized provider payload.

## Known pitfalls

- In `src/Hexalith.Agents.Server/Api/AgentsOperationEndpoints.cs`, read `X-Correlation-ID` and `Idempotency-Key` via `RawHeaderValue(...)` rather than bare `[FromHeader]` binding — empty or duplicate headers must fail validation instead of collapsing to `null`, and denials may echo `CorrelationId` only when it is a canonical ULID.
- Updating `Hexalith.Builds` or EventStore catalog pins can change transitive analyzer/assembly digests and fail `scripts/check-built-packages.py`; inspect the restored packages before updating `eng/consumer-executable-assets.json`.

<!-- /bmad:context -->
