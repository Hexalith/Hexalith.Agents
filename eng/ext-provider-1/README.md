# EXT-PROVIDER-1 owner qualification

The adapter and verifier are isolated qualification code. No Agents runtime
registration, Story 5.5 change, dependency commitment, live authorization,
allocator decision, or publication follows from this work.

## Run locally

From the repository root, using the SDK in `global.json`, Python 3, PowerShell
7 and the pinned direct dependencies in `CONTRIBUTING.md`:

```bash
run-with-temp pwsh -NoProfile -File ./eng/verify-ext-provider-1.ps1 \
  -Mode Local -ArtifactsPath /absolute/durable/new-ext-provider-local-directory
```

The command runs the Python owner-gate regressions, then uses the documented
source-mode Debug build environment and checks the native xUnit report for the
adapter and synthetic readiness fixtures. On success it retains a content-free
`ext-provider-1-result.json` labeled `SyntheticLocalFixtures`. This is local HTTP
wire, redaction, replay, recovery and readiness evidence. It does not establish
the public Agents contract, live compatibility, independent persistence or
production readiness.

## Live owner inputs

**Do not run Live on the candidate selection alone.** The Agents Runtime
Maintainer must accept the exact Agents revision, public contract baseline,
live harness, independently maintained receipt observer, effective route,
data-handling setup, independently observed frozen configuration, and controlled test tenants first. There are no accepted
live inputs committed here. The maintainer supplies the SHA-256 of the entire
accepted manifest through a trusted channel independent of that manifest.
A digest supplied by the manifest author or computed from an unreviewed
manifest is not acceptance.

Use a pristine checkout at the exact accepted commit with only direct
submodules initialized at their recorded pins. The verifier refuses ignored
build output and hidden tracked index flags, including skip-worktree and
assume-unchanged, in the root and each direct dependency. Use a fresh checkout. Keep the manifest, pinned owner inputs and
destination outside the Agents checkout. Stage all build and disposable
outputs inside the private `TMPDIR`.

```bash
run-with-temp pwsh -NoProfile -File ./eng/verify-ext-provider-1.ps1 \
  -Mode Live -LiveManifest "$EXT_PROVIDER_LIVE_MANIFEST" \
  -AcceptedManifestSha256 "$EXT_PROVIDER_OWNER_ACCEPTED_SHA256" \
  -ArtifactsPath "$EXT_PROVIDER_ARTIFACTS"
```

The owner manifest's exact object shapes are below. No property takes a
credential, private URL, prompt, completion or raw error. Artifact paths are
relative to the manifest's directory, where the runner reads and snapshots
the exact accepted bytes. All hashes are lowercase hexadecimal SHA-256 and
commits are full lowercase Git object IDs.

| Object | Exact fields |
| --- | --- |
| Root | `schema: 1`, `dependency: "EXT-PROVIDER-1"`, `purpose: "AcceptedLiveQualification"`, `repository: "Hexalith/Hexalith.Agents"`, `agentsCommit`, `issuedAt`, `expiresAt`, `contract`, `runner`, `observer`, `preflight`, `route`, `tenants`. Use UTC timestamps (optional fractional seconds, up to six digits) with an explicit acceptance expiry within the independently verified policy freeze. |
| Contract | `repository`, `commit`, `artifact`. Independently published immutable Agents public contract source identity and reviewed JSON baseline. |
| Artifact pin | `path`, `sha256`. Used for the contract artifact, Python contract runner, independent Python observer and accepted independent preflight observation. |
| Route | `model`, `upstreamProvider`, `endpoint`, `maxApplicationAttempts`, `allowModelFallback`, `mixedModel`, `logContent`, `requireZdr`, `requireNoTraining`, `retentionDays`, `processingRegions`, `contractReferenceSha256`, `capabilityVersion`, `pricingVersion`, `dataHandlingVersion`, `contextLimit`, `maxOutputTokens`, `requestByteLimit`, `timeoutMilliseconds`, `maxChargeUsd`. Use a catalog model, a single allowed upstream, the fixed chat endpoint, one attempt, fallback/mixed-model/content logging disabled, and accepted handling terms. The combined context and output limits are positive 32-bit integers, and output is smaller than context. The request byte limit is at most 1 MiB and timeout at most 240,000 ms. USD is a positive decimal string with at most 25 characters. Retention days are a nonnegative 32-bit integer and must be zero when zero retention is required. |
| Each of two tenants | `tenantId`, `teamId`, `projectId`, `environmentId`, `submissionKeyId`, `pricePlan`, `catalogVersion`, `organizationDirectiveVersion`, `projectDirectiveVersion`, `environmentDirectiveVersion`, `keyDirectiveVersion`, `acceptedDataHandlingVersion`, `submissionCredentialEnv`, `observerCredentialEnv`. Optional Directives levels use JSON null. Secrets go only in distinct `EXT_PROVIDER_*` environment entries. |

