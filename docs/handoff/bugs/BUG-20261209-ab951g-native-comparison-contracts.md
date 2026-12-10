# BUG-20261209-ab951g-native-comparison-contracts: Native AB comparisons still assume legacy staging

Status: fixing
Severity: P2
Found: 2026-12-09, Codex primary runtime, while continuing PR-B at feature/1.3.0/nt51951-overlay-ab@405f6a7e9
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.OptionalViews.cs, AbRetainedAuthoring.cs, AbRefresh.cs, AbAdmission.cs, AbFormatReport.cs
Observed: The inherited ab951f-pin4 run has 42 failures, including structural comparisons that assume legacy full-image views, DP length requirements, initialization order and mutation records.
Expected: Native comparisons prove the declared native plan, complete retained bytes, empty discarded tails, complete staged bank bytes, processor/write-back contracts and reports. Desay keeps its original assertions.
Evidence: ab951g-5 passes all 22 access cases, all four captured-length cases, all three non-Desay retained-authoring cases and the non-Desay refresh case. Six NT51950 admission cases pass. Five non-Desay format/report cases pass. Native byte-proof counterexamples pass 3/3. The complete filtered run is 506 passed, 18 failed.
Owner: Codex primary runtime, feature/1.3.0/nt51951-overlay-ab
Resolution: Reused IcRuleCompiler, CompositionEngine, the existing native staging proof, contract projector, report projection and mutation-summary owner. Seven non-Desay failures have additional local corrections described in the two specific records below; those corrections still require a new queued build/test run. No firmware output expectation or Golden hash was changed.
