# BUG-20270102-core-button-filled-build: The floating Build button becomes a solid blue circle

Status: fixed
Severity: P2
Found: 2027-01-02, screen comparison before the owner review, at feature/1.3.x/c3-core-buttons@7bcd47b0d
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/BuildActions.axaml
Observed: The Build button used the filled floating primary role.
Expected: No filled main button: a light frame with an accent arrow.
Evidence: The before and after pictures of the Merge page.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: The button uses the Core neutral floating role. One icon style keeps the arrow accent while enabled; disabled, it follows the disabled text colour. PrimaryActionsRenderSharedRoleStates asserts the fills, the arrow colour and 3:1 contrast in both themes. Core has no unselected button role with an accent frame; that is a follow-up in Core.
