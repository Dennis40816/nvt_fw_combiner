# BUG-20261210-ui-watchdog-orphan: Aborted UI tests leave a test host locking build outputs

Status: open
Severity: P2
Found: 2026-12-10, primary Codex runtime (model not exposed), while validating the retirement patch based on `db1a4792e`.
Where: The narrow test runner's UI inactivity-watchdog path.
Observed: After `desay3-pin1` reported an aborted UI run, its test executable remained alive. `desay3-pin2-diag` then failed with MSB3021/MSB3027 while copying seven dependencies into the UI test output directory.
Expected: Timeout cleanup must finish the owned test process tree before releasing the workload slot, consistently with the shared child-process testing contract.
Evidence: The build named PID 60840 as the lock holder. Its executable path was checked against this worktree's exact UI test executable before stopping it. The failed build reported 14 copy errors and ran no tests.
Owner: host runner maintainer; external runner changes are outside this worktree's authority.
Resolution: The owned orphan was stopped locally. A fresh build is still required; local heavy-work slots are exhausted. No external runner or product code was changed for this finding.

Follow-up: `desay4-diag1`, `desay4-diag2`, `desay4-fix1` and `desay4-ui1` rebuilt successfully after executable-path checks found no leftover worktree process. This clears the local DLL-lock symptom; watchdog cleanup ownership remains with the external runner maintainer.
