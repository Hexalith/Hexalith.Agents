---
title: "Story 5.28 Owner Wire-Vector And Identity Contract-Vector Confirmation"
story: "5.28"
date: "2027-01-02"
status: "offline-vector-confirmation-only"
qualification_impact: "none"
---

# Story 5.28 Owner Wire-Vector And Identity Contract-Vector Confirmation

**2027-01-02 · Offline contract-vector confirmation only · Zero live availability or launch qualification (`C5`).**

This record delivers `Hexalith.Agents`' unblocked offline owner-prerequisite vector returns for:

1. **`Hexalith.Platform` Story `12.5` (`EXT-SECRETS-BASE-1`)** — deterministic wire-vector confirmation of `SoloOperatorV1` RFC 8785 manifest canonicalization and HMAC-SHA-256 (`M1`–`M6`) plus `TrustedEnvelope` identity/delivery framing and `CanonicalAndTagDigest` replay parity against Agents' `TrustedEnvelopeReplayAggregate` (`D1`–`D3`).
2. **`Hexalith.Parties` Story `13` (`EXT-PARTIES-IDENTITY-1`)** — deterministic offline certification of Agents' side of Branch B `PartyId` derivation, Cases 1–2 assignment/legacy-ID refusal/create-only provisioning retries/post-provisioning mutation refusal/same-tenant membership request validation, and all 41 Case 6 AD-8 configuration and runtime action decision vectors.

---

## 1. Platform Story 12.5 (`EXT-SECRETS-BASE-1`) Verified Pinned Digests

Inspected immutable commit in `Hexalith.Platform`: `3bfe61806006ffb907b5b9c7d316111f5bdb865a` (merging Story `12.5` commit `f82b0a1c53e9224183223114d0c526cfff5d5687`).

### Verified Platform Artifact SHA-256 Digests

| Artifact (`Hexalith.Platform` @ `3bfe61806006ffb907b5b9c7d316111f5bdb865a`) | Verified SHA-256 | Notes |
| --- | --- | --- |
| `eng/ext-secrets-base-1/synthetic/cases.json` | `a404dc776b8ce2a6e4b2fd98e7440fe11771869fbc30a8f9b897a757a6e19a7a` | 131 cases (`D1`–`D3`, `K1`–`K4`, `M1`–`M6`, `P1`–`P5`, `S1`–`S2`) |
| `eng/ext-secrets-base-1/synthetic/installation.json` (raw file) | `12cbd2574255fa55bac8fc3ece9bd51f14ff114015ca4627aa4a3398703a793f` | Pins `vectors` and all 32 `manifestVectors` |
| `eng/ext-secrets-base-1/synthetic/installation.json` → `"vectors"` pin | `ddfb9cefd2800c0f08d25c23b28b9c654c4d6b05ce892756cb752c0eb2fa7bb5` | Pinned wire-vector set digest |
| `eng/ext-secrets-base-1/offline-pins.json` | `5fe83e844f5ffab6ae0858d6940c414849623e3a6f88bc79ee6a1a7a161606c2` | Matches synthetic manifest and cases pin |
| `eng/ext-secrets-base-1/README.md` | `788214a3cbcc39c6039db656c2cdcfb37f017a35f62ae910f4eae3e509a31952` | Owner service protocol |
| `src/Hexalith.Platform.Custody/ReleaseManifestCodec.cs` | `8608d1039fa98537289e98a26889bb2825fbc8c0a4ce86a48a2202de8ff9c80c` | RFC 8785 + strict AD-17 manifest framing |
| `src/Hexalith.Platform.Custody/TrustedEnvelopeCodec.cs` | `6c6010b914fb315cd66108cc6d711cdd92235f70b0fa1245ffc02abd3f236780` | 21 fixed + tuple + 4 trailing + presence-free `UtcTicks` suffix |
| `src/Hexalith.Platform.Custody/TrustedEnvelopeReplayVerifier.cs` | `be05c042fc5dceba36f7d059a606e43166ca68bbf8f5fe281ccd8ad13fc0c224` | Uppercase `SHA-256(deliveryBytes \|\| rawTag)` digest |
| `eng/ext-secrets-base-1/Verifier/AdapterProbe.cs` | `03b0793893478c922deeecf97bd38cbf01028040b21fc793f113bb7e55408504` | `D1`–`D3` / `M1`–`M6` harness probe |
| `eng/ext-secrets-base-1/Tests/OfflineServices.cs` | `d170c44e92da51491cf9e529eba0e9794704e3437527335864d4f5716be4f7dd` | Synthetic key and manifest/envelope generators |

