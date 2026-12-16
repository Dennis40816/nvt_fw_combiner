# BUG-20261217-deep-region-test-target: Deep-region test matches both slice and row controls

Status: fixed
Severity: P3
Found: 2026-12-17, Codex/GPT-6, while reproducing the declared-level test failures.
Where: tests/NvtFwCombiner.UiSmoke.Tests/MemoryLayoutDeepRegionTests.cs
Observed: Child lookup by DataContext identity matches the zoom slice and the row disclosure, causing all four theory cases to throw before exercising keyboard expansion.
Expected: Exercise the existing mapping-row disclosure in each theme/workflow.
Evidence: host-mlc-t3.log; all four cases pass in .tmp/mlc-fix-narrow2.log.
Owner: Codex/GPT-6, feature/1.3.0/ui-layout-deep-levels.
Resolution: Restrict the existing lookup to outputLayoutMappingButton. No production behavior or assertion is weakened.

Final verification: .tmp/mlc-fix-final2.log; UiSmoke 1291, Application 163, Architecture 588 passed; no failures or skips; build, format and structure passed.
