# BUG-20261210-current-publication-vs-frozen-policy: Current publication checks compared frozen V2 identities

Status: fixed
Severity: P2
Found: 2026-12-10, primary Codex runtime, during the approved AB format retirement.
Where: `Nt51950AbDpRegionTests`, `AbMergeDpOuterLengthWarningTests`, and `IcCatalogCompatibilityComparison`.
Observed: `desay4-diag2` passed 6 and failed 3 tests. Two checks compared current publication fingerprints against the frozen V2 policy; the compatibility comparer compared rebound baseline decisions against unbound frozen identities.
Expected: Current IC publication must equal its formally regenerated IC policy pins. V2 compatibility support values must retain the frozen decisions with the existing identity-only rebinding used by the baseline capture.
Owner search: `rg RebindV2Policy` in test support and Bootstrap tests; reuse `BuiltInCanonicalCapabilityPolicy`, `BuiltInFirmwareCatalogBindings.CreateDynamicRouteResolver`, and `BuiltInFirmwareComparisonTestSupport.RebindV2Policy`.
Disposition: reuse. No alternate identity algorithm, comparer allowance, product behavior or frozen baseline change.
Resolution: Use the current IC source for current publication checks; apply the existing V2 rebinding before comparing baseline support identities. Full structural comparison and mutation-negative tests remain required.
Fixed in: `7568c8fef`.
Evidence: `desay4-fix1` passed all 858 filtered Bootstrap tests, including full compatibility and mutation-negative cases. Frozen V2 policy, retirement pins, g.0 baseline and firmware expected bytes remain unchanged.
