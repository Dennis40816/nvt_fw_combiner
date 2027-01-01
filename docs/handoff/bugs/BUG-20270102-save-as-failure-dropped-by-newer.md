# BUG-20270102-save-as-failure-dropped-by-newer: A failed Hex Editor Save As is silent when a newer Save As started

Status: suspected
Severity: P3
Found: 2027-01-02, Claude Sonnet 5.6 (independent review and code reading), at fix/1.3.x/close-during-export@f713bc10af31
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/HexEditorWorkspaceViewModel.Persistence.cs:189-198
Observed: The operationGeneration check returns before the failure branch, so the failure of the earlier destination is never shown.
Expected: A failed write is reported to the user, naming the file that was not written, per tests/NvtFwCombiner.UiSmoke.Tests/HexEditorLoadOrderingTests.Export.cs, which states this rule for a Hex Editor save.
Evidence: Code reading only; not reproduced.
Owner: unassigned
Resolution:
