# BUG-20261209-ab-tpfw-intermediate-test-call: runtime closure uses the old intermediate signature

Status: fixed
Severity: P2
Found: 2026-12-09, Codex (original model not recorded in repository evidence; record findings by Claude Opus in PR-B2), during the final AB TPFW gate on feature/1.3.0/ab-tpfw-intermediate at 42207bb8b with the Phase 2/4 patch.
Where: tests/NvtFwCombiner.Bootstrap.Tests/CanonicalFormalRouteRuntimeClosureTests.cs:171
Observed: abtpfw4-1-diag failed compilation with CS7036 before executing tests.
Expected: the runtime closure test consumes the current intermediate compiler signature without changing its processor-count assertion.
Evidence: git show 3566f623c053832b5e5280b2e38fda2e1810fce9 -- tests/NvtFwCombiner.Bootstrap.Tests/CanonicalFormalRouteRuntimeClosureTests.cs changes CompileIntermediateCapability(accepted) to CompileIntermediateCapability(accepted, out _).
Owner: abtpfw4, feature/1.3.0/ab-tpfw-intermediate.
Resolution: Fixed in 3566f623c053832b5e5280b2e38fda2e1810fce9. The call uses an out discard for naming; the processor-count assertion remains unchanged. The Bootstrap project builds this caller and CanonicalFormalRouteRuntimeClosureTests retains its runtime assertion.
