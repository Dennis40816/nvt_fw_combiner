# BUG-20261129-immutable-bootstrap-handoff-launch-failed-flake: the immutable bootstrap handoff test returned LaunchFailed once on CI

Status: open; cause not proven
Severity: P3 (test flake; no product failure is known)
Found: 2026-11-29, Claude Code NFC session (Claude Opus 5.5), from pull request 729 run `46181674289` at
`00db576b1` (composition issue snapshot; no version-management code in that pull request's own diff). Job
`dotnet / test (core)` (`141092410478`): the test failed on attempt 1 and passed on the in-job retry, so the
decision 193 gate marked it flaky and `dotnet / build-test` (`141099674766`) failed with "flaky test has no bug
record".
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.AnonymousPipeManagedApplicationProcessTests.ImmutableBootstrapHandoffAcceptsAdmittedCustomRootAndLegacyStaysPinned`,
`tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/AnonymousPipeManagedApplicationProcessTests.Bootstrap.cs`
(the stack trace names line 362, the assertion on the admission outcome).
Observed: on attempt 1 `Assert.Equal() Failure`: expected `ImmutableBootstrapAdmissionOutcome.HealthUnavailable`,
actual `LaunchFailed`. `StartAsync` had already returned a started launch.
Expected: the probe starts, exits without an admission signal, and admission reports `HealthUnavailable`.
Investigation (read-only, Codex `gpt-6.1-sol`, at `8ba28d928`, whose handoff, custody and process-start files equal
`00db576b1`): a started receipt does not prove that the process was created. `LaunchFailed` has three kinds of source
after it: the start task throws an IO, access, invalid-operation or Win32 exception; the task returns no process; or
the Bootstrap exits with 15, 16 or 17 before admission (`StableLauncherHandoff.cs`, `ManagedLauncherEntry.cs`). The
probe's quiet exit in this test is 18, or 24 on a capture failure. Those codes are not 15 to 17. The result keeps
neither the failure stage nor the native error, so the log does not show which path ran. The root cause is not
proven. The attempt-1 result files were not downloaded.
The first two sources also exist in the product start path, so the same failure can stop a real start and show the
existing launcher admission message. No user report of it is known.
Possible relation, not confirmed: `BUG-20261001-stable-launcher-handoff-start-flake` describes a transient custody
failure on a freshly copied launcher in the same handoff. This record does not claim the same cause.
Next step: when the test fails again, keep the attempt-1 result file. Keep the native error in the handoff result, as
`BUG-20261001-stable-launcher-handoff-start-flake` already proposes, before any change to the test or the product code.
Owner: NFC session until the investigation names a fix owner.

## 2026-12-26: Executable-only Bootstrap fixture

Cause: The test copied the ordinary apphost alone into each empty root. Its managed entry assembly was absent,
so a host failure could satisfy the broad `HealthUnavailable` assertion without running the quiet probe.

Correction: Use the existing `ready-probe-single-file` output for both roots. After consuming START and capturing
the lifetime, the quiet probe exits with `StateUnavailable` (18). The test now checks that issue and its encoded
exit code on the custom admission result, alongside the outcome and both path assertions. The legacy restart
still uses its immediate-exit observation. The corrected tests passed locally on 2026-12-26. The historical `LaunchFailed` still
lacks a failure stage or native error.
