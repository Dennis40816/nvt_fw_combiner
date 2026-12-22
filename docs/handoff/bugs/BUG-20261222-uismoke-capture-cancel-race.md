# BUG-20261222-uismoke-capture-cancel-race: the capture cancel case could publish before the window closed

Status: fixed
Severity: P3 (test race; no product failure is known)
Found: 2026-12-22, Claude Code NFC session (Claude Sonnet 5.6), from the `1.3.0` push run `50936703532`
(job `157243039186`, shard `dotnet / test (ui-part3)`) at `1599130b`
Where: `NvtFwCombiner.UiSmoke.Tests.DesktopCaptureTests.CaptureLeavesHistoryPreferencesAndLocalStateByteIdentical`,
case `outcome: "cancel"`, `tests/NvtFwCombiner.UiSmoke.Tests/DesktopCaptureTests.cs`
Observed: attempt 1 failed with `Expected: 70, Actual: 0` on the capture exit code. The retry passed, so the gate
marked the test flaky and `dotnet / build-test` failed with "flaky test has no bug record".
Expected: closing the window before publication ends the capture with exit code 70, per the exit code list in
`UiLaunchOptions.Capture.cs`.
Evidence: the test waited for the frame request and then closed the window. The headless render timer can complete
that frame before the test resumes, so the capture publishes and records exit code 0 first. Not reproduced locally.
Owner: NFC session, `feature/1.3.0/capture-cancel-flake`
Resolution: the cancel case now holds the report read, the same method
`CancelledReportLoadExits70WithoutPngAndClosesOnce` uses, and closes the window while the read is pending. Publication cannot start before the close. All
assertions are unchanged.
Release impact: board decision 193 makes the release source CI reject any observed flaky test, so the race is
removed rather than only recorded.
