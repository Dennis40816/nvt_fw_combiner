# BUG-20270102-core-button-sidebar-mark: Settings sub-items lose the selection bar

Status: fixed
Severity: P2
Found: 2027-01-02, screen comparison before the owner review, at feature/1.3.x/c3-core-buttons@7bcd47b0d
Where: src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowPageTemplates.axaml
Observed: A selected sub-item of the Settings sidebar showed only a pale fill, so it differed from a hovered row only by colour. The fill also started 64 px right of the other rows.
Expected: The same left bar as the other selected rows, and a fill from the same edge.
Evidence: The before and after pictures of the Toolchain settings page.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: A content template draws the bar beside the label. The row starts at the sidebar edge and the label does not move. The Core role still owns fills and focus. SettingsParentsShareExpansionAndChildrenKeepKeyboardNavigation asserts the bar and the edge.
