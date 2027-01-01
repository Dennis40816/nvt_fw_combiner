# BUG-20270102-rule-save-failure-dropped: A failed saved-rule write shows nothing after the layout or IC changed

Status: suspected
Severity: P3
Found: 2027-01-02, Claude Sonnet 5.6 (independent review and code reading), at fix/1.3.x/close-during-export@f713bc10af31
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MergePresentationViewModel.SavedRule.cs:152-158; src/NvtFwCombiner.Presentation.Avalonia/Views/GeneralMergeSources.axaml.cs:91-96
Observed: When the layout or the IC changed during the write, SaveRuleCoreAsync returns issue is null without calling RefuseRule, and the view discards the returned value.
Expected: A failed write is reported to the user, naming the file that was not written, per tests/NvtFwCombiner.UiSmoke.Tests/HexEditorLoadOrderingTests.Export.cs, which states this rule for a Hex Editor save.
Evidence: Code reading only; not reproduced.
Owner: unassigned
Resolution:
