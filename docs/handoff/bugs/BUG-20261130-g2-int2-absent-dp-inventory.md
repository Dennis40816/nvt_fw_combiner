# BUG-20261130-g2-int2-absent-dp-inventory: Absent-DP provider omits live format selections from its count

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex session, lane nfc-g2-int2, feature/1.3.0/g2-src@ed9e3b57b.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.SourceBoundaries.cs:46.
Observed: The provider finds six selections and asserts three, preventing their product comparisons.
Expected: Cover every live absent-source declaration, including the three registered-map bindings with format=desay.
Evidence: NT51950 single/cascade and NT51951 single each have common/desay bindings selecting the same layout and plan. Each envelope uses when-absent=resolved-map; only copy-dp-ab-image depends on DP presence. The registered built-in profiles allow the absent slot.
Owner: nfc-g2-int2 primary writer; host owns build, tests and review.
Resolution: Count is six; all six use the existing complete product/IC comparison. No candidate-only Desay profile is selected. C# verification is pending.
