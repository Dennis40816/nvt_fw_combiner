# BUG-20261213-invalid-utf8-ready-signal-lifetime-lock-flake: test cleanup found the application lifetime lock still open once on CI

Status: fixed
Severity: P3 (test flake; no product failure is known)
Found: 2026-12-13, Claude Code PC-NFC (Claude Opus 5.5), on PR 961 at `67a28e60d365f80e2c3d4082796ff5ab59d77103`,
CI run `49035550550`, job `dotnet / test (core)` (`150829605688`); the finalizer job `dotnet / build-test`
(`150841920757`) then failed with ".NET CI test producer failed". PR 961 changes no code under `VersionManagement`
and no file of this test class.
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.AnonymousPipeManagedApplicationProcessTests.InvalidUtf8ReadySignalIsRejected`,
`tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/AnonymousPipeManagedApplicationProcessTests.cs`
(the test starts at line 201; the stack trace names line 214, where its `TempWorkspace` scope ends).
Observed: on attempt 1 the test body finished, then `TempWorkspace.Dispose()`
(`tests/NvtFwCombiner.TestSupport/TempWorkspace.cs`, line 62) failed to delete the workspace with
`System.IO.IOException: The process cannot access the file 'version-manager.v1.json.application-lifetime.v1.lock'
because it is being used by another process.`
The shard also found hang/crash attachments, so the verifier refused the retry
("CI hang/crash evidence prohibits retry; see attempt-1"). There was no attempt 2.
Expected: when the test ends, no process holds the application lifetime lock, so the workspace can be deleted.
Likely cause (inferred from the code, not reproduced): the sibling tests in this class that start a probe process
wait for the application lifetime lease to be free before the workspace is deleted
(`WaitForApplicationLifetimeExitAsync`, lines 33, 65, 193, 233 and 256). `InvalidUtf8ReadySignalIsRejected` did not
wait. When the product returns `InvalidReadySignal`, the probe process can still hold its handle to the lock for a
short time. This is the same window as
[BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake](BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake.md),
for the application lock instead of the bootstrap lock.
Owner: Codex, `feature/1.3.x/steady-tests`.
Resolution: local correction of the missing wait on 2026-12-26. The probe writes its PID after capturing the
application lifetime and before sending malformed bytes. The test passes `processMarker` and awaits
`WaitForApplicationLifetimeExitAsync` for both lease release and process exit before asserting `InvalidReadySignal`.
The log does not identify the lock holder. The test passed five local runs on 2026-12-26.
Related: [BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake](BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake.md).
Release impact: board decision 193 makes the release source CI reject any observed flaky test, even with this
record.
