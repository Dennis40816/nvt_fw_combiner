# BUG-20261130-ici-p2-test-temp: sandbox refuses the requested pytest temp directory

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, running authorized narrow tests at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: pytest `--basetemp` beneath the owner-specified external test area's existing `temp` child.
Observed: Directory creation returns `PermissionError: [WinError 5]` after all four process environment variables are set as requested.
Expected: The sandbox permits the specified temporary test output, or the host runs temp-dependent tests.
Evidence: Explicit external-basetemp attempt reports two setup errors; 20 temp-independent cases subsequently pass with the same external-root preamble. The initial red run used pytest's automatic fallback and is not a canonical test-area pass.
Owner: host/runtime environment.
Resolution: For lane `nfc-ici-p3` the owner explicitly permits worktree temp after external denial. A fresh external write probe is denied; all 121 pytest cases then pass with explicit process TEMP/TMP/TMPDIR and --basetemp beneath the task's worktree temp. That directory is removed at completion. This resolves this delivery's test blocker only; external access remains denied. No verifier guard, persistent environment or permission setting changed. Host canonical verification still uses its external test area.
