# BUG-20261211-report-header-local-time: Report header shows UTC while history shows local time

Status: fixed locally; uncommitted
Severity: P3
Found: 2026-12-11, Codex primary runtime (GPT-6), while reproducing the owner's UI precheck on `feature/1.3.0/ui-report-text` at `c279ae1c5730eaf6ac705b484e69dcaa70cd58b0`.
Where: `ReportReviewViewModel.Factory.cs` and `ReportReviewTypedProjector.cs`, in the Presentation ViewModels directory.
Observed: Both header projections interpolate the raw `StartedAtUtc` value; `ReportHistoryEntryViewModel.RunDate` renders local time.
Expected: The owner brief requires the header to reuse the list's local-time formatter, keeping the other header segments unchanged.
Evidence: In `report-text-before3`, `ReportReviewHistoryTests.ReportReviewUsesToastAndModalState` expected `2026/07/01 08:00` but received `2026-07-01T00:00:00Z`. That run aborted in the initial capture harness; `report-text-before6` subsequently completed all four corrected capture cases against unchanged production source.
Owner: Codex primary runtime, `feature/1.3.0/ui-report-text`.
Resolution: Extracted the existing history formatter within its owner and reused it for live and reopened headers. `report-text-after` passed format, build, 702 Architecture tests and 158 UiSmoke tests. All four after pictures show equal local-time text in the header and history row. Persisted timestamps remain unchanged. The patch is uncommitted.

Admission: R1; Presentation display only. Disposition: `reuse`. Semantic owner: `ReportHistoryEntryViewModel.RunDate`; callers: history rows and both report header projections. The typed timestamp and persisted JSON contract remain unchanged.
Searched: `rg -n 'yyyy/MM/dd HH:mm|ToLocalTime|StartedAtUtc|Subtitle'` in the affected report owners and tests.
Duplication: No new formatting implementation; both header sites now call the existing history format through `FormatRunDate`.
Verification: The existing report-review assertion, `ReportProjectionConcurrencyTests.LiveTypedReportProjectionMatchesPersistedJsonProjection`, four headless captures and Architecture. The author session owns committing and subsequent independent review.
