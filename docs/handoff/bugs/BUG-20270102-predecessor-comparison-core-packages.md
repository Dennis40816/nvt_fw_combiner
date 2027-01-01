# BUG-20270102-predecessor-comparison-core-packages: The predecessor comparison cannot build a 1.3.x candidate

Status: fixed
Severity: P1 (blocks the release comparison)
Found: 2027-01-02, Claude Sonnet 5.6, running the diagnostic rolling comparison against v1.2.1
Where: scripts/predecessor_comparison.py, `_build_executor`
Observed: The executor builds each commit from a clean worktree and restores without downloading the Core packages. A source with `core-packages.json` then fails restore with NU1301 because `artifacts/core-packages` does not exist, and the run ends with PREDECESSOR_EXECUTOR_INVALID.
Expected: Per docs/adr/0083-nvt-core-boundary-and-package-consumption.md, the packages are fetched into the untracked `artifacts/core-packages/` folder and hash-checked before restore.
Evidence: Run on 2027-01-02 with candidate commits based on 1.3.x@347bb4f16 and `--diagnostic`; restore reported NU1301 for the projects that reference Core.
Owner: claude/claude-sonnet-5-6, `fix/1.3.x/comparison-core-packages`
Resolution: Fixed by the change that adds this record: a source that has `core-packages.json` runs its own `scripts/fetch_core_packages.py` before restore. Tests `test_executor_fetches_core_packages_before_restore_only_when_the_source_lists_them` and `test_executor_refuses_a_failed_core_package_download`.
