# BUG-20261205-issue815-ab-cli-stale-refusal: AB CLI retained the repaired write-authority refusal

Status: fixed (local patch; not committed)
Severity: P1
Found: 2026-12-05, Codex (GPT-6), checking the supplied review claim at feature/1.3.0/ic-fx815m@cf399370f46bb91c5b55a0186555d3b7a063f57f
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.AbVersionCli.cs, AbVersionCliBuildMatchesV2Async
Observed: The count > 1 branch expected the old planner-owned postbuild authority refusal and returned before complete delivery comparison for 115 of 140 legal rows.
Expected: Every legal row must compare complete CLI delivery against the retained V2 host, using the same assertions as count-one rows.
Evidence: The original branch is retained in the base commit. After removing the stale branch, fx815f-3-Bootstrap.txt records all 140 CLI rows passing, including 115 count > 1 rows. No pre-edit test run was performed.
Owner: Codex, feature/1.3.0/ic-fx815m; host owns review and integration.
Resolution: Local test-only correction reuses the existing CLI, report, bundle-byte/hash and input-preservation assertions. All Group01 through Group08 classes pass (4,293 tests); full Architecture, Application and GoldenRegression projects pass (3,172 tests). Stage logs are under <test-area>/ic-fx815m/fx815f-{1,2,3,4}-*.txt. No product, fixture or expected firmware bytes changed.
