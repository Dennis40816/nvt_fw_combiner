# BUG-20261210-uismoke-history-ready-timeout-under-load: UiSmoke window tests time out waiting for report history on a loaded machine

Status: fixed (test-side, in the commit that adds this record); reopen if the history wait times out again
Severity: P3
Found: 2026-12-10, Claude Code (Claude Opus 5.5), while auditing recurring UiSmoke timeouts, at
`feature/1.3.0/ui-smoke-timeout`@`5290ccce3`
Where: `ReportControlTestHost.AwaitHistoryReadyAsync`, `tests/NvtFwCombiner.UiSmoke.Tests/ReportControlTestHost.cs`
line 31. The helper has 99 calls in UiSmoke window tests and test hosts.
Observed: local UiSmoke runs fail window tests with `System.TimeoutException` at that line, before the test reaches
what it checks. The wait allowed 10 seconds. The same tests pass when run again.
Expected: a UiSmoke test fails only for the behavior it checks (`tests/AGENTS.md`: tests must be deterministic).
Evidence: 410 UiSmoke result logs under `D:/NvtFwCombiner-TestArea` (two folder levels deep), 2026-10-28 to
2026-12-10. They hold 307 `TimeoutException` failures, and 287 of them are at this wait. In 13 runs this timeout
was the only failure. A later run in the same folder ran 147 of the timed-out cases again: 130 passed and 3 failed
again. The timed-out tests ran 10 to 33 seconds, so some of them spent up to 23 seconds before the wait started.
The other timeout sites (20 in total) belong to two branch states and do not recur. The run
`ic-int4/p2-UiSmoke.txt` (2026-12-03) is a separate case: the canonical catalog could not publish, and 130 tests
each waited the full 10 seconds for a history stage that never starts.
Cause: the wait covers the whole window startup: catalog, startup inputs, then the optional stages (history,
diagnostics, external environment, and the warm-up of five page views). All headless tests share the one Avalonia
headless UI thread, and xUnit runs test collections in parallel, so concurrent window startups queue on that
thread. When other builds load the machine, a startup takes longer than 10 seconds. The product starts one window,
so this does not show that the product is slow.
Owner: Claude Code (Claude Opus 5.5), `feature/1.3.0/ui-smoke-timeout`
Resolution: test-only fix. The helper also stops waiting when `MainWindow.StartupWork` ends. A startup that ends
without history (for example after a failed catalog) now fails the existing history-state assertion at once. The
time limit is 60 seconds and only stops a startup that hangs. The product is unchanged. Headless runs of this
change while other heavy jobs shared the machine: Architecture 702 passed; UiSmoke 3,073 passed before the
runner's 60-minute limit, and the 428 tests of the classes it did not reach passed in a second run, 0 failed.
The load-only timeout cannot be reproduced on demand, so no failing regression test was added.