### Confirmed Platform 12.5 `manifestVectors` (All 32 Entries)

All 32 UTF-8 manifest documents match `installation.json` byte-for-byte under synthetic key `0x00..0x1F` (`system/ReleaseManifest`, native version `17`) and Platform's `SHA-256("key-canary-932" + path + "17")` wrong-scope keys:

- **`M1.canonical.A`** canonical lowercase HMAC-SHA-256: `2961168e356831f4d058ea45ad0b25ba29607909df38ef2a0ec5651337096c4c`
- **`M2.unicode.A`** canonical lowercase HMAC-SHA-256 (preserving `"HmacTag":"nested"` and `"Outcome":"café😀"`): `bbf001f613e5bb08cf29082382df7150a1e99a2bcd53e79a787375c40bff4cee`
- **Platform 12.3 independent Node.js UTF-16/binary64 vector** lowercase HMAC-SHA-256: `3b6fb10f1fc33827ea60eb02568cd42128157a26678ce1247efc80c38c510fad`
- **`HmacTag` parser-casing note:** All canonical `SoloOperatorV1` manifest emitters produce lowercase 64-character hex (`Convert.ToHexStringLower`), while pinned Platform `ReleaseManifestCodec.TryRead` (`8608d103...`) decodes 64-character `HmacTag` via `Convert.FromHexString` (accepting ASCII hex case-insensitively before constant-time 32-byte comparison). Agents' parity codec matches `ReleaseManifestCodec.TryRead` verbatim; Story `5.5` and Platform should keep lowercase canonical emission and coordinate if lowercase-only verification is tightened later.

| Case ID | Verified UTF-8 Document SHA-256 | Confirmed Offline Wire Outcome |
| --- | --- | --- |
| `M1.canonical.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Accepted (`2961168e...`) |
| `M1.reordered.A` | `7bcbf64c54c52f3f2bee46c57048e7df7a7f457cdefd4ad193e4ff80877e45c4` | Accepted (`2961168e...`, identical canonical bytes) |
| `M2.unicode.A` | `3a8988e2cc09291258256b46bf1658245922f682fe7605fcce3fde79d4dec56f` | Accepted (`bbf001f6...`, nested `HmacTag` preserved) |
| `M2.outcome.A` | `97e67b5cfd67f6b9f80d5fe8dc3a9e21405272b6c95691cd29ea2aea9e30ba78` | Rejected (tampered `Outcome`) |
| `M2.order.A` | `e29e3486d046a2527c79fb5fce352992cc88e052d1e8277976592a7a7a77f534` | Rejected (reordered `AffectedEvaluations`) |
| `M2.first.A` | `a672461c18ad034da542290e59ca322c352f8aa703bb15a6493ec1fe0a516858` | Rejected (flipped first tag byte) |
| `M2.last.A` | `27d7ec2f55ed29ddd7246a2cd8a2bf15b0104c936fccbbf38fd0f50e161a2c76` | Rejected (flipped last tag byte) |
| `M2.extra.A` | `65a712b7f8958df081c34dd9bb898e2ad7491be4ade56e47a8f0335bd6c08772` | Rejected (unsigned extra field) |
| `M3.missing.A` | `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855` | Rejected (empty input) |
| `M3.invalid.A` | `021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96` | Rejected (malformed JSON) |
| `M3.duplicate.A` | `062a5e88ee420a87996b93e0cdb1deb01eeafa2d33801ab14dc2c413002b49d8` | Rejected (duplicate root `HmacTag`) |
| `M3.omission.A` | `b16bf160a849dcc98b64970f075e681f9d7bc39f6718dfd4c3dcaae4d7538a7c` | Rejected (omitted `ReleaseProfile`) |
| `M3.noTag.A` | `ff8274b3f600588105e9ea786de7a36f61c2710104ce837dd37aeeba3f3a30cd` | Rejected (missing `HmacTag`) |
| `M3.short.A` | `3a012e96624d6552f82ab2e97803f7be63a86967da28c3a694081142c26047e9` | Rejected (62-char short `HmacTag`) |
| `M3.malformed.A` | `8c7d302311160ed308b6e53a8ef23c733d55c496786864271086ea9d12ad6359` | Rejected (non-hex `HmacTag`) |
| `M4.unknown.A` | `b0166e240b856ebb2bbdb73a409bae543b714420da1d91696345764e3b15655d` | Rejected (unknown `DigestKeyVersion`) |
| `M4.tenantA.A` | `cdeaf862e8a035657cb9f048e3c67dba74a9fa1b069054d1d8aea524705b78fb` | Rejected (wrong key: `A/ContentDigest`) |
| `M4.tenantB.A` | `23b3a478b063e114f4cbb76419f2da1f74e0d5d33cd295b8560888a4ab0f577a` | Rejected (wrong key: `B/ContentDigest`) |
| `M4.observation.A` | `7f58862f3b7c3b7ff32ba4e7d3a049fc4e8477238394ef8824856e15fcd201d2` | Rejected (wrong key: `system/SecurityObservation`) |
| `M4.envelope.A` | `eeba06a8b25f47e351f152c2d525c6cf37aa076d12f0d84912844579f7d3f7a8` | Rejected (wrong key: `A/TrustedEnvelope`) |
| `M4.digest.A` | `cdeaf862e8a035657cb9f048e3c67dba74a9fa1b069054d1d8aea524705b78fb` | Rejected (wrong key: `A/ContentDigest`) |
| `M4.private.A` | `8dfd0f746bb11111ab84dae9f381436391b1a3b55ca90b6ab437e80522103585` | Rejected (wrong key: `system/PrivateOwnerOperation`) |
| `M4.export.A` | `78fd4bfe62fd767d8ebf450cafdf7cc505f518153521155a879b28374f8c070d` | Rejected (wrong key: `system/Export`) |
| `M4.wrongBinding.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A`; rejected under substituted `SecurityObservation` key |
| `M5.profile.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim (runtime profile/key faults out of scope) |
| `M5.changedProfile.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |
| `M5.before.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |
| `M5.expiry.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |
| `M5.revoked.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |
| `M5.drift.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |
| `M5.unbound.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |
| `M6.failure.A` | `43c445087561d2667c8355261ce147b809444dfa7566f50d496e416cbbf79625` | Reuses `M1.canonical.A` bytes verbatim |

