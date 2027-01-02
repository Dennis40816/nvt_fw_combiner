# BUG-20270102-predecessor-comparison-core-packages: The predecessor comparison cannot build a 1.3.x candidate

Status: fixed
Severity: P1 (blocks the release comparison)
Found: 2027-01-02, Claude Sonnet 5.6, running the diagnostic rolling comparison against v1.2.1, at 1.3.x@347bb4f16
Where: scripts/predecessor_comparison.py, `_build_executor` (restore) and `execute_cli_stage` (AB Merge)
Observed: The executor builds each commit from a clean worktree and restores without downloading the Core packages. A source with `core-packages.json` then fails restore with NU1301 because `artifacts/core-packages` does not exist, and the run ends with PREDECESSOR_EXECUTOR_INVALID. A second gap showed once restore worked: since 1.3.0 a normal AB Merge build accepts `--output` only with `--loose-files`, so every AB Merge candidate build exited 64.
Expected: Per docs/adr/0083-nvt-core-boundary-and-package-consumption.md, the packages are fetched into the untracked `artifacts/core-packages/` folder and hash-checked before restore. An AB Merge Build passes `--loose-files` to a source whose CLI knows the option.
Evidence: Run on 2027-01-02 with candidate commits based on 1.3.x@347bb4f16 and `--diagnostic`; restore reported NU1301 for the projects that reference Core, and after the restore fix all six AB Merge candidate builds exited 64.
Owner: claude/claude-sonnet-5-6, `fix/1.3.x/comparison-core-packages`
Resolution: Fixed by the change that adds this record. Restore: a source that has `core-packages.json` runs its own `scripts/fetch_core_packages.py` before restore (tests `test_executor_fetches_core_packages_before_restore_only_when_the_source_lists_them` and `test_executor_refuses_a_failed_core_package_download`). AB Merge: the comparator adds `--loose-files` to an AB Merge Build when the source CLI knows it (test `test_cli_stage_passes_loose_files_only_for_an_ab_merge_build_of_a_source_that_knows_it`).
