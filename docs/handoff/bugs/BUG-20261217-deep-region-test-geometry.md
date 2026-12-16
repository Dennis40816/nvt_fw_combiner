# BUG-20261217-deep-region-test-geometry: Declared-level fixture has incomplete child coverage

Status: fixed
Severity: P3
Found: 2026-12-17, Codex/GPT-6, while reproducing Application memory-layout test failures.
Where: tests/NvtFwCombiner.Application.Tests/MemoryLayout/MemoryLayoutRegionTests.cs
Observed: The new deep-field child covers only [0,1) of its [0,4) parent, so FirmwareMapGeometry rejects the fixture before projection.
Expected: A legal synthetic map must satisfy the existing exact child-coverage contract.
Evidence: host-mlc-t3.log; both cases pass in .tmp/mlc-fix-narrow.log.
Owner: Codex/GPT-6, feature/1.3.0/ui-layout-deep-levels.
Resolution: Add the missing deep-code sibling [1,4), assert both children, and retain exact disjoint-range and source/diagnostic attribution checks. No Domain/profile contract changes.

Final verification: .tmp/mlc-fix-final2.log; UiSmoke 1291, Application 163, Architecture 588 passed; no failures or skips; build, format and structure passed.
