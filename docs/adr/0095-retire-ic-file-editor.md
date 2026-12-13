# ADR 0095: Retire the unused IC file editor

- Status: Accepted
- Date: 2026-12-12
- Owner decision: 2026-12-12 11:58 (Asia/Taipei)
- Risk: R2 Application contract

## Decision

Desktop never opened the IC file editor. Only test doubles implemented its
file state and editing ports. Retire C1 and C2 from the
[UI data ports contract](../contracts/ui-ports-v1.md) together with the
editor model, user overrides and incremental tree reload. Keeping a second
binding path for a future import would duplicate full catalog validation.

## Consequences

A future import can supply a complete source list to the existing IC loader.
Keep built-in tree digest verification, parsing, schema validation, binding
and link checks. Catalog replacement, rule selection and compilation retain
their existing owners. User changes confer no built-in support or Golden
evidence.

No production workflow or stored user data needs migration. Embedded receipt
verification, firmware bytes and output names stay unchanged. Loader tests
retain independent per-file schema reads and the architecture tests still
restrict consumers of the captured tree.
