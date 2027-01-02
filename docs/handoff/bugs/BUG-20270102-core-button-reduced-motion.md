# BUG-20270102-core-button-reduced-motion: Role buttons fade under reduced motion

Status: open
Severity: P3
Found: 2027-01-02, Claude review of the Core button migration, at feature/1.3.x/c3-core-buttons@5f8606070
Where: src/NvtFwCombiner.Presentation.Avalonia (every Button and ToggleButton with a Core role)
Observed: Core 0.9.20 fades the background, border and text colour of a role button over 120 ms and turns the fade off only on a control with the `reducedMotion` class. This application sets that class on the rail buttons and on one Message Center control, not on the other role buttons. On 1.3.x those other buttons changed colour at once.
Expected: With reduced motion on, no role button fades.
Evidence: Core `Theme/ButtonStyles.axaml` transition and `reducedMotion` styles at tag core-v0.9.20; `reducedMotion` class bindings in BuildActions.axaml, MainWindowSharedTemplates.axaml and MessageCenterModal.axaml.
Owner: unassigned
Resolution: Open. A window-wide switch belongs in Core or in one application style keyed on the reduced motion setting. Decide it before adding the class button by button.
