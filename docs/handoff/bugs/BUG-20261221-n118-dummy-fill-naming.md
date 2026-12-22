# BUG-20261221-n118-dummy-fill-naming: AB Dummy naming rejects a compiled non-FF fill

Status: fixed
Severity: P2
Found: 2026-12-21, Codex, while verifying N-118 at
feature/1.3.0/n118-fill-default@b6b425206ee271177b9a1011aedd038249e6311c
Where: src/NvtFwCombiner.Application/Composition/CompiledOutputNameResolver.BankFields.cs
Observed: Normal NT51929 AB Dummy builds with --fill 0x00 or --fill 0x5A throw AB Dummy naming requires compiled blank output initialization.
Expected: Dummy naming accepts a compiled blank initializer and reports its actual fill byte, as requested by N-118.
Evidence: artifacts/n118pins-bootstrap.log and artifacts/n118pins-measure2.log retain the failing runs.
Owner: Codex, feature/1.3.0/n118-fill-default
Resolution: Remove only the FF restriction. Existing DummyBuildUsesSessionFillOutsideTpRanges cases pass with default, zero and 5A fill and complete byte comparisons.
The final queued n118pins run passes 1298 Bootstrap tests (one skipped),
22 GoldenRegression tests and 494 Architecture Boundary tests. Local patch only.
