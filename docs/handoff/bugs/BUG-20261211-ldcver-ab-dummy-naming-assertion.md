# BUG-20261211-ldcver-ab-dummy-naming-assertion: AB LDC naming test rejects the existing Dummy token

Status: fixed
Severity: P3
Found: 2026-12-11, Codex primary, while verifying the local LDC version stack at feature/1.3.0/nt51951-ldc-version-stack@842d5cec409f3d68c0ae8fd7803539654310d2cb plus the local stack.
Where: tests/NvtFwCombiner.Bootstrap.Tests/AbMergeCliCommandTests.Ldc.cs
Observed: The previous run's baseline filename regex accepts numeric DP versions only, so both Dummy rows fail on the valid `A_DummyT4200_B_DummyT4200` name.
Expected: Preserve the existing Dummy filename and verify the selected LDC version follows TP-B, per task2's AB naming acceptance criterion.
Evidence: out/v3-bootstrap-test.log has two regex failures; out/v3-ab-naming-final-test.log and its TRX show all four normal/Dummy and 1/2 IC rows passing after the assertion correction.
Owner: Codex primary, feature/1.3.0/nt51951-ldc-version-stack.
Resolution: Corrected only the existing assertion in the uncommitted patch. No production behavior or Golden output changed.