The baseline JSON has exactly `kind: "AuthoritativeAgentsPublicContract"`,
`repository`, `commit`, `readinessSchema` and `preparedAttemptSchema`. The two
schema objects come from the independently pinned public contract, not the
adapter's enums or its local fixture. The `readinessSchema.properties` inventory
must contain exactly the normalized public field names below. The maintainer reviews both
executable inputs and their dependencies before giving the acceptance digest.
Scripts are standalone or use separately pinned owner components that the
maintainer has also reviewed. They must not update the accepted checkout.
The script protocol is provisional until the real public contract and those
owner-reviewed executable inputs have been accepted.

Provision Directives externally. Set `routing.maxApplicationAttempts` to 1,
`routing.allowModelFallback` to false, pin singleton `allowedModels` and
`allowedProviders` at the effective account levels, disable mixed model and
gateway content logging, and enforce the accepted limits and data terms.
Chat request fields cannot select the actual upstream. Verify the effective
configuration for both teams and pin its versions before acceptance. A project
key alone does not isolate a tenant from the rest of the same team's usage.
Use separate teams and distinct deployment and observer credentials. The
vendor's [routing controls](https://www.inferencebureau.com/docs/routing),
[Directives](https://www.inferencebureau.com/docs/directives),
[usage lookup](https://www.inferencebureau.com/docs/api/usage) and
[receipt fields](https://www.inferencebureau.com/docs/api/requests) describe
these boundaries.

### Independent route preflight

The pinned preflight JSON comes from an independent read of effective vendor
Directives and applicable data-handling terms for both submission scopes. It
has exactly `kind: "IndependentEffectiveDirectivesWithControlledFreeze"`,
`observedAt`, `freezeStartsAt`, `freezeExpiresAt`, `freezeId` and `teams`.
The controlled freeze must start before or at observation. The observation
must exist before or at approval, and the freeze must protect the exact
configuration until at least approval expiry. `teams` is keyed by the two
declared vendor team IDs. Each value has:

- `scope` with `projectId`, `environmentId` and `submissionKeyId`, and
  `receiptRoute` with the exact receipt route and directive versions described below.
- `allowedModels` and `allowedProviders` as exact singleton arrays,
  `maxApplicationAttempts` as 1, and `allowModelFallback`, `mixedModel` and
  `logContent` as false.
- The observed `contextLimit`, `maxOutputTokens`, `maxChargeUsd`,
  `contractReferenceSha256`, `retentionDays` and `processingRegions`
  matching the accepted envelope.

The independent operator must establish and control the freeze for all
effective levels and prevent policy changes or key rotation throughout the
run. A configuration snapshot or a later correct receipt alone does not stop
drift before a POST. If Inference Bureau and the controlled account cannot
provide that non-drift guarantee, no Live qualification is possible. The
adapter's pre-claim credential resolver is offline and may not query the vendor.

## Live harness and evidence

Both Python executables receive `--agents-root`, `--accepted-manifest`,
`--public-baseline`, `--independent-preflight`, `--run-nonce` and
`--run-started-at`. They run in separate private workspaces and emit a
single bounded JSON object on standard output through an anonymous handle.
Standard error is discarded. There are no shared observation files or
pre-existing results to reuse. The verifier caps each child by the remaining
acceptance window. The runner receives only the two named submission
credentials. The observer receives only the two named observer credentials.
The observer reads the two exact original `attemptId` and `receiptId` locator
pairs from standard input, not the runner's verdict or metering evidence.
It must make direct read-only usage and receipt calls to the accepted vendor
accounts and independently prove that tenant B cannot read the original
tenant A session or receipt. It never submits generation.

- The runner emits `runNonce`, `readiness`, `attempts`, `lostAttempt` and
  `freshAttempt`. It must project the actual authoritative readiness
  observations into the closed safe shape, not produce an attestation that
  ideal cases passed. Each normalized observation has `operationalState`,
  `callability`, `reasonCode`, `capabilityVersion`,
  `currentDataHandlingVersion`, `inForceDataHandlingVersion`,
  `graceExpiresAt`, `observedAt`, `validUntil`, and `freshness`. Normalize
  an absent optional field to null. Freshness has `basis` (`ValidityWindow`),
  `evaluatedAt`, `validUntil`, `expectedRevision` and `observedRevision`
  (both revisions null for this basis). Preserve UTC timestamps and source
  version values. Missing and foreign cases must not reveal scoped timestamps
  or versions. The validator checks timestamps, applicable capability and
  handling versions, grace and safe triples. Extra fields fail closed.
- Report `posts`, `outcome`, `output`, `usage` and `capacity` for every
  prepared-attempt case. The exact case names and expectations are in
  `READINESS` and `LIVE_ATTEMPTS` in [verify.py](verify.py). The lost-response
  exercise must drop the whole response after completion and actually
  restart the adapter host. The counter must distinguish upstream execution
  from client HTTP submission. `post-idempotency-window-synthetic-policy-clock`
  is a controlled synthetic policy-clock case, not evidence that a real
  vendor request was independently observed aging past the idempotency window.
- Each fresh/lost trace contains `attemptId`, `receiptId`, `meteringDigest`,
  `wireIdempotencyKey`, `wireSession` and `adapterInstances`. The ID is the
  canonical 64-character lowercase hexadecimal attempt identity. The
  metering digest joins the runner's verified metering to independently read
  vendor metering. Compute it from a UTF-8 compact JSON array with four integer
  fields in order (input, output, reasoning, cached counts), followed by an
  invariant normalized decimal USD string (no exponent, no trailing
  fractional zeroes, zero as `"0"`). Do not hash prompts, output, or
  credentials into this evidence.
- The observer emits `runNonce`, `lostAttempt`, `freshAttempt` and
  `foreignTeamDenial`. For each attempt it emits `session`, `receiptId`,
  `meteringDigest`, `teamId`, `executions`, `usageRows`, `receiptAttempts`,
  `settled`, `route`, `scope`, `createdAt` and `completedAt`. Times must
  come from the matching vendor evidence and fall inside this verifier run.
  Scope has the submission `projectId`, `environmentId` and
  `submissionKeyId`. Route has `endpoint` (receipt spelling), `model`,
  `provider`, `routingMode`, `pricePlan`, `catalogVersion`, `requireZdr`,
  `requireNoTraining`, `organization`, `project`, `environment` and `key`.
  Denial has `usageRows`, `receiptDenied`, `teamId`, `session` and
  `receiptId`. The last two must match the exact tenant A lost-response
  locators exercised from tenant B. Two independently matching receipts are
  required, for ordinary success in tenant B and lost-response success in
  tenant A.

The retained success artifact reports mode, exact provenance, verified and
synthetic case names, and receipt observation digests and counts. It contains
no raw provider material, locators, credentials, or content-bearing diagnostics.
The command never updates the dependency register.