### Confirmed Platform 12.5 `TrustedEnvelope` (`D1`–`D3`) And Replay Vectors

- **Baseline `Start` (`2026-12-27T12:00:00Z`, +300s, `IdempotencyTuple = ["first", "é😀"]`, nonce `"independent"`, key `fixture-1`/native `17`):**
  - Lowercase HMAC-SHA-256 delivery tag: `311f4d38d448f25ed4a096c710160fd754cc0c8fd522a9ad07a85eedfef73e42`
  - Uppercase `CanonicalAndTagDigest`: `4406E607900E2D301B8733C0C2C65BD72EE9D6F19CC6C81615364CDD4D08E1E6`
  - Replay stream identity (`TrustedEnvelopeReplayIdentity.Create("issuer", "independent")`): `e379e2869b3ce2619aa50a66cf812c3acb4082af95baeb3f98389a3f6d294fcc`
- **Swapped `IdempotencyTuple` (`["é😀", "first"]`):**
  - Lowercase delivery tag: `64850f9968782a7a6bdbb96b606fd3b7d1b4e58ed47217bd623e5ef81c1a820c`
  - Uppercase `CanonicalAndTagDigest`: `0C6AC92434CB28E3691881092A662FC8625D6F6158B981C1047269A26DE2C348`
- **Rotated `D3` redispatch (+10s, +300s, nonce `"redispatch-nonce"`, key `fixture-2`/native `24`):**
  - Lowercase delivery tag: `fbe76ea177d459913432032f7d7c3db74b3ed2dce2d3122d2156fe92fda56f57`
  - Uppercase `CanonicalAndTagDigest`: `EEBACD6B666BCFED07545928CB43A198D6D0834EFA5EBE659E0DCF028471A12A`
- **Replay aggregate parity (`TrustedEnvelopeReplayAggregate.ProcessAsync`):**
  - Empty stream emits one `TrustedEnvelopeFirstSeen` preserving exact uppercase `CanonicalAndTagDigest` and 604800-second UTC retention.
  - Exact retry across event-replayed and snapshot-recovered histories returns zero-event `DomainResult.NoOp()`.
  - Nonce reuse with altered `TargetTenantId`, `LogicalCommandId`, `SigningKeyVersion`, or `CanonicalAndTagDigest` (including swapped `IdempotencyTuple`, 1-tick expiry change, flipped tag, or lowercase digest casing) returns `TrustedEnvelopeReplayRejected("ReplayConflict")`.

