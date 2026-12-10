# BUG-20261203-q221-checker-existing-ruff: Existing IC checker Ruff violations

Status: open
Severity: P2
Found: 2026-12-03, Codex, during nfc-q221 on feature/1.3.0/q221-minfw at 77e627766
Where: scripts/check_ic_files.py, declaration_usage_checks
Observed: Ruff reports E741 for the `l` comprehension variable and F841 for the unused `context` assignment.
Expected: The affected Python lint gate should pass.
Evidence: `python -B -m ruff check --no-cache scripts/ic_files.py scripts/check_ic_files.py tests/scripts/test_ic_files_minimum_common_fw.py` reports two errors; `git show HEAD:scripts/check_ic_files.py` confirms both statements already exist in the base. The Q221 diff does not modify this function.
Owner: host integration
Resolution: Outside the bounded Q221 version-selection change; no lint suppression or unrelated correction applied.
