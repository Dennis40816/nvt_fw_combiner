# BUG-20261225-repository-real-probe-cleanup-flake: repository tests delete their workspace while a probe child is still alive

Status: fixing
Severity: P3 (test flake; no product failure is known)
Found: 2026-12-25, Claude Code PC-NFC (Claude Sonnet 5.6), while diagnosing N-143, at `1.3.x`@`36e0f8756`
Where: `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemManagedVersionRepositoryTests*.cs`, the five
cases that start a real probe child: `LocalFolderUpgradeLabSurvivesRelocationAndOfflineSwitching`,
`RealCandidateProcessFailureRollsBackToVerifiedPriorVersion` (two cases),
`RealCrashAfterReadyDoesNotTriggerAutomaticRollback` and `RepositoryLeaseRemainsStableThroughManagedProcessStart`.
Observed: all five cases failed together in CI runs `51199770075` and `51296368591`, both in the job
`testdata / nvt-testdata mirror (core)`. The log gives only `IOException` and `UnauthorizedAccessException`, which
match workspace deletion. Both runs also had hang or crash attachments, so the verifier refused a retry.
Earlier occurrence: the same five cases failed in run `46349007299`, in `dotnet / test (core)`, as recorded in
[BUG-20260929-repository-lease-test-hang](BUG-20260929-repository-lease-test-hang.md). Four could not delete the
application lifetime lock and one `NvtFwCombiner.exe`, which points to a child that still ran.
Expected: a test deletes its workspace only after the probe child it started has exited, as the application process
tests already do (`AnonymousPipeManagedApplicationProcessTests`, before this change).
Evidence:

- Local, 30 rounds of the class on 4 CPUs beside other test assemblies: 1 round failed. The `exit-candidate` case could
  not delete `Nvt.Core.dll` (`UnauthorizedAccessException`). 30 rounds of the class alone had no failure.
- The accepted probe child stays alive about 200 ms after it reports ready. The tests waited a fixed 500 ms, or not at
  all in the lease case, and `TempWorkspace.Dispose` then retried for 450 ms.
- Forced case: with the probe changed to stay 3 s, the old tests failed 4 of 5 cases, three of them on `Nvt.Core.dll`.
  The tests that wait for the process to exit passed 5 of 5.

Most likely cause (not proven for the CI runs): a loaded runner needs longer than these fixed waits to end the child.
No run has shown which process held the file.

Not explained: the hang or crash attachments. A forced cleanup failure creates none, so another event creates them.
The mirror job uploads no test evidence. Related records:
[BUG-20260929-repository-lease-test-hang](BUG-20260929-repository-lease-test-hang.md),
[BUG-20261029-lifetime-lock-closes-after-confirmed-termination](BUG-20261029-lifetime-lock-closes-after-confirmed-termination.md),
[BUG-20261213-invalid-utf8-ready-signal-lifetime-lock-flake](BUG-20261213-invalid-utf8-ready-signal-lifetime-lock-flake.md).
Measured cause (2026-12-25, `1.3.x`@`880086640`): a probe process can report `Process.HasExited` while its process
object is not yet signaled, so its images are still held.

- `DistributionLauncherLayoutTests.FreshLauncherEntryInstallsAndReachesReady` fails in the same way on
  `NvtFwCombiner.Bootstrap.exe`; nothing waited for that child. In 4 of 24 runs the delete was refused,
  `HasExited` was true and `WaitForExit(0)` false, and the delete succeeded right after `WaitForExit`
  returned (93 ms to 10.9 s).
- Upgrade lab: waiting for the marker process to be signaled was not enough (1 of 16 and 1 of 24 runs still failed).
  At a failure four probe processes reported exited but not signaled, one of them held `Nvt.Core.dll`, and the files
  were free about 1.2 s later.
- Why the teardown takes this long was not measured.

Change: the tests wait until the `.exe` and `.dll` files under the directory can be opened for write, with a 60 s
bound that names the held files (`tests/NvtFwCombiner.TestSupport/ExecutableImageRelease.cs`). The two older waits
of the same kind use it too. Result under 8 busy CPU processes, 12 runs of each case: before, the upgrade lab failed
2 and the launcher case 5; after, no delete failed. The upgrade lab failed 1 run for another reason, recorded in
[BUG-20261225-upgrade-lab-termination-unconfirmed](BUG-20261225-upgrade-lab-termination-unconfirmed.md).

