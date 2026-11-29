# BUG-20261130-env-dlm-regression-pins: route snapshot retains manifest blockers

Status: suspected
Severity: P2
Found: 2026-11-30, Codex primary session (runtime model not exposed), while preparing nfc-env-dlm at feature/1.3.0/env-dlm@e913ff16556032fbdc01f4e5043c6bacf45ab293.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.Regression.cs:220 and IcRuleRouteComparisonTests.ManifestInvocations.cs:47.
Observed: The frozen non-PASS snapshot requires partial-family manifest Merge/Replace routes to remain BLOCKED because ProtocolPlan is null. Existing manifest tests on the same base call the same comparison helpers and require PASS for those routes. ResolveManifestProcessor already supplies the typed manifest contract on this base.
Expected: After host integration, the frozen snapshot and the independent route assertions agree with executed results.
Evidence: Read-only source inspection and git show of the baseline fixture. No C# execution was permitted in this lane; no failing run is claimed.
Owner: host integrator. The owner explicitly prohibited this lane from editing IcRuleRouteComparisonTests.Regression.cs.
Resolution: Left unchanged and reported in report-nfc-env-dlm.md for host verification after combining lanes.
