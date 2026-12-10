# BUG-20261209-ab951g-bank-ldc-allowance: Native layout normalization removed an existing LDC allowance

Status: fixed
Severity: P2
Found: 2026-12-09, Codex primary runtime, while continuing PR-B at feature/1.3.0/nt51951-overlay-ab@405f6a7e9
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.AbAdmission.cs
Observed: All six NT51951 admission cases reach the final MatchesExpectedDifferences assertion with no remaining differences. ExpectedLdcDifferences still requires its pre-existing exact SelectionGroups.Count difference of 1 to 2.
Expected: Native normalization must preserve that existing allowance and retain the exact remaining-difference check.
Evidence: ab951g-5 fails at the final assertion after the complete native-plan, projection, access and difference-removal assertions have passed. IcContractProjection.LdcPins.cs declares the existing allowance for both affected routes.
Owner: Codex primary runtime, feature/1.3.0/nt51951-overlay-ab
Resolution: Exclude ExpectedLdcDifferences(identity.RouteId) from removal using the existing allowance owner. Verified in ab951h-pin1: all six NT51951 AbRuntimeBankAdmissionMatchesV2 cases pass; the 521-case filter has only 11 Desay failures. Build exit 0; Bootstrap exit 1 because of those separate Desay cases.
