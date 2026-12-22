# BUG-20261130-input-ready-wording: Ready input text exposes an internal contract term

Status: fixed on `feature/1.3.0/ui-reportlang`; merge pending
Severity: P2
Found: 2026-11-30, Codex primary runtime (exact model identifier not exposed), during the owner-requested UI localization fix at `feature/1.3.0/ui-reportlang@032c55bb92162b47c038594ba1ab1dfa2c749dba`.
Where: `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ShellTextResources.DynamicText.cs`.
Observed: Verified input status and its tooltip contain compiled input contract in English and Traditional Chinese. Present since v1.2.1, per the owner report.
Expected: Use plain input-check wording in both languages and preserve Ready before the colon, per the owner request.
Evidence: GetInputSlotInspectionStatus maps Verified to the internal contract wording in both resources. Static source inspection; no runtime reproduction performed.
Owner: Codex primary runtime, `feature/1.3.0/ui-reportlang`.
Resolution: Uses Ready: the selected BIN has passed the input checks. and Ready：所選 BIN 已通過輸入檢查。 through the existing shared resource. Merge pending.

## Authored regression coverage

StandardMergeFeedbackTests verifies bilingual status, tooltip detail and accessibility text; ReplaceSurfaceCompatibilityTests.DpReplaceReadiness updates the existing language-switch expectations.

The implementing sandbox could not build. On 2026-11-30 the host ran the report, Standard Merge feedback and Replace compatibility UiSmoke tests (441 passed), the 300 architecture tests and the structure check on this branch.
