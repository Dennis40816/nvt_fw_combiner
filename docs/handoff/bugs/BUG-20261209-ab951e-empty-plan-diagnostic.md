# BUG-20261209-ab951e-empty-plan-diagnostic: Profile-only snapshot made a publication diagnostic vacuous

Status: fixing
Severity: P2
Found: 2026-12-09, Codex primary runtime, while reviewing filtered test evidence, at feature/1.3.0/nt51951-overlay-ab@405f6a7e9
Where: tests/NvtFwCombiner.ProfileContract.Tests/IcFiles/SyntheticAbOverlayTests.cs, original diagnostic method
Observed: SyntheticLaneEmitsDeclaredAbPlanFingerprints passed without emitting AB_PLAN rows. IcFileTreeLoaderTests.Snapshot intentionally omits catalog declarations, so the route enumeration was empty.
Expected: The regeneration diagnostic must load the complete published catalog and refuse empty route discovery before emitting compiler-derived fingerprints.
Evidence: ab951e-7 ProfileContract log reported that method passed but contained no AB_PLAN rows; Snapshot lists only ic, parts, definitions, rules and tools.
Owner: Codex primary runtime, feature/1.3.0/nt51951-overlay-ab
Resolution: Moved the diagnostic to SyntheticAbGoldenCensusTests in Bootstrap, reused IcRuleRouteComparisonFixture.LoadCatalog and its closed manifest resolver, and added Assert.NotEmpty(routes). Fresh execution remains pending the lane's test-run limit. No fingerprint was fabricated from the empty result.
