# BUG-20261222-n131-read-hover-diagnostics: Read failures lose the system message

Status: fixed
Severity: P2
Found: 2026-12-22, codex primary agent, owner-supplied review finding on feature/1.3.0/n131-local-read@a306ad2327973a44c73f2e27f39853f8588b504d.
Where: ShellPreferenceFileStore.LoadAsync, ReportHistoryFileStore.LoadAsync, LocalStateSaveNoticeViewModel.FailureDetails.
Observed: Both loaders catch the read exception but return only ReadFailed. Debug hover has no raw diagnostic, unlike save failure.
Expected: Carry the caught exception message in the existing load result and show it only in debug hover; never offer Retry for read failures.
Owner: codex primary agent, feature/1.3.0/n131-local-read.
Admission: R1, extend-owner. Existing loader tuples own fallback; App/DesktopApplication/MainWindow transport the result; the existing notice owns Debug disclosure and Retry. Preserve write behavior, schemas, firmware bytes/ranges/order/integrity/support. No concept copies added or removed.
Evidence: Existing filesystem cases extended for corrupt and exclusively locked preferences/history, including Debug disclosure and hidden/disabled Retry. Red run: 4 failed/4 passed (the four real read errors lacked diagnostics). Green run: 59 passed/0 failed/0 skipped covering the notice, startup preferences and history persistence. Logs/TRX: D:/NvtFwCombiner-TestArea/ui-n103/red-tests.*, finding-tests.*.
Resolution: Existing load tuples now return nullable ReadError, carrying exception.Message; startup and history restore pass it to the existing notice. The Debug-only tooltip appends it while visible/accessibility copy and no-Retry behavior remain unchanged. Scoped primary-agent review checked the complete transport, missing-file fallbacks, mixed save/read failures, language changes, detachment and unchanged SaveAsync bodies. No independent PR review is claimed. Full committed-head verification follows separately.
