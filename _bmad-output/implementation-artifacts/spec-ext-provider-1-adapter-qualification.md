---
title: 'EXT-PROVIDER-1 adapter and qualification verifier'
type: 'feature'
created: '2026-12-03'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: '0b2bf7554d3bbbb620b7a6912e9c7f8922e8501d'
context:
  - '{project-root}/AGENTS.md'
  - '{project-root}/references/Hexalith.AI.Tools/hexalith-llm-instructions.md'
  - '{project-root}/CONTRIBUTING.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Inference Bureau is accepted for qualification, but Agents has no adapter or executable evidence for the public readiness and prepared-attempt contracts.

**Approach:** Build an isolated Agents-owned HTTP adapter and a fail-closed owner verifier. Keep qualification separate from the Agents runtime.

## Boundaries & Constraints

**Always:** Use one pinned model and upstream route, one upstream attempt, and no fallback. Keep credentials, raw errors, request and result content inside the transient transport boundary. Use `AttemptId` verbatim as the Provider key and session ID. Bind each submission to the authorized prepared descriptor, including tenant, route, capability, pricing, data-handling versions, limits, timeout, fingerprint, and admission. Recover by read-only session lookup and exact receipt, never by submitting again. Treat missing, ambiguous, or mismatched evidence as `Indeterminate`. Do not infer no usage or release capacity from ambiguous lookup.

**Never:** Change Story 5.5 or existing DI, expose a route, persist Agents state in the adapter, add agent-framework orchestration, publish a version, or advance the register status. Do not send live requests under an unaccepted target. An adapter-local fixture is not the authoritative Agents readiness contract.

## I/O & Edge-Case Matrix

| Scenario | Expected behavior |
| --- | --- |
| First authorized attempt | One bounded POST for the exact prepared request using fresh, single-use dispatch authority issued outside the adapter. Changed, stale, unauthorized, or cross-tenant inputs fail before Provider I/O. |
| Lost response and process restart | Read-only lookup by the original tenant and `AttemptId`, followed by the matching receipt. Recover safe outcome and usage, not output bytes. Repeat/concurrent recovery makes no new generation call. |
| Missing, ambiguous, malformed, or in-progress outcome at the recovery deadline | Report `Indeterminate`, with no new POST, inferred zero usage, or inferred closure. |
| Public readiness fixtures | Check ready, callable degraded, and fail-closed invalid cases, including freshness, versions, tenant isolation, and redaction. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Agents.Server/Ports/IAgentGenerationProvider.cs` is a legacy generation-only port. Its input lacks the trusted prepared identity and tenant binding needed here. Leave it and `src/Hexalith.Agents.Server/Composition/AgentDomainHostComposition.cs` unchanged.
- `_bmad-output/planning-artifacts/external-dependency-register.md` defines the candidate, status rules, and retry exclusions. The launch readiness register and architecture AD-9/10/13/21 define the compatibility baseline.
- `ProviderReadinessResult` and the public prepared-attempt contract are not present in the checkout. The verifier must distinguish a local fixture from a pinned, independently supplied public baseline. Refuse Live mode before transport if the latter is absent.
- Inference Bureau usage access spans a vendor team. Test with separate vendor teams or an equivalent independently enforced access boundary, not just distinct project keys.

## Tasks & Acceptance

**Execution**

- [x] `src/Hexalith.Agents.Server/Ports/InferenceBureau/` — add the isolated typed HTTP seam, first-dispatch validation, tenant-scoped credential resolution, read-only usage/receipt lookup, and safe outcome mapping. Do not implement the incomplete legacy port or add a runtime registration.
- [x] `test/Hexalith.Agents.Server.Tests/InferenceBureau/` — test wire keys, changed descriptors, redaction, ambiguous/duplicate receipts, cross-tenant input, stale dispatch, and new-instance recovery over a deterministic HTTP fixture.
- [x] `eng/verify-ext-provider-1.ps1` and `eng/ext-provider-1/` — deliver an owner runner and manifest documentation. Require exact clean accepted target, contract baseline, pinned route and data-handling setup, independently observable receipt evidence, and a retained safe result. Reject missing or skipped cases. Keep local evidence distinct from Live.

**Acceptance Criteria**

- Given an upstream success with a lost response, when a new adapter instance recovers by the original `AttemptId`, then it returns the verified outcome and usage with one total upstream execution and no recovery POST.
- Given a stale or changed descriptor, mismatch, or an unknown outcome, when the adapter handles it, then it fails closed without a second execution, unsafe diagnostic, or an inferred billing or capacity decision.
- Given absent, unaccepted, or mismatched live inputs, when the owner command runs, then it exits nonzero before Provider transport. Given accepted exact live inputs, it reports success only after every required readiness, prepared-attempt, and recovery case passes.

## Implementation Notes

- Implemented the internal fixed-origin adapter and versioned HMAC request binding without production registration. The synthetic authority persists no production state. The reviewed Local verifier passed 55 adapter cases, 16 synthetic readiness cases, and 10 offline owner-gate regressions. Live without the independent acceptance and manifest refused before transport. No Live evidence or public baseline was inferred from Local.
- The broader Server run on the earlier adapter revision recorded 2,856 passes, no skips, and one timeout in the existing whole-repository package-version authority check. The final focused run covered the review fixes. The register entry point now shows the independent manifest digest argument. The selection, date, and `Uncommitted` status were preserved.

## Spec Change Log

## Review Triage Log

| Lens and finding | Verdict | Evidence and disposition |
| --- | --- | --- |
| Blind and edge — register invocation | Medium | The draft omitted the independently accepted manifest digest argument. The register now shows the delivered entry point while the official command remains unaccepted. |
| Blind — configuration drift | High | A manifest describes the intended configuration, not the current effective Directives. Require independent preflight and an owner-controlled policy freeze. A changed receipt still rejects. |
| Blind — expiry during child run | High | The fixed timeout can outlive an accepted window. Bound dispatch execution by remaining acceptance. |
| Blind — readiness self-attestation | High | Three string values plus `validatedPublicBaseline` can omit the public evidence fields. Require actual sanitized contract observations. |
| Blind — data-handling grace | Medium | One version cannot bind both current and in-force policy under AD-13. Preserve their exact identities and the optional grace end. |
| Blind — receipt freshness | High | A shared nonce is not present at the vendor. Correlate fresh and lost-response receipts with the actual verification run. |
| Blind and edge — observer evidence isolation | High | Shared scratch exposed the runner's raw result and expected output path. Use separately prepared input/output space and refuse inherited evidence. |
| Blind and edge — receipt scope | High | The receipt gate used team and policy versions but not the full project, environment and submission key. Verify those identifiers and tie denial to the original locators. |
| Blind — expiry case provenance | Medium | A named live scenario alone does not demonstrate the vendor retention window elapsed. Treat injected-clock evidence as synthetic. |
| Blind and edge — fresh output identity | High | Matching the header and receipt did not link the response body's generation to the receipt. Confirm generation and finish reason before output handoff. |
| Blind and edge — abandoned credential | Medium | When `WaitAsync` cancels before the resolver's task, there is no `using` assignment to zero the late digest key. Dispose any late result. |
| Blind — credential source before claim | Medium | The source was not explicitly an offline provisioner and can run before the claim. Make this boundary explicit and leave credentialed Provider calls behind the claim. |
| Blind — process restart | False for Local claims | Local tests use a second adapter instance with externally held fixture authority, and are not represented as a separate-process recovery or durable owner proof. The actual restart remains required in Live. |
| Edge — exact checkout files | High | Porcelain alone misses locally hidden tracked edits. Reject hidden index flags in the root and direct dependencies. |
| Edge — inconsistent charge | Medium | Two matching envelopes can each contain an internally inconsistent total. Verify the sum against the stated components. |
| Edge — future terminal evidence | Medium | Agreement on time fields does not establish that the work already ended. Bound terminal timestamps by the trusted clock. |
| Edge — manifest route bounds | Medium | Manifest bounds admitted values the adapter would reject. Align the model grammar and integer envelope. |
| Verification — duplicate JSON test | Medium | Empty malformed data also fails without duplicate checking. Use contradictory fields in an otherwise valid row. |
| Verification — delayed usage settlement | Medium | Terminal or permanently pending fixtures do not detect a broken polling loop. Add a pending-to-settled case with one total POST. |
| Verification — uncollected Python tests | Medium | The documented Local command did not exercise these tests. Include them in the owner verification path. |
| Verification — positive offline orchestration | Medium | Direct proof-validator tests do not exercise child inputs or distinct credentials. Add an accepted-input offline process test without Provider calls. |

## Verification

- Run the focused Server test project individually using the documented `source_dotnet` Debug setup and `--fail-skips on`.
- Run the verifier locally against its fixture and confirm Live mode refuses missing authoritative inputs without making Provider calls. No live owner run is authorized yet.
