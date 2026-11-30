# BUG-20261130-report-history-language: Older report history outcomes retain the previous language

Status: fixed on `feature/1.3.0/ui-reportlang`; merge pending
Severity: P2
Found: 2026-11-30, Codex primary runtime (exact model identifier not exposed), during the owner-requested UI localization fix at `feature/1.3.0/ui-reportlang@032c55bb92162b47c038594ba1ab1dfa2c749dba`.
Where: `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ReportPresentationViewModel.History.cs`.
Observed: After two Previews and a language switch, only the loaded report outcome changes language. Present since v1.2.1, per the owner report.
Expected: Every history outcome follows the current language in both directions, per SPEC.md section 11.5 and the owner request.
Evidence: ApplyRelocalizedReport previously skipped nonmatching reports and stopped after the first match. Static source inspection; no runtime reproduction performed.
Owner: Codex primary runtime, `feature/1.3.0/ui-reportlang`.
Resolution: Reuses the existing cancellable report preparation off the UI thread for every retained entry and publishes localized history by sequence. Merge pending.

## Authored regression coverage

ReportReviewHistoryTests.ReportHistoryRelocalizesAllOutcomesInBothDirections covers both loaded outcomes, both language directions, and unchanged history identity, JSON and byte counts.

The implementing sandbox could not build. On 2026-11-30 the host ran the report, Standard Merge feedback and Replace compatibility UiSmoke tests (441 passed), the 300 architecture tests and the structure check on this branch.