Recurrence after the change (2026-12-25T18:47Z, run `51830073982`, job `160236774681` `dotnet / test (core)`,
pull request head `b4ae69d00c5b7e09b9a572ac632514f84da11544` of nfc#1398, whose base holds `65f8e825d`):
`NvtFwCombiner.Infrastructure.Tests.VersionManagement.FileSystemManagedVersionRepositoryTests.RepositoryLeaseRemainsStableThroughManagedProcessStart`
failed on its first attempt and passed when retried. The job log shows only the flaky report, with no exception type
or message, so this entry does not show that the cause is the same. The pull request changes no code under test.

Recurrence with the change in place (2026-12-27T23:30Z, run `52188377347`, job `161382302930`
`dotnet / test (core)`, pull request head `f7d31368a0f10e33907b15ca7c7ade3f8ac65711` of nfc#1455). The head holds the
`ExecutableImageRelease` waits. The test result counts 4 failed tests and the job log names three, each with
`System.AggregateException`:

- `NvtFwCombiner.Infrastructure.Tests.VersionManagement.FileSystemManagedVersionRepositoryTests.LocalFolderUpgradeLabSurvivesRelocationAndOfflineSwitching`
- `NvtFwCombiner.Infrastructure.Tests.VersionManagement.FileSystemManagedVersionRepositoryTests.RealCandidateProcessFailureRollsBackToVerifiedPriorVersion`
- `NvtFwCombiner.Infrastructure.Tests.VersionManagement.FileSystemManagedVersionRepositoryTests.RealCrashAfterReadyDoesNotTriggerAutomaticRollback`

In the same job
`NvtFwCombiner.Infrastructure.Tests.VersionManagement.BootstrapProgramSeedExitTests.MissingOrMalformedStateAndSeedExitInvalidStateWithoutChangingFiles`
did not finish (hang or crash evidence), so the verifier refused a retry. The job log shows no message or stack. The
pull request changes no version management, Launcher or child process file. The root cause is not proven.

Later recurrences, read on 2027-01-02 from failed job logs. All four heads hold the `ExecutableImageRelease` waits. In
each job `LocalFolderUpgradeLabSurvivesRelocationAndOfflineSwitching` and
`RealCandidateProcessFailureRollsBackToVerifiedPriorVersion` failed with `System.AggregateException`, and
`BootstrapProgramSeedExitTests.MissingOrMalformedStateAndSeedExitInvalidStateWithoutChangingFiles` did not finish, so
the verifier refused a retry. This matches the 2026-12-27 recurrence, except that
`RealCrashAfterReadyDoesNotTriggerAutomaticRollback` did not fail in these four. It does not show a root cause.

| Job start (UTC) | Run / job | Head | Holds `0c544a9c5` (longer deadlines) |
|---|---|---|---|
| 2026-12-29 19:38 | `52598277260` / `162757496290` `dotnet / test (core)` | `1e255558b` | no |
| 2026-12-31 18:13 | `53014755363` / `164153695762` `testdata / nvt-testdata mirror (core)` | `82a3915d9` (`1.3.x`) | no |
| 2027-01-01 01:13 | `53067518169` / `164327226086` `dotnet / test (core)` | `4954d66ea` | yes |
| 2027-01-01 01:31 | `53069394349` / `164333293253` `dotnet / test (core)` | `330de80e4` (`1.3.x`) | yes |

There are at least four: cancelled runs and runs that a re-run turned green were not read.

Recurrence on the merged head (2027-01-02T02:36Z, run `53236765069`, `dotnet / test (core)`, `1.3.x`@`f7dce4bcd`):
`RealCandidateProcessFailureRollsBackToVerifiedPriorVersion` failed with `System.AggregateException` and the seed exit
test did not finish.

Durations read on 2027-01-02 from the uploaded TRX files of runs `53069394349` and `53236765069`. In both runs the
`timeout-candidate` case took 40.6 s and the `exit-candidate` case 80.6 s, and in the first run the upgrade lab took
82.4 s. Each is the ready deadline of that test (20 s or 60 s) plus about 20 s. A hypothesis, not proven: the start
worker did not finish within the deadline plus the 10 s cleanup wait, and the test then waited 10 s for the child to
exit. One local run of the whole Infrastructure project with the CI xUnit settings on four logical CPUs gave 21.6 s,
2.2 s and 7.2 s for these cases, and nothing hung.

Change for the next occurrence: the CI failure list names the source file and line of a failed test. When a run of
the core test shard ends with hang or crash evidence, the job log also lists the method names of the latest sampled
managed stacks (see [Hang diagnostics](../../ci/pull-request-ci.md#hang-diagnostics)). Neither change fixes the cause.

To check the close condition, read two places. A `Flaky test` annotation names a test that a retry turned green. On a
first run attempt, no annotation names a test that stayed failed, so also read the logs of failed jobs. Take the runs of
the `ci` workflow for a date range, and check that the number of runs read equals the API `total_count`.

Owner: Claude Code PC-NFC, `feature/1.3.x/test-file-release`
Resolution: none yet. The failure recurred after the change; close only after later CI runs show no recurrence.
