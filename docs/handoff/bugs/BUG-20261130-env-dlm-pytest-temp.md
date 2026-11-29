# BUG-20261130-env-dlm-pytest-temp: pytest creates a worktree-local temporary base

Status: open
Severity: P2
Found: 2026-11-30, Codex primary session (runtime model not exposed), while validating nfc-env-dlm at feature/1.3.0/env-dlm@e913ff16556032fbdc01f4e5043c6bacf45ab293.
Where: python -m pytest tests/scripts/test_ic_files_fmt.py tests/scripts/test_ic_files_structure.py -q.
Observed: The user-level test-root query returned no value, while the console already carried the canonical test-root declaration. TEMP, TMP and TMPDIR were explicitly set to its existing temp child before pytest. All 121 tests passed, but the final worktree inventory showed a newly generated local pytest temporary tree with 2400 entries. This run does not establish compliance with external test-area isolation.
Expected: All verifier/test temporary files stay below the existing NFC_TEST_AREA_ROOT, per CONTRIBUTING.md.
Evidence: The command preamble, 121 passed result, final git status inventory and native PowerShell cleanup after verifying the absolute target stayed inside this worktree. No external directory was removed. The temporary-root fallback cause was not reproduced or diagnosed.
Owner: host environment integrator; this lane has no authority to initialize or write another external test root.
Resolution: Removed only the generated worktree-local tree. Host should rerun with a writable canonical root and an explicit fresh --basetemp child of its temp directory. No product or shared checker change was made.
