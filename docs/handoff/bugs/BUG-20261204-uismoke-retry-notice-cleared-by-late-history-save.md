# BUG-20261204-uismoke-retry-notice-cleared-by-late-history-save: a late history save hides the notice the Retry tooltip test injects

Status: fixed
Severity: P3
Found: 2026-12-04, Claude Code PC-NFC-UI (Claude Sonnet 5.5), while reading a red pull-request CI run, at
feature/1.3.0/script-lane-timeout@2e725b56f
Where: `tests/NvtFwCombiner.UiSmoke.Tests/LocalStateSaveNoticeTests.cs`,
`RetryTooltipStaysClearOfStatusTextAndRail`, the assertion that the notice host is visible after the injected
report-history failure.
Observed: pull-request CI run `47159725263`, job `dotnet / test (ui)` (`144443522577`), reported
`RetryTooltipStaysClearOfStatusTextAndRail(width: 980, height: 640, chinese: True)` failed on attempt 1 with
`Assert.True() Failure` at line 569 (`host.IsEffectivelyVisible`). The shard had too little time left for the in-job retry.
The pull request changes only CI workflow and verifier files.
Expected: the injected failure keeps the notice visible until the test has taken its layout and tooltip evidence.
Evidence: a language change republishes the report history, and the window queues one more history save for it. The test
waited only for the preference save. When that history save succeeded after the injection, its outcome cleared the
injected report-history failure. Reproduced locally on 8a5a0d80c on 2026-12-04: holding that history write until after
the injection failed all three `chinese: True` rows at the same assertion, and the three `chinese: False` rows passed.
Owner: PC-NFC-UI, feature/1.3.0/ui-notice-race
Resolution: fixed by the commit that adds this record. The test waits until the history saves have reported and delivers
their outcomes before it injects the failure. All 33 `LocalStateSaveNoticeTests` rows passed locally on 2026-12-04. No
product code changed.

This is a different failure from `BUG-20261003-uismoke-retry-tooltip-open-timeout-flake`, which is the later wait for
the tooltip to open in the same test. That record stays open.
