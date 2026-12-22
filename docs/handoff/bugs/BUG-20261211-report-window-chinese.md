# BUG-20261211-report-window-chinese: Report window mixes English report terminology into Chinese

Status: fixed locally; uncommitted
Severity: P3
Found: 2026-12-11, Codex primary runtime (GPT-6), while reproducing the owner's UI precheck on `feature/1.3.0/ui-report-text` at `c279ae1c5730eaf6ac705b484e69dcaa70cd58b0`.
Where: `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ShellTextResources.Localized.cs` and report view-model translations.
Observed: The Traditional Chinese history actions say `回到 report`, `儲存 report` and `關閉 report`; report tabs and accessibility text also retain English report terminology.
Expected: The owner brief requires `報告` throughout Chinese report-window text, preserving English copy.
Evidence: `report-text-before6` passed all four `ReportTextCaptureTests` cases; the Chinese captures reproduce the mixed-language buttons.
Owner: Codex primary runtime, `feature/1.3.0/ui-report-text`.
Resolution: `report-text-after` passed format, build, 702 Architecture tests and 158 UiSmoke tests, including four captures. All four after pictures were inspected; the Chinese actions use `報告`, and English actions retain their original copy. No commit or integration is authorized in this session.

Admission: R1; Presentation localization only. Reuse the existing `ShellTextResources` and report view-model translation owners. No firmware, byte ranges, ordering, integrity, support, schema or API changes.
Searched: `rg -n '回到 report|儲存 report|關閉 report|Close report' src tests/NvtFwCombiner.UiSmoke.Tests` and the scoped Chinese/report string search.
Verification: `ReportHistoryConfirmationTests`, `RunReportsListTests`, `ReportReviewHistoryTests`, the four headless captures and Architecture. The author session owns committing and subsequent independent review.
