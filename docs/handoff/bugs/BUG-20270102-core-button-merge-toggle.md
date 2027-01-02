# BUG-20270102-core-button-merge-toggle: The narrow Merge issue toggle has no Core role

Status: fixed
Severity: P2
Found: 2027-01-02, Claude, while listing every button with no role, at feature/1.3.x/c3-core-buttons@91d7ff577
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/MergeWorkspace.axaml
Observed: The toggle kept only the retired classes, so after the local styles were removed it was a plain framework button.
Expected: It uses the same role as other secondary actions.
Evidence: The contract test matched element names and did not include MergeIssueToggleButton.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: It uses actionPrimary, and EveryButtonDeclaresAnOwnedVisualRole now includes the element.
