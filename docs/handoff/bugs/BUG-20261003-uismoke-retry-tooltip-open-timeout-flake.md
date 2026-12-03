# BUG-20261003-uismoke-retry-tooltip-open-timeout-flake: the Retry tooltip test failed once on a pull-request CI run

Status: suspected
Severity: P3
Found: 2026-10-03, Claude Code commander (Claude Sonnet 5.5), from the pull-request CI run named under Observed; no local
reproduction was attempted.
Where: `NvtFwCombiner.UiSmoke.Tests.LocalStateSaveNoticeTests.RetryTooltipStaysClearOfStatusTextAndRail`,
`tests/NvtFwCombiner.UiSmoke.Tests/LocalStateSaveNoticeTests.cs`, the wait for the tooltip to open (line 567 in the failing
revision, the helper `WaitUntilAsync`).
Observed: on the pull-request CI run `37116257149` for the R33-06 waits pull request (a tests-only change that does not
touch `LocalStateSaveNoticeTests`), job `dotnet / build-test` (`111185000111`) reported
`NvtFwCombiner.UiSmoke.Tests.LocalStateSaveNoticeTests.RetryTooltipStaysClearOfStatusTextAndRail(width: 1920, height: 1080, chinese: False)`
failed on attempt 1 with `System.Threading.Tasks.TaskCanceledException : A task was canceled.` raised by `WaitUntilAsync`
(called from line 567, `await WaitUntilAsync(() => ToolTip.GetIsOpen(retry), TimeSpan.FromSeconds(5))`) and passed on the
in-job retry; the job failed with "flaky test has no bug record" under the decision 193 gate. A passing retry does not
establish a fix.
Expected: after the pointer moves onto the Retry button, the tooltip opens within the five second wait on any runner, and
the test passes on its first attempt.
Evidence: the run, job, attempt outcome, message and failing line come from the job log of
https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/37116257149/job/111185000111, read by the commander on
2026-10-03 (the log text is not stored in Git and GitHub keeps it for a limited time). The log records nothing about the
pointer hit or the tooltip state.
Investigation (code reading on 2026-12-03): the root cause is not established. The Retry button does not enable
`FocusToolTipBehavior`, so that behavior cannot have closed or suppressed this tooltip. The test only moves the pointer,
and the tooltip opens after its show delay, which a forced render does not skip. A stale pointer position, a disabled or
hidden host and a timer that was not delivered remain possible; none is shown. Setting the delay to zero or forcing the
tooltip open would hide the question instead of answering it.
Owner: PC-NFC-UI.
Resolution: keep this record open until a cause is proven and its fix merges. The test now replaces the bare cancellation
on this wait with a message that states the pointer position, the hit control and its ancestors, the button state and the
tooltip state at the timeout. It changes no wait, retry or assertion. Use that message from the next failure.
