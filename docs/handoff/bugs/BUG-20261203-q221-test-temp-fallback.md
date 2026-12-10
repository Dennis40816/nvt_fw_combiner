# BUG-20261203-q221-test-temp-fallback: Pytest scratch escaped the configured test area in the sandbox

Status: suspected
Severity: P2
Found: 2026-12-03, Codex, during nfc-q221 on feature/1.3.0/q221-minfw at 77e627766 plus the local Q221 patch
Where: The formatter/structure pytest command in report-nfc-q221.md
Observed: The user-level test-root declaration is empty. The shell inherited the host's fixed root and explicitly set TEMP, TMP and TMPDIR to its existing temp child, but pytest created its scratch directory and two empty temporary files in the worktree root.
Expected: Local test scratch stays in the declared fixed test area, per CONTRIBUTING.md.
Evidence: The initial worktree was clean. Read-only directory metadata identifies these new scratch artifacts as created during this pytest invocation. The cause of the fallback is not confirmed; the sandbox permits writes only in this worktree.
Owner: host environment
Resolution: Pytest completed with 241 passed and 3 pre-existing harness failures. Scratch paths and all symbolic-link targets were verified inside the worktree. Automatic approval review rejected two native PowerShell cleanup attempts, including literal absolute paths, with only "blocked by policy" and no specific reason. A final read confirms the two empty files are gone, but the pytest directory remains for host cleanup. The host must rerun with a writable canonical test area; this sandbox run is limited behavioral evidence, not the canonical environment gate.
