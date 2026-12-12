# BUG-20261212-launcher-smoke-closing-window: Closing window can invalidate smoke diagnostics

Status: fixed
Severity: P2
Found: 2026-12-12, owner-supplied smoke failures, reviewed by Codex (GPT-6) on feature/1.3.0/launcher-load-independent-startup@7192d50792b1047e2aa0c980e06c2a6c77003fd4
Where: scripts/smoke-distribution-launcher.ps1, Start-DistributionLauncher
Observed: UI Automation lost the closing window in two runs before smoke read the exit code.
Expected: Continue waiting for process exit when the window disappears. Propagate other failures.
Evidence: The diagnostic FindFirst calls could throw E_UNEXPECTED or element-not-available during teardown.
Owner: Codex, feature/1.3.0/launcher-load-independent-startup
Resolution: Local patch discards the partial snapshot. Six smoke contract tests passed. A dry run covered both closing HRESULTs, ElementNotAvailableException and propagation of two unrelated errors. Packaged smoke pending.
