# BUG-20261225-ci-hang-unfinished-names: a hang or crash refusal does not name the unfinished test

Status: fixing
Severity: P3 (CI diagnostics only; the refusal itself is correct)
Found: 2026-12-25, Claude Code PC-NFC (Claude Sonnet 5.6), while diagnosing N-143, at `1.3.x`@`36e0f8756`
Where: `scripts/verify.py`, `verify_ci_dotnet_test_shard`, both refusals that follow VSTest sequence files.
Observed: the verifier refuses a retry with "CI hang/crash evidence prohibits retry; see attempt-1" or "CI retry
produced hang/crash evidence". The job log does not say which test did not finish, and the mirror job uploads no
evidence.
Expected: before it refuses, the verifier names the test methods that did not finish. The log is public, so it prints
method names only: no theory arguments, display names, paths or messages.
Evidence: the two branches raised without calling `report_ci_failed_tests`. The new regression covers both refusals,
finished and unfinished rows, and a truncated sequence file.
Owner: Claude Code PC-NFC (written by Codex), `feature/1.3.x/n143-name-unfinished-tests`
Resolution: the change extends `report_ci_failed_tests`. Close after it merges.
