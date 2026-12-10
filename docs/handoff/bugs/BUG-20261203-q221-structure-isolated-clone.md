# BUG-20261203-q221-structure-isolated-clone: Isolated checker fixture omits an existing dependency

Status: open
Severity: P2
Found: 2026-12-03, Codex, during nfc-q221 on feature/1.3.0/q221-minfw at 77e627766 plus the local Q221 patch
Where: tests/scripts/test_ic_files_structure.py:751
Observed: test_checker_and_formatter_work_in_an_isolated_clone_without_site_packages fails with ModuleNotFoundError for ic_files_version_info before running the checker.
Expected: The isolated fixture copies every repository-owned checker dependency.
Evidence: The combined Python run reports this failure. git show HEAD:scripts/check_ic_files.py confirms the existing import; git show HEAD:tests/scripts/test_ic_files_structure.py confirms its copy list omits the module. Q221 adds no new module dependency to this checker.
Owner: host integration
Resolution: Pre-existing harness gap outside the bounded version-selection change; no fixture manifest changed.
