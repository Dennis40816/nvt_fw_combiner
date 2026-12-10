# BUG-20261205-ldcm2-v2-comparison-baseline: Compatibility audit compares different V2 policy identities

Status: fixed
Severity: P2
Found: 2026-12-05, Codex primary runtime, at feature/1.3.0/ic-ldcm@23a425c7cd7c85f56180ae4c57db7204bf3381bd
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcCatalogCompatibilityComparison.cs
Observed: Thirteen LdcSlot compatibility rows compare frozen V2 identity pins with a fixture captured from RebindV2Policy over the current V2 source. The audit fails before examining the IC identity.
Expected: Compare the baseline with the same V2 identity owner used by IcCatalogBaselineFixture and BaselineRetainsEveryPolicyValueAndKnownSelectorDefaults; retain the separate formal IC pin comparison.
Evidence: ldcm-2-Bootstrap stops at line 105 (V2 authoring identity); ldcm2-3-Bootstrap passes all three V2 decision identity checks and stops at line 106 (formal IC identity). BaselineRetainsEveryPolicyValueAndKnownSelectorDefaults passes. Architecture 667 tests pass; format and build pass.
Owner: IcCatalogCompatibilityComparison / CanonicalCapabilityCatalogMigrationTests.RebindV2Policy
Resolution: Local uncommitted correction reuses RebindV2Policy, matching the existing fixture. No expected firmware bytes, frozen V2 file, formal policy, or admission check changed. Complete compatibility validation remains blocked by the separately recorded formal IC pins.

ldcm3 review: The rebinding alone removes the independent fixed constraint on the three V2 decision fingerprints, even though it deletes no assertion. The fixture now validates the complete V2 snapshot against the existing frozen `V2PublicationSha256` before capturing comparison values. This retains the switch branch's identity-only rebinding and exact decision comparisons while rejecting changes to the V2 baseline. The frozen V2 policy, digest and section pins remain unchanged. `ldcm3-3` passes the full catalog value comparison and all selected slot-mutation controls after formal IC pins are applied. The final comparison removes no assertion and weakens no fixed V2 baseline constraint; expected identities are still computed from the V2 source, independently constrained by the frozen full-snapshot digest.
