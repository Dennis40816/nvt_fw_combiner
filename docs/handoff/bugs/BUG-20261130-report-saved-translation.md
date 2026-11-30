# BUG-20261130-report-saved-translation: Traditional Chinese report-save toast retains English text

Status: fixed on `feature/1.3.0/ui-reportlang`; merge pending
Severity: P2
Found: 2026-11-30, Codex primary runtime (exact model identifier not exposed), during the owner-requested UI localization fix at `feature/1.3.0/ui-reportlang@032c55bb92162b47c038594ba1ab1dfa2c749dba`.
Where: `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ShellTextResources.DynamicText.cs`.
Observed: The successful local report-save toast displays Report saved before the file name in Traditional Chinese. Present since v1.2.1, per the owner report.
Expected: Display 報告已儲存：<file name> in Traditional Chinese, per the owner request.
Evidence: FormatReportSavedToast used Report saved in both language alternatives for an atomic local save. Static source inspection; no runtime reproduction performed.
Owner: Codex primary runtime, `feature/1.3.0/ui-reportlang`.
Resolution: Changes only the Traditional Chinese success resource to 報告已儲存 and preserves the destination name. Merge pending.

## Authored regression coverage

RunReportsListTests.LocalReportSaveUsesAtomicFileStoreWithoutOpeningProviderWriteStream now covers both languages with literal toast expectations and retains the atomic-write assertions.

The implementing sandbox could not build. On 2026-11-30 the host ran the report, Standard Merge feedback and Replace compatibility UiSmoke tests (441 passed), the 300 architecture tests and the structure check on this branch.
