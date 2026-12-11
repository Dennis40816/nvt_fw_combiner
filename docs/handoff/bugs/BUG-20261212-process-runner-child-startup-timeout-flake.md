# BUG-20261212-process-runner-child-startup-timeout-flake: three process-runner tests timed out once on CI attempt 1

Status: open
Severity: P3 (test flake; the retry passed and no product behavior changed)
Found: 2026-12-12, Claude Code PC-NFC (Claude Opus 5.5), on PR 913 at `f0a91431b8e74cdd1e98c46bc9daad9f210ae7c3`,
CI run `48813511105`, job `dotnet / build-test` (`150110336892`). Each test failed on attempt 1 and passed on the retry.
The CI flaky-test gate requires this record before merge.
Where: `tests/NvtFwCombiner.Infrastructure.Tests/ExternalTools/SystemExternalProcessRunnerTests.cs`.
Observed:

- `NvtFwCombiner.Infrastructure.Tests.ExternalTools.SystemExternalProcessRunnerTests.RunAsyncTimeoutKillsChildProcessBeforeReturning`:
  "The test process exited before publishing readiness: exit=-1, timedOut=True, stderr=" (line 323).
- `NvtFwCombiner.Infrastructure.Tests.ExternalTools.SystemExternalProcessRunnerTests.RunAsyncCancellationKillsChildProcessBeforeThrowing`:
  the same readiness message (line 323).
- `NvtFwCombiner.Infrastructure.Tests.ExternalTools.SystemExternalProcessRunnerTests.RunAsyncBoundsAndDrainsBothOutputStreams`:
  `Assert.Equal(0, result.ExitCode)` saw `-1` (line 200).

Expected: each child PowerShell script starts, reports readiness or exits 0 within its timeout.
Evidence: all three runs report the runner's timeout result (exit -1, timedOut true) before the child wrote anything.
The likely cause is a slow PowerShell child start on the CI runner while other tests ran in parallel. This is inferred, not reproduced.
PR 913 changes no code under `ExternalTools` and no Infrastructure test.
Owner: unassigned.
Resolution: none yet. Close only after a fix, or after later CI runs show no recurrence and the commander agrees.
Related: [earlier process-runner drain flake](BUG-20261002-nt51927-fw132-evidence-build-flake.md).
