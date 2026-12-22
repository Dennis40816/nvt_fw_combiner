# BUG-20261130-stfacts-test-area-write-denied: Canonical pytest scratch creation is denied

Status: open (environment blocker)
Severity: P2
Found: 2026-11-30, Codex primary runtime, nfc-stfacts verification on feature/1.3.0/ic-swstat2@4f2dd029feb3727e021824629a41ecdb6bc3c2a5
Where: pytest fixture creation under NFC_TEST_AREA_ROOT/temp
Observed: The three-file IC structure, formatter and build-receipt batch reported 162 passed and 91 setup errors. The setup trace reports PermissionError / WinError 5 while creating the explicit pytest basetemp child of the existing canonical temp directory.
Expected: Tests must use the existing canonical external test area with writable scratch custody, without a repository-local or implicit temporary-directory fallback.
Evidence: python -B -m pytest tests/scripts/test_ic_files_structure.py tests/scripts/test_ic_files_fmt.py tests/scripts/test_ic_build_receipt.py --basetemp <canonical-temp/session> -q -p no:cacheprovider; TEMP, TMP and TMPDIR were explicitly set before invocation. The pytest summary is an incomplete/failed gate, regardless of the enclosing shell's final successful clock command.
Owner: host / local test environment
Resolution: Do not rerun unchanged or redirect scratch into the repository. The host must rerun in an environment with write access to the configured canonical temp directory. No test or product expectation was changed to hide these errors. Standalone declaration/formatter checks passed; C# execution remains host-owned.
