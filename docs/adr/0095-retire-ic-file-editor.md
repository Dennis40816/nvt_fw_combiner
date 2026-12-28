# ADR 0095: Retire the unused IC file editor

- Status: Accepted
- Date: 2026-12-12
- Owner decision: 2026-12-12 11:58 (Asia/Taipei)
- Amended: 2026-12-27, owner decision 2026-12-27 15:50 (Asia/Taipei)
- Risk: R2 Application contract

## Decision

Desktop never opened the IC file editor. Only test doubles implemented its
file state and editing ports. Retire C1 and C2 from the
[UI data ports contract](../contracts/ui-ports-v1.md) together with the
editor model, user overrides and incremental tree reload. Keeping a second
binding path for a future import would duplicate full catalog validation.

## Consequences

A future import can supply a complete source list to the existing IC loader.
Keep built-in tree digest verification, parsing, binding and link checks.
The schema check of the embedded tree runs in tests instead of at startup (see
the amendment below). Catalog replacement, rule selection and compilation
retain their existing owners. User changes confer no built-in support or Golden
evidence.

No production workflow or stored user data needs migration. Embedded receipt
verification, firmware bytes and output names stay unchanged. Loader tests
retain independent per-file schema reads and the architecture tests still
restrict consumers of the captured tree.

## Amendment (2026-12-27): where the embedded tree is checked against its schemas

This ADR kept schema validation among the startup checks: "Keep built-in tree
digest verification, parsing, schema validation, binding and link checks."

Owner decision of 2026-12-27 15:50 (Asia/Taipei). The question was whether the
startup schema check of the IC data moves into a test. The recommendation was to
move it. The owner answered 「可以按照建議」 ("yes, follow the recommendation").

- The product no longer validates its own embedded IC tree against the schemas
  at startup. A test runs the loader's schema check over every document the
  receipt lists, and CI runs it.
- The build does not replace that test. Its formatter refuses unknown keys and
  shapes it cannot order. It accepts a value of the wrong length or outside an
  enum, and a missing required field.
- The loader still validates every other source given to it.
- Receipt, per-file hash, lock, tree digest, parsing, binding and link checks
  are unchanged.
