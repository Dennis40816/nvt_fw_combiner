# BUG-20261003-uismoke-optional-drain-timeout-flake: the optional-drain timeout test failed once on a pull-request CI run

Status: fixed
Severity: P3
Found: 2026-10-03, Claude Code commander (Claude Sonnet 5.5), from the pull-request CI run named under Observed; no local
reproduction was attempted.
Where: `NvtFwCombiner.UiSmoke.Tests.ShellPreloadSessionTests.OptionalDrainTimeoutInvalidatesLateProgress`,
`tests/NvtFwCombiner.UiSmoke.Tests/ShellPreloadSessionTests.Cancellation.cs` lines 88-137.
Observed: on the pull-request CI run `37099285238` for #545 (a documents-only change; the head of that run was replaced by a
later force-push, and the test file is unchanged by that pull request, so read it at the trunk `45ca90614`), job
`dotnet / build-test` (`111137201845`) reported
`NvtFwCombiner.UiSmoke.Tests.ShellPreloadSessionTests.OptionalDrainTimeoutInvalidatesLateProgress` failed on attempt 1 and
passed on the in-job retry; the job failed with "flaky test has no bug record" under the decision 193 gate. The failure was
`Assert.False() Failure, Expected: False, Actual: True` at `ShellPreloadSessionTests.Cancellation.cs` line 125, the first
`TryRetryOptionalAsync` assertion after the drain. A passing retry does not establish a fix.
Expected: after the 20 ms drain timeout the optional history stage cannot be retried while its worker still runs, so the
assertion holds independent of runner timing.
Evidence: the run, job, attempt outcome and failing line come from the job log of
https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/37099285238/job/111137201845, downloaded and read by the commander
on 2026-10-03 (the log text is not stored in Git and GitHub keeps it for a limited time).
Confirmed in code (2026-12-03): the test and `ShellPreloadSession.cs` are the same at `45ca90614` and `b2d070c9e`.
`StartOptionalAsync` runs the stage worker before it stores the worker's task in `_active`. The test worker signals
`started` first, and a plain `[Fact]` can resume on another thread and cancel before the task is stored. The other
workers have already completed, so both drains can miss this one and the retry is then allowed. In the product these
calls run on the UI thread, where this order cannot happen.
Inferred: this order occurred in the failed CI run; its log does not show the scheduling. The 20 ms timeout is not the
cause.
Owner: PC-NFC-UI.
Resolution: fixed by the pull request that adds these lines: the test runs on one `UiThreadTestContext` thread, so it
resumes only after the task is stored. The timeout, the assertions and the product are unchanged.
