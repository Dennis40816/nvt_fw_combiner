# BUG-20261130-g2-int2-placement-disposition: Authority differences hide an unsupported placement refusal

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex session, lane nfc-g2-int2, feature/1.3.0/g2-src@ed9e3b57b.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.CtrlRam.cs:166.
Observed: MissingPlacedWriteIsRefusedWithProductPolicyStillPresent receives DIFF although the compiler refuses UnsupportedPlan/placed-write.
Expected: Preserve a typed unsupported-plan refusal as BLOCKED; declaration mutations that compile remain DIFF.
Evidence: ed9e3b57b changed the failure branch to prefer any authority difference. IcRuleCompiler.PlacedWrites.cs explicitly refuses a missing placement when host policy remains present.
Owner: nfc-g2-int2 primary writer; host owns build, tests and review.
Resolution: Preserve UnsupportedPlan, add baseline PASS assertions to both affected mutation tests, and retain their original expectations. C# verification is pending.
