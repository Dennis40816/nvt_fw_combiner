# BUG-20261211-ldcver-shell-text-size-pin: Combined LDC version stack retains an outdated size baseline

Status: open
Severity: P3
Found: 2026-12-11, Codex primary, while running task2's Python selection at feature/1.3.0/nt51951-ldc-version-stack@842d5cec409f3d68c0ae8fd7803539654310d2cb plus the local stack.
Where: scripts/code_size_policy.py, HOTSPOT_LINES entry for ShellTextResources
Observed: The measured aggregate is 3089 nonblank lines; the baseline is 3086. `test_repository_enrollment_matches_current_measurement` fails. The selected six-file pytest run has 501 passes and this one failure.
Expected: The exact measurement and its baseline agree after applicable owner approval, per ADR 0080 item 17. The three added lines declare and localize the LDC version label.
Evidence: out/v3-python-python.log; `git diff HEAD --` the ShellTextResources Settings and Localized files. Commit 7367083e4 already pins 3089, but that does not establish approval for this combined head.
Owner: Integrating session and project owner.
Resolution: Pending the owner decision requested during this run. No threshold increase, test exclusion, or unrelated source compression has been applied.
