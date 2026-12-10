# BUG-20261210-ab951k-native-ab-public-host-overlap: Two public-host synthetic successes conflict with native AB exclusive merge

Status: open
Severity: P1
Found: 2026-12-10, Codex, while verifying ab951k at 5a0d5a2ee
Where: tests/NvtFwCombiner.Bootstrap.Tests/AbMergeGoldenRegressionTests.PublicHost.cs Nt51951SharedTpPublicHostEnforcesPrimaryValidityAsync(validPrimary: True); tests/NvtFwCombiner.Bootstrap.Tests/AbMergeGoldenRegressionTests.NvtEndFlag.cs Nt51951TpMarkerAwayFromTheEndFlagKeepsTheReferenceOutputAsync
Observed: Once absent optional LDC no longer prevents session acceptance, these cases reach execution and refuse differing DP/TP bytes with execution.exclusive-merge.overlap. The first reports 5762 conflicting ranges in output-image; the second build report also records this overlap issue. Both tests still require successful Python-reference output.
Expected: ADR 0090's accepted native AB overlay rejects differing non-FF overlaps atomically. A successful synthetic fixture and its independent reference must satisfy that contract. No replacement fixture or expected bytes are authorized by this record.
Evidence: ab951k-after-pin1 initially exposed authoring.session.inspection-stale; ab951k-after-pin2 exposes the execution overlap after optional membership is repaired. Bootstrap: 50 passed, 3 failed, with the third failure being the separately known NT51950 OSD/Desay case. These two failures are not classified as Desay or as a proven pre-existing baseline failure.
Owner: project owner / host, firmware evidence decision
Resolution: Open. Keep output rules, test inputs, reference outputs and hashes unchanged. Resolve the fixture/contract discrepancy before integration; this record grants no byte or Golden update authority.