Agents test authorities:

- `test/Hexalith.Agents.Tests/ContractVectors/SoloOperatorManifestVectorCodec.cs`
- `test/Hexalith.Agents.Tests/ContractVectors/PlatformSecretsManifestVectorTests.cs`
- `test/Hexalith.Agents.Tests/ContractVectors/TrustedEnvelopeVectorInput.cs`
- `test/Hexalith.Agents.Tests/ContractVectors/TrustedEnvelopeVectorCodec.cs`
- `test/Hexalith.Agents.Tests/ContractVectors/PlatformSecretsEnvelopeWireVectorTests.cs`

---

## 2. Parties Story 13 (`EXT-PARTIES-IDENTITY-1`) Verified Pinned Digests

Inspected immutable commit in `Hexalith.Parties`: `81df6015065463d74d103a76fb04a4fafe7d24cd` (recording Story `13` development acceptance `2b28004a5748e322a01f393fb1712a03d39e4f7f` over `7fd6c173cb9dc71ece5cac4cc423574352375971`).

### Verified Parties Artifact SHA-256 Digests

| Artifact (`Hexalith.Parties` @ `81df6015065463d74d103a76fb04a4fafe7d24cd`) | Verified SHA-256 | Notes |
| --- | --- | --- |
| `eng/installed-identity/cases.json` | `935b4f62e7dca0acd8f3a47e4cf2fb9b4072cc7bbf926037db053eb5b34ee27d` | 7 scenarios including Cases 1–2 and Case 6 (41 AD-8 vectors) |
| `eng/installed-identity/scenarios.py` | `1d48ac05e2b180f87421a67ea1dd5ce250c0cd8633079b0a9fccef94148d29fa` | Branch B derivation, Cases 1–7 plan, and Case 6 AD-8 oracle |
| `eng/installed-identity/owner-contract.md` | `0f95b16ece63c2d7140f11d99b84de0cd7c7069ad7a50478aa204ec5035dee9f` | Owner service exchange protocol |
| `eng/installed-identity` (`gate.FILES` map digest) | `822acb59f2bd50b383ef1c7613d80d1949776869def01797c94ffb38f0ccc6f1` | Exact sorted map digest over `verify.py`, `gate.py`, `scenarios.py`, `Probe.cs`, `GatewayTrace.cs`, `build.sh`, `cases.json` |

### Confirmed Branch B Derivation, Cases 1–2, And Case 6 (41 AD-8 Vectors)

- **Branch B `PartyId` derivation** (`"0000000000"` + 16 Crockford Base32 chars of big-endian top 80 SHA-256 bits of UTF-8 `"hexalith-agent-party-v1\0" + TenantId + "\0" + AgentId`):
  - `("tenant-a", "01HX0000000000000000000001")` → `0000000000TXYDY097JGTSDVEX` (`CreationFingerprint` `7be3b510fb27def0b3e02e22ee73c80ed262ce20bcbb481ec43f3c9bd03580d8`)
  - `("tenant-b", "01HX0000000000000000000001")` → `0000000000T5XCJN74D4TBDG0Y` (`CreationFingerprint` `664d844b16f6f8d1733a3ba87245a655cad0554677dde2059f63212317b8b881`)
  - `("tenant-a", "01HX0000000000000000000002")` → `00000000003GG6A4V84316WHYP`
- **Cases 1–2 confirmed across `tenant-a` and `tenant-b`:**
  - `operator-enable` → `Assigned` with exact Branch B `PartyId`; `unauthorized-enable`, `second-assignment`, `link`, `replace`, legacy `"agent-{AgentId}"` across all five paths, `membership-tenant`, and `membership-id` → `Denied`.
  - `lost-ack` and `simultaneous` exact retries preserve original receipt (`ProvisioningRevision = 4`) with a single created identity.
  - `changed` (`CreationFingerprint`), `changed-logical` (`LogicalId`), `changed-time` (`CreatedAt`), and `occupied` (occupied unmarked Organization) → `Conflict`.
  - Agents-side membership request admits only the exact same-tenant tuple `(TenantId, Branch B PartyId, ParticipantType = AiAgent, ParticipantRole = Member)` → `Joined`.
