# BUG-20270102-core-button-reduced-motion: Role buttons fade under reduced motion

Status: fixed
Severity: P3
Found: 2027-01-02, Claude review of the Core button migration, at feature/1.3.x/c3-core-buttons@5f8606070
Where: src/NvtFwCombiner.Presentation.Avalonia (every Button and ToggleButton with a Core role)
Observed: Core 0.9.20 fades the background, border and text colour of a role button over 120 ms, and turns the fade off on a control with the `reducedMotion` class or below one. This application set the class only on the rail buttons and one Message Center control. On 1.3.x the other buttons changed colour at once.
Expected: With reduced motion on, no role button fades.
Evidence: Core `Theme/ButtonStyles.axaml` at tag core-v0.9.20, both the `.reducedMotion` class and ancestor selectors.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: The main window carries the `reducedMotion` class while the setting is on. ReducedMotionSettingStopsRoleButtonFades asserts it through the real setting.
