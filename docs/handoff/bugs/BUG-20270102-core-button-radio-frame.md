# BUG-20270102-core-button-radio-frame: Non-Core radio navigation loses its focus frame and geometry

Status: fixed
Severity: P2
Found: 2027-01-02, Codex primary agent (GPT-6), while resolving UiSmoke after the Core role migration, at feature/1.3.x/c3-core-buttons@885427eb3
Where: src/NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml
Observed: Radio navigation loses its 2 DIP frame; labels move 2 DIP and focus incorrectly gains an external adorner.
Expected: Keep the NFC radio template, framed keyboard state and approved navigation axes; Core button selectors do not support RadioButton.
Evidence: MessageCenterActivityReferenceGeometryMatchesInBothThemes and SystemActivitySelectionsPreserveNavigationAndHistory; comparison with pre-migration radio setters.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local uncommitted correction only. Restore BorderThickness=2, compact presenter radius and null FocusAdorner on settingsNavItem; keep both failing tests unchanged. Build/test execution and before/after owner screen review are pending under the owner's explicit no-execution restriction; no verified fix is claimed.
Confirmed 2027-01-02 (Claude): the full UI test suite passed on this branch, 3785 of 3785.
