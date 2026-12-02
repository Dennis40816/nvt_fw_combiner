# BUG-20261202-uismoke-local-state-notice-reason-flake: the local-state save notice test showed the older reason once on a pull-request CI run

Status: suspected
Severity: P3
Found: 2026-12-02, Claude Code (Claude Sonnet 5.5), from the pull-request CI run named under Evidence, at
`feature/1.3.0/ui-icedit2@a5e2d825`; no local reproduction was attempted.
Where: `NvtFwCombiner.UiSmoke.Tests.LocalStateSaveNoticeTests.NextAutomaticSaveClearsOnlyItsOwnFailure`,
`tests/NvtFwCombiner.UiSmoke.Tests/LocalStateSaveNoticeTests.cs`, line 166.
Observed: after the preferences save was made to fail and the notice detail tooltip listed the preferences state, the
notice detail still gave the reason of the earlier report history failure (disk full) instead of the file-in-use reason.
The test failed on attempt 1 and passed on the in-job retry; the job then failed with "flaky test has no bug record". A
passing retry does not establish a fix.
Expected: once the preferences failure is listed, the notice detail gives its reason, and the test passes on its first
attempt, per the summary of that test.
Evidence: run `46850352178`, job `dotnet / build-test` (`143366628629`),
https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/46850352178/job/143366628629, read on 2026-12-02. The pull
request does not change the test or the local-state save notice. The root cause is not established. Hypothesis, not
verified: a report history write failed again after the preferences failure, so the latest unresolved reason was the
older one again, while the test waits only for the preferences label.
Owner: unassigned
Resolution: pending investigation and a merged fix; keep this record open until a fix merges. No code, test or CI fix is
included in this record.
