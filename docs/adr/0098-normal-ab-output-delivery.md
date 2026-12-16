# ADR 0098: Normal AB output delivery

- Status: Accepted for 1.3.0, recorded 2026-12-13
- Amends: [ADR 0037](0037-perfect-family-ab-a-flashcode-delivery.md) and [ADR 0050](0050-atomic-output-bundle-delivery.md)
- Risk: R2 for delivery and host contracts

## Decision

Normal AB Build always delivers the primary FlashCode and the required
TPFW. The desktop and CLI may also select the compiled A FlashCode in either
mode. This replaces the CLI bundle-only restriction: since 2026-12-12 the
AB handler accepts `--loose-files` with `--include-a-flashcode`. Preview and profiles
without a declared A delivery still reject the option. Explicit Dummy keeps
its single primary and its loose default.

Application prepares names from one accepted publication and local naming
date under [ADR 0036](0036-output-destination-and-ab-naming-v2.md).
Primary and A overrides retain the automatic suggestions. TPFW stays locked.
The perfect-family range remains `[0, tpa-code.endExclusive)`. Under the
N-106 PR 1 amendment to ADR 0037 (2026-12-16), an explicit named-region opt-in
instead uses the declared `a-bank` range. The owner decision of 2026-12-16
19:33 (Q301, option A) enables this choice for NT51950 1 IC, NT51950 Cascade
and NT51951. As recorded in the N-106 PR 2 amendment to ADR 0037, these three
selections use slice-equality tests against the completed primary image and
have no independent Golden A file. Omitting A leaves the required pair unchanged.

- **Bundle** is the Normal default. Confirmation and the writer allocate
  primary, optional A, required TPFW and accepted sources in that order.
  A primary or A override that conflicts with TPFW is refused. Source
  collisions receive numeric suffixes. Two roles can share one physical
  copy only when accepted identity and stamp agree. All artifacts stage
  together and one directory move publishes them.
- **Loose** keeps the mandatory pair together. The writer publishes TPFW
  first and compensates if primary publication fails. A commits separately
  after the pair. An A failure retains the pair and reports incomplete
  delivery. Cancelling either desktop picker before Build writes nothing.

The CLI selects loose delivery with `--loose-files`. Normal `--output`
requires this flag. With `--include-a-flashcode`, loose A uses the compiled
suggestion beside the resolved primary. The desktop retains its independent
picker. No additional command-line path option is needed.

## Consequences and verification

Both modes can return a manifest for required files. Report protection
covers all committed files, including separately committed A. A failed
post-commit report write retains the receipt and reports `cli.report.failed`.
The report schema and firmware bytes stay unchanged.

Verify same and distinct TP identities, suffix allocation, rollback,
partial delivery and report aliases. The CLI change takes effect when the
AB handler accepts the combined flags and passes the confirmed selection
through the shared execution request. Verify both entry points with the
same NT51929 inputs before announcing that combination.
