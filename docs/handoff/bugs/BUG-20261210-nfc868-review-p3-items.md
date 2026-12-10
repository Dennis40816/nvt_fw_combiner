# BUG-20261210-nfc868-review-p3-items: six P3 findings from the independent review of merged #868

Status: open
Severity: P3
Found: 2026-12-10, independent Claude Opus 5.5 review of merged #868 at `db1a4792e`; recorded by PC-NFC (Claude Opus 5.5) at `feature/1.3.0/nt51951-overlay-sm`@`7033d724d`
Where: the six locations listed below
Observed: see the items below. Each item was present on `db1a4792e` and on the PR-A merge `7033d724d`.
Expected: Standard Merge bounds, integrity defaults and declaration checks stay independent of the NT51951 LDC change; scripts and projectors read declared facts by their own identifiers.
Evidence: read-only code review; no test fails today for any item.
Owner: PC-NFC, `feature/1.3.0/nt51951-overlay-sm`
Resolution: none. Recording does not authorize a fix; the host decides the fix scope.

## Items

1. `CanonicalCapabilityCompiler.StandardMerge.Routing.cs:258-267`: the
   exact-capacity check no longer requires a null source envelope. When an
   envelope exists, it no longer checks `OutputInitialization.Capacity`. Output
   length is no longer bounded for any Standard Merge route. On `7033d724d` the
   same check, now at lines 267-276, also skips the capacity comparison for
   NT51950 and NT51951 by IC ID.
2. `IcRuleBinder.Integrity.cs:75-86`, `IcRuleBinder.Integrity.Copies.cs:35` and
   `:50-51`: a selected optional input gets `preserve` instead of `unknown` in
   every Standard Merge plan, not only NT51951. Whole-input sources skip the
   layout-length bound for every IC.
3. ADR 0089 lines 104-106 require a separate preservation proof for selected
   optional content. ADR 0090 lines 49-53 and the code put `ldc-input` into the
   shared `header-crc` rule.
4. `scripts/ic_files_route_declarations.py:104-118` builds expected values from
   the file that it checks. The checked copy is no longer an independent
   baseline for NT51951 Standard rows with an `ldc-input` fact.
5. `IcContractProjector.Views.cs:117` looks up `selection.Layout.Inputs` by
   `view.Space`, so an address-space ID is used as an input ID. It works only
   because both are named `ldc-input`.
6. `scripts/ic_files_static_trace.py:57`: a list-shaped `when` raises
   `AttributeError`. No Standard Merge plan uses one today.
