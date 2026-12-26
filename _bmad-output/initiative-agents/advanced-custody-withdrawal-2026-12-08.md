---
title: 'Advanced custody withdrawal — Agents delivery scope'
type: 'scope-decision'
status: 'superseded'
created: '2026-12-08'
updated: '2026-12-26'
superseded_by: 'scope-amendment-2026-12-26-staged-v1-claim-check.md'
---

# Advanced custody withdrawal — Agents delivery scope

> **Superseded for active delivery on 2026-12-26:** The Project Owner approved [scope-amendment-2026-12-26-staged-v1-claim-check.md](scope-amendment-2026-12-26-staged-v1-claim-check.md) and landed the normative PRD update in [prd-agents-2026-06-23.md](prd-agents-2026-06-23/prd-agents-2026-06-23.md) to replace the stalled monolithic `RQ-1` posture with staged release profiles (`RQ-R0`, optional `RQ-R1a`, `RQ-R1b` via Claim-Check Content Vault, and deferred fail-closed `RQ-R2`). Advanced HSM custody (`EXT-PROTECTION-1`), Legal Hold, Audit Export, bulk operator deletion, 365-day post-erasure Parties history, and `DualControlV1` remain withdrawn from V1 and parked fail-closed in `RQ-R2`. The historical December 8 record below is preserved verbatim.

The project owner approved withdrawal of advanced custody and its dependent Live features from active delivery. This supersedes the earlier work deferral and Live scheduling decisions for that scope. The Platform evaluation and its unspent EUR 100 Notariat AI authorization were closed. Source decision in Hexalith.Platform: `_bmad-output/initiative-platform/sprint-change-proposal-2026-12-08-remove-advanced-custody/sprint-change-proposal-2026-12-08-remove-advanced-custody.md`.

**Retained milestone:** current identity and tenant authority work, revocation, HMAC, replay protection, durable content-free denials and ordinary backup/recovery. Only independent work with an authorized contract can proceed. Keep Human attribution and approver operations unavailable wherever their existing contracts require custody. The milestone is not an Agents V1 release, an authorization to use an unavailable seam, or completion of Live Story 5.4.

| Backlog scope | Active disposition |
| --- | --- |
| 5.4 | Retain identity and operational-security work. The original Live story stays incomplete and Phase 0 blocked, without a date. |
| 5.5 | Keep unstarted and gated by 5.4. Any separate contract-only delivery needs Product to redefine entry and output. |
| 5.6 and 5.7 | No active Live host acceptance or Live activation. Retain the original gates and allow only separately scoped local or contract work. |
| 5.8 | Withdraw delivery of the protected-content engine/binding. Retain FR-34 as the guard for any existing or future path. |
| 5.9–5.11 | No change to existing policy and build obligations. Nothing here opens their prerequisites. |
| 6.1 | Keep the local deterministic Goal A slice and its evidence. Live adoption remains on hold. |
| 6.2–6.7 | Withdraw dependent Live context capture, safety/generation execution, call-time capacity, posting and automatic-response journeys. Preserve reusable local controls and evidence. |
| 6.8 | Existing fail-closed contracts remain binding. Narrow local contract work may proceed only under independent authorization. |
| 7.1–7.7 | Withdraw the Live protected proposal workflow, including discovery, version editing, regeneration, approval/posting, abandonment, expiry and recovery. Preserve already applicable data duties and historical results. |
| 8.1 | Withdraw planned Live protected retention/hold functionality. Existing holds, retention, access and data handling duties continue. |
| 8.2 and 8.3 | Withdraw Live protected export and all-copy erasure delivery. No new claim of export readiness or irreversible deletion. |
| 8.4–8.7 | Retain applicable operational work and honest evidence vocabulary. Do not treat dropped features as evidence or clear any current story/readiness prerequisites. |
| 8.8 | Withdraw Live inspection of protected content. Retain content-free audit, authorized governance records and existing controls. |

**Release and security constraints.** `EXT-PROTECTION-1` stays `Uncommitted`, `OQ-5.4-1` does not run, and the original `RQ-1` remains NOT READY. Keep `PayloadProtectionUnavailable`, exact-target acceptance, existing retention and legal holds, and all current safety and isolation checks. Do not introduce a plaintext or no-op fallback, replace actual erasure with a status marker, tamper with archived evidence, or relabel historical completions. No production authorization or new date follows. [PRD](prd-agents-2026-06-23/prd-agents-2026-06-23.md) · [Dependency register](external-dependency-register.md) · [Launch readiness](launch-readiness-register.md).

**Handoff.** Product keeps the current ticket tree aligned with the reduced scope and owns any later milestone re-slicing. Architecture and Security preserve the controls and existing data obligations. Release and Operations preserve current dependency and qualification states. No vendor or external stakeholder was contacted.
