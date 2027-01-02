# BUG-20270102-core-button-second-focus-ring: Buttons with no Core role draw a second focus ring

Status: fixed
Severity: P2
Found: 2027-01-02, Claude review of the Core button migration, at feature/1.3.x/c3-core-buttons@5f8606070
Where: src/NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml
Observed: Home cards, report rows, add-source actions, issue rows and the edited-blocks count drew the framework focus ring on top of their own focus border, and some lost the project template.
Expected: One focus indicator and the project template, as on 1.3.x.
Evidence: The change removed the application-wide Button style that cleared FocusAdorner. The new test found an adorner on all six classes before the change.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: One style gives those six classes the project template and no adorner. ButtonsWithoutACoreRoleShowOneFocusIndicator asserts it.
