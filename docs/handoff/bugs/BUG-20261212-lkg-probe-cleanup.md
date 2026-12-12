# BUG-20261212-lkg-probe-cleanup: LKG probe workspace cleanup failed after READY

Status: open
Severity: P3
Found: 2026-12-12, Codex GPT-6, feature/1.3.0/05c-bootstrap-lifetime over `ba5036a9`
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.AnonymousPipeManagedLauncherProcessTests.CandidateStartFailureThenLkgReadyStillEmitsExactlyOneAdmission`
Observed: `TempWorkspace.Dispose` failed at line 62 with `UnauthorizedAccessException` for `NvtFwCombiner.Launcher.exe`.
Expected: The workspace can be removed after the probe reports READY.
Evidence: The first VersionManagement run failed during cleanup. The test passed in isolation and in the serial run (679/679). The probe waits after sending READY (`tests/NvtFwCombiner.ReadyProbe/Program.cs:352-361`). The source of the access denial is unconfirmed.
Owner: unassigned