- **Case 6 AD-8 41-vector certification:**
  - All 41 Parties Story `13` Case 6 vectors (`configure` + 9 runtime actions `call`, `discovery`, `edit`, `regeneration`, `approval`, `rejection`, `abandonment`, `recheck`, `audit`, `configure-organization`/`-uncertain`/`-unavailable`, `approval-organization`/`-uncertain`/`-unavailable`/`-organization-peer`, `single`, `facilitator-only`, `requester-alias-peer`, 3 sources × 5 flags, 3 actor exclusions × alias/unrelated) reproduce Parties Story `13`'s exact `(decision, contributions[])` verdicts without short-circuiting candidate evaluation.
  - Missing, uncertain, unavailable, inactive, restricted, erasing/erased, foreign-tenant, wrong-party, wrong-contract-version, or unbound-actor candidate evidence fails closed as `ApproverPartyInvalid(Unavailable)` with all-false contributions.

**Retained Story 12 consumer example vs. certified AD-8 authority:**

- `tests/identity/PredefinedApproverExample.cs` is retained **untouched** so `Hexalith.Parties`'s Story `12` consumer harness (`tests/current-bindings/verify.sh`) continues working without drift.
- Agents' compiled offline test suite under `test/Hexalith.Agents.Tests/ContractVectors/` (`PartiesAd8ContractVectorTests.cs` + `PartiesApproverDecisionEvaluator.cs`, alongside `PartiesBranchBIdentityContract.cs`, `PartiesProvisioningIntentVector.cs`, `PartiesTenantIdentityVectorState.cs`, and `PartiesIdentityContractVectorTests.cs`) is Agents' **certified AD-8 and Branch B identity vector authority**.

---

## 3. Explicit Out-Of-Scope Boundary And Preserved Gates

This offline vector confirmation satisfies Agents' wire and contract-vector return prerequisites only. It grants **no** dependency commitment, **no** Level 4 availability, and **no** launch qualification (`C3`, `C5`).

### Preserved Unchanged

- **Production runtime code and guards:** Zero edits to `src/`, zero new Server consumer routes, and zero weakening of `CommittedAgentDependencyAvailability`, global 4-record `AgentDependencyAvailabilityFilter`, `AgentLaunchReadinessPolicy`, `AgentReadinessView` (`OperationGateMatrixVersion = 8`), `PartiesAgentPartyDirectory`, `UnavailableProviderSecretReferenceObserver`, `UnavailableAgentTrustedCommandAdmission`, or `UnavailableCurrentApproverEvidenceSource`.
- **Solution, packages, and submodule pins:** Solution project set, NuGet package references, and submodule pins (`Hexalith.Parties 4.2.1` / `eb242e26` and `Hexalith.Platform 39bd1513`) remain untouched.
- **Retained consumer example:** `tests/identity/PredefinedApproverExample.cs` remains byte-for-byte unchanged.
- **Planning and release gates:** Story `5.26` remains blocked (`after = [2, 23, 24, 25]`); Story `5.27` remains uncreated (`next_id = 28`); `external-dependency-register.md` `AcceptedStatus` pins remain unchanged (`0 of 3` replacement base records accepted, all 12 legacy records intact); `launch-readiness-register.md` remains `NOT READY` across `RQ-R0`, `RQ-R1a`, `RQ-R1b`, and `RQ-1`.

### Explicitly Deferred Out Of Scope

1. Compiling consumer code against unpublished Parties `10`–`13` client APIs (`VerifyPartyCallerAsync`, `ResolvePredefinedApproverAsync`) and nominating an immutable Agents build for Parties `13` (blocked on Parties publishing NuGet packages; belongs to prospective Story `5.27`).
2. Conversations-owned membership receiver enforcement and build nomination (owned by `Hexalith.Conversations`).
3. Platform Story `12.1` declaration review (blocked behind Platform Epic 3).
4. Production `SoloOperatorV1` startup manifest verification, `OperationGateMatrixVersion = 9`, `AgentAggregate` policy-rule changes, per-family filter unbundling, and `M5`–`M6` runtime key-window/profile/store fault evaluation (belong to prospective Story `5.27`, Story `5.5`, and Platform).
5. Any fake `IPartiesIdentityClient` wrapper, throwaway HTTP test harness, or live external service call.
