# BUG-20261208-uismoke-save-notice-history-count: the save-notice test reads history while a language-change save can still run

Status: open
Severity: P3
Found: 2026-12-08, PC-NFC-UI, in a full UiSmoke run on the head of pull request H3 (3471 of 3472 passed).
Investigated by Codex (GPT-6) at feature/1.3.0/ui-save-notice-flake@462211c5e
Where: `tests/NvtFwCombiner.UiSmoke.Tests/LocalStateSaveNoticeTests.cs`,
`NextAutomaticSaveClearsOnlyItsOwnFailure`, the final persisted-history count assertion.
Observed: one failure in a 3472-test full run: `Assert.Equal() Failure: Values differ`, expected `2`. The class subsequently passed alone (33 of 33). The actual count was not kept; only the expected value `2` is known.
Expected: the assertion reads the two saved reports after all history writes caused by this test have finished.
Evidence: `MainWindowViewModel.ApplyTextResources` calls `Reports.ApplyLanguageChanged`, which starts
`RelocalizeLoadedReportAsync`. Its asynchronous projection finishes with `ApplyRelocalizedReport` and
`NotifyReportHistoryChanged`; `MainWindow.Reports_OnPropertyChanged` then queues another history save.
`LocalStateSaveNoticeViewModel.ObserveSave` removes only the completed target's existing failure, so the notice
can disappear after preference recovery while that later history write is running or has not yet been queued.
`ScriptedStateFiles.ReadAsync` delegates directly to the real store without waiting for writes. The Windows writer
uses `File.Replace`; `ReportHistoryFileStore.LoadAsync` returns an empty list on `LocalFileReadException` or
`JsonException`. A read concurrent with the later replacement is therefore not evidence that persistence lost entries.
The code proves the missing synchronization; it does not establish which read exception occurred in the original run.
The related earlier synchronization fix is PR #814, commit `0e2dd51fa`, recorded in
`BUG-20261204-uismoke-retry-notice-cleared-by-late-history-save`.
Owner: Codex, feature/1.3.0/ui-save-notice-flake.
Resolution: local test-only patch awaits the existing `RelocalizationTask` before the history coordinator's
`WaitForIdleAsync`, then retains the original count assertion. Waiting for the coordinator alone could miss a save
that relocalization has not queued yet. No delay, retry, helper, product code or baseline change is added.
Validation: `git diff --check` passed. The class `LocalStateSaveNoticeTests` plus the `ReportHistory` tests ran three times in a row through the host test script on this branch with the patch: 128 of 128 passed each time. The original failure was not reproduced before the patch, so the patch rests on the code evidence above, not on a red-then-green run.
Keep this record open until the pull request is merged.
