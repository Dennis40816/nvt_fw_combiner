# BUG-20261202-uismoke-local-state-notice-reason-flake: the local-state save notice test showed the older reason once on a pull-request CI run

Status: fixed
Severity: P3
Found: 2026-12-02, Claude Code (Claude Sonnet 5.5), from the pull-request CI run named under Evidence, at
`feature/1.3.0/ui-icedit2@a5e2d825`; no local reproduction was attempted.
Where: `NvtFwCombiner.UiSmoke.Tests.LocalStateSaveNoticeTests.NextAutomaticSaveClearsOnlyItsOwnFailure`,
`tests/NvtFwCombiner.UiSmoke.Tests/LocalStateSaveNoticeTests.cs`, line 166 at `a5e2d825`.
Observed: after the preferences save was made to fail and the notice detail tooltip listed the preferences state, the
notice detail still gave the reason of the earlier report history failure (disk full) instead of the file-in-use reason.
The test failed on attempt 1 and passed on the in-job retry; the job then failed with "flaky test has no bug record". A
passing retry does not establish a fix.
Expected: once the preferences failure is listed, the notice detail gives its reason, and the test passes on its first
attempt, per the summary of that test.
Evidence: run `46850352178`, job `dotnet / build-test` (`143366628629`),
https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/46850352178/job/143366628629, read on 2026-12-02. The pull
request did not change the test or the local-state save notice.
Cause: the failing test switched the language while the report history save still failed, and waited only for the notice
title. A language change also relocalizes the loaded report (`ReportPresentationViewModel.ApplyLanguageChanged`), which
later raises `ReportHistoryCount` and so queues another history save. Preferences and history save independently. If the
second history failure is applied after the preferences failure, it becomes the latest failure again
(`LocalStateSaveNoticeViewModel.ObserveSave`), so the notice correctly gives the disk-full reason. Both targets stay
listed, so the wait for the preferences label cannot tell the two orders apart. The product behaves as designed; the test
did not control the order.
Confirmed and inferred: the code allows this order, and the work on pull request #804 reproduced the two reported reasons
on demand by holding the history write across the language switch. The log of the failed run has no order of events, so
that this order occurred in that run is inferred.
Owner: PC-NFC-UI.
Resolution: fixed by `74a5d921306cd4abd295e476650b439f7ea8d41f`, merged in `7876516ff852b34a10846e0b8f06a00277247517`
(pull request #804, 2026-12-03). That commit switches the language only after the history save has succeeded.
