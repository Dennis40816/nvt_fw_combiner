# BUG-20261202-windows-powershell-example-timeout: Windows PowerShell example script timed out on one CI run

Status: open
Severity: P3
Found: 2026-12-02, Claude Sonnet 5.5 session reading CI logs of pull request 778 at `6750b170cc4b959ba70deed375a2ab50eb7d7133`
Where: `tests/scripts/test_user_script_environment.py::WhitelistedScriptExamples::test_windows_powershell_example` (also written as `WhitelistedScriptExamples.test_windows_powershell_example`)
Observed: in lane `repository-scripts-s-z` of workflow run 46774469252 the test failed with `subprocess.TimeoutExpired`. The command was `powershell.EXE -NoLogo -NoProfile -NonInteractive -File example.ps1 request.json` and it timed out after 60 seconds. The lane failure then failed `python / repository policy (repository-scripts-s-z)` and `python-worker / verify`.
Expected: the example script finishes in a few seconds and writes `work.bin` and `result.json`.
Evidence: the same pull request changes no user-script host code, no example script and no test of this class. It changes only the baseline file `scripts/code_size_policy.py` among the scripts. The failure is one slow `powershell.exe` start on a hosted runner. The root cause is not confirmed. No local reproduction was run.
Owner: unassigned. The pull request author did not change this test.
Resolution: none yet. A fresh workflow run on the same code decides whether this recurs. If it recurs, check the runner start time of Windows PowerShell and whether the 60 second limit in `run_script` is too tight for a cold start.
Recurrence: 2026-12-11, pull request 904 at `13bf9bf4e8b067026678801eeb2ab9538e996ee0`, workflow run 48627451042, lane `repository-scripts-s-z`. The same test timed out after 60 seconds with `subprocess.TimeoutExpired`. The other 1567 tests in the lane passed. Pull request 904 changes only the Golden notice surface in the Avalonia view and its UI tests. It does not touch the user-script host, the example script or this test. This is the second occurrence, so the 60 second cold-start limit is the next thing to check.
Recurrence: 2026-12-11, pull request 907 at `d9d0fd75d8b3a33d8c9cdf5b2e6214dc9c938731`, workflow run 48708321230, lane `repository-scripts-s-z`. The same test failed with `subprocess.TimeoutExpired`. The other 1569 tests in the lane passed. Pull request 907 changes NT51951 LDC and AB TPFW routes, their test pins and documents. It does not touch the user-script host, the example script or this test. This is the third occurrence. The 60 second cold-start limit is still the next thing to check, in separate work.
