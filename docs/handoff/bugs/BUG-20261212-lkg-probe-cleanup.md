# BUG-20261212-lkg-probe-cleanup: LKG probe workspace cleanup failed after READY

Status: open
Severity: P3
Found: 2026-12-12, Codex GPT-6, feature/1.3.0/05c-bootstrap-lifetime over `ba5036a9`
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.AnonymousPipeManagedLauncherProcessTests.CandidateStartFailureThenLkgReadyStillEmitsExactlyOneAdmission`
Observed: `TempWorkspace.Dispose` failed at line 62 with `UnauthorizedAccessException` for `NvtFwCombiner.Launcher.exe`.
Expected: The workspace can be removed after the probe reports READY.
Evidence: The first VersionManagement run failed during cleanup. The test passed in isolation and in the serial run (679/679). The probe waits after sending READY (`tests/NvtFwCombiner.ReadyProbe/Program.cs:352-361`). The source of the access denial is unconfirmed.
Owner: unassigned

## 2026-12-15 Task 30c observation

Source: `feature/1.3.0/30c-vme-sample` over `400172322d51a6672201fbd7b5195bc9b89f22ba`, Codex GPT-6.
The selected Infrastructure run produced 555 passed and 12 failed results before its identified test worker was stopped after more than seven minutes without output or CPU progress. The run is partial/aborted, not a completed pass. All twelve observed failures were `TempWorkspace.Dispose` IOExceptions for launcher lifetime lock files.

A clean baseline export of `400172322` reproduced `CandidateStartFailureThenLkgReadyStillEmitsExactlyOneAdmission` in isolation with the same `state.json.launcher-lifetime.v1.lock` IOException. A comparison of the other eleven failed cases produced 9 passed/2 failed on baseline and 10 passed/1 failed on candidate. `InvalidPeLauncherIsTypedStartFailure` failed on both; `ManagedLauncherClearsMalformedIdentityAndStillReachesReady` failed on baseline but passed on candidate in this narrower scope. The remaining nine broad-run failures passed in both narrower comparisons. This demonstrates scope-sensitive cleanup behavior; it does not establish the exact cause or certify the full selected lane.

The baseline broad run was stopped after two other process-cleanup failures to narrow the comparison; no product process implementation or test expectation was changed. Evidence: Task 30c `lane-Infrastructure.trx`, `baseline-Infrastructure.trx`, `baseline-exact-cleanup.trx`, `baseline-exact-remaining.trx`, and `candidate-exact-remaining.trx`. The migrated experience's focused cases and both real-filesystem environment self-tests passed. This issue remains open and outside the sample's fix scope.
