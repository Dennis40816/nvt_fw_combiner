# BUG-20261213-bootstrap-accepted-outer-job-lifetime-lock-flake: test cleanup found the bootstrap lifetime lock still open once on CI

Status: open
Severity: P3 (test flake; no product failure is known)
Found: 2026-12-13, Claude Code PC-NVT-Core (Claude Opus 5.5), on PR 957 at `012020a601de6c8a8feaafd3a9bf821fab3faa42`,
CI run `49036860238`, job `dotnet / test (core)` (`150834494985`). The test failed on attempt 1 and passed on the
retry, so the decision 193 gate marked it flaky and the finalizer job `dotnet / build-test` (`150851061804`) failed
with "flaky test has no bug record". PR 957 changes no code under `VersionManagement` and no file of this test class.
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.AnonymousPipeManagedApplicationProcessTests.BootstrapSuccessReleasesAcceptedOuterJobDescendant`,
case `behavior: "tree-root-rollback", expected: RolledBack, exitCode: 1`,
`tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/AnonymousPipeManagedApplicationProcessTests.Bootstrap.Descendants.cs`
(the test starts at line 220; the stack trace names line 257, where its `TempWorkspace` scope ends).
Observed: on attempt 1 the test body finished, then `TempWorkspace.Dispose()`
(`tests/NvtFwCombiner.TestSupport/TempWorkspace.cs`, line 62) failed to delete the workspace with
`System.IO.IOException: The process cannot access the file 'bootstrap-state.json.bootstrap-lifetime.v1.lock'
because it is being used by another process.`
Expected: when the test ends, no process holds the bootstrap lifetime lock, so the workspace can be deleted.
Likely cause (inferred from the code, not reproduced): the test ends right after its `finally` block terminates the
grandchild process. It does not wait for the bootstrap lifetime lease to be free before the workspace is deleted.
`SequentialBootstrapFailurePreservesPriorAcceptedDescendant` in the same file does wait
(`WaitForBootstrapLifetimeExitAsync`, line 321). This is the same window as
[BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake](BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake.md),
which pull request 660 fixed for that one test.
Proposed fix (test only): after `TerminateProcess(childId)`, call
`WaitForBootstrapLifetimeExitAsync(Path.Combine(workspace.Root, "bootstrap-state.json"))` before the workspace scope
ends, as the sequential test does.
Owner: unassigned.
Resolution: none yet. Close only after the test fix merges, or after later CI runs show no recurrence and the
commander agrees.
Related: [BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake](BUG-20261029-sequential-bootstrap-lifetime-lock-dispose-flake.md),
`BUG-20261213-invalid-utf8-ready-signal-lifetime-lock-flake` (added by PR 961, not yet on `1.3.0`).
Release impact: board decision 193 makes the release source CI reject any observed flaky test, even with this
record.
