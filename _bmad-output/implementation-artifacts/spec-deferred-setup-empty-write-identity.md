---
title: 'Reject explicitly empty setup write identities'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Direct Agent administration clients can send an explicitly empty correlation ID or idempotency key and receive a new identity, although otherwise invalid values are rejected.

**Approach:** Treat only null identity fields as omitted and require every supplied value to pass the existing canonical ULID checks. Preserve authorization and activation-version ordering, valid caller IDs, and generation for omitted IDs.

</frozen-after-approval>

## Implementation Notes

- The shared write path now uses null as the only identity-generation fallback. Explicit blanks are rejected just like whitespace without reaching dispatch.
- The direct-call tests cover all five setup writes with empty or whitespace identities, canonical-only echo, no identity allocation when the other field is canonical, and no dependency or gateway effects. The accepted-write controls prove the exact identities at dispatch and in the receipt for each omitted/supplied combination.
- The Release Server test project built with 0 warnings and 0 errors. All 75 direct administration operation tests passed with no failures or skips.

- The post-review Release build passed with 0 warnings and 0 errors. All 84 focused tests passed with no errors, failures, skips, or unrun cases.

## Review Triage Log

- Medium, patched in tests. With an omitted correlation and an invalid key, the write retains the existing whitespace behavior of generating and echoing only the omitted correlation. Empty and whitespace keys both refuse without allocating a replacement message ID.
- Medium, patched in tests. Authorization still wins when a caller sends a canonical correlation and an empty key. A denied write echoes only canonical correlation and generates no identity.
- Medium, patched in tests. Invalid correlation is rejected before activation checks the version. An omitted or nonpositive version with canonical correlation stops before message-ID generation.
- Low, patched. The spec and the exact deferred entry both record completion in the same commit.
