# BUG-20261003-uismoke-window-closing-reentrant-flake: the re-entrant window close test failed once on a pull-request CI run

Status: fixed
Severity: P3
Found: 2026-10-03, Claude Code commander (Claude Sonnet 5.5), from the pull-request CI run named under Observed; no local
reproduction was attempted.
Where: `NvtFwCombiner.UiSmoke.Tests.WindowLifetimeTests.ClosingEventReentrantCloseDoesNotStackFinalClose`,
`tests/NvtFwCombiner.UiSmoke.Tests/WindowLifetimeTests.Ready.cs`, the final assertions at lines 390-391.
Observed: on the pull-request CI run `37113366585` for the R33-06 waits pull request (a tests-only change that does not
touch `WindowLifetimeTests` or the window code), job `dotnet / build-test` (`111177136601`) reported
`NvtFwCombiner.UiSmoke.Tests.WindowLifetimeTests.ClosingEventReentrantCloseDoesNotStackFinalClose` failed on attempt 1 and
passed on the in-job retry; the job failed with "flaky test has no bug record" under the decision 193 gate. The failure was
`Assert.Equal() Failure: Values differ, Expected: 2, Actual: 1` at `WindowLifetimeTests.Ready.cs` line 390
(`Assert.Equal(2, finalClosingEvents)`), after `window.Close()`, a wait for the `Closed` event and
`Dispatcher.UIThread.RunJobs()`. A passing retry does not establish a fix.
Expected: the original `Closing` is cancelled. The posted final `Closing` proceeds. Calling `Close()` again inside
that handler raises no further `Closing` and cannot close the window early. Exactly one `Closed` follows (ADR 0082).
Evidence: the run, job, attempt outcome, message and failing line come from the job log of
https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/37113366585/job/111177136601, read by the commander on
2026-10-03 (the log text is not stored in Git and GitHub keeps it for a limited time).
Cause: `MainWindow.Lifetime.cs` starts the drain before publishing the cancelled event. When the drain finishes
inline, the phase is already `Closing` and the old test counted that event as final. When it suspends, only the
posted close matches the filter. The test also reentered on different events in the two cases.
Owner: Codex, `feature/1.3.x/steady-tests`.
Resolution: local test correction on 2026-12-26. Record both cancellation flags, reenter on the second event,
check that the window is still open on return, then require `[true, false]` and one `Closed`. The test
passed in a local run on 2026-12-26, and it fails when the final close is raised twice. The CI interleaving was
not reproduced.
