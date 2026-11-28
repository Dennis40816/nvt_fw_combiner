# BUG-20261128-uismoke-card-transit-close-timer-flake: a memory card test raced the real 320 ms close timer once on CI

Status: fixed (test-side, in the pull request that adds this record); reopen if it recurs
Severity: P3 (test flake; no product failure is known)
Found: 2026-11-28, Claude Code NFC UI session (Claude Sonnet 5.5), from pull request 715 run `46152698843`
(shard `dotnet / test (ui)`, attempt 1) at `93ebe934`. That pull request changes profiles, not this control or
its tests. The case `(dark: False, above: False)` failed on attempt 1 and passed on the retry, so the decision 193
gate marked the test flaky and `dotnet / build-test` failed with "flaky test has no bug record". Branch of that
run: `feature/1.3.0/nt51925-s0-open@93ebe934`.
Where: `NvtFwCombiner.UiSmoke.Tests.MemoryCoveragePopupTests.CardTransitDoesNotActivateCrossedLegend`,
`tests/NvtFwCombiner.UiSmoke.Tests/MemoryCoveragePopupTests.Lifecycle.cs` (the stack trace names line 214).
Observed: after the pointer left the rail slice for the legend, `Assert.Same(selected, card.DataContext)` read
`null`: the card had already closed.
Expected: the card keeps its content during the 320 ms close grace, and deterministic tests advance that delay
instead of waiting for it, per `docs/governance/change-records/UI-114-TRANSIT-TIMER-SEAM-72.json`.
Cause: leaving the slice starts the control's close grace on a real `DispatcherTimer`. The test's `Render()` runs
dispatcher jobs, so when the move and render take 320 ms or more on a slow runner, the timer fires before the
assertion.
Evidence: adding `Thread.Sleep(400)` between that pointer move and `Render()` failed all four cases locally with the
same assertion, line and `null` value. With the fix and the same delay, all four cases passed.
Next step: none for this test. Some other tests in the class still wait on the real timer; record one separately if
it flakes.
Owner: NFC UI session, `feature/1.3.0/ui-flaky-cardtransit`, 2026-11-28.
Resolution: fixed in the pull request that adds this record. The test now passes `MemoryCoverageCloseScheduler` to
the control, as several other close-timing tests in the class do, and advances it by 320 ms where it expects the card
to close. All 160 `MemoryCoveragePopupTests` passed locally. No product code changed.
Release impact: board decision 193 makes the release source CI reject any observed flaky test, even with this
record.
