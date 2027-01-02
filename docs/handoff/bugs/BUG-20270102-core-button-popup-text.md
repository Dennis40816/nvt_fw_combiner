# BUG-20270102-core-button-popup-text: Tooltips and flyouts opened from a button are cut to one line

Status: fixed
Severity: P1
Found: 2027-01-02, Claude review of the Core button migration, at feature/1.3.x/c3-core-buttons@5f8606070
Where: src/NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowButtonStyles.axaml
Observed: Text in a tooltip or flyout opened from a role button showed one line and an ellipsis, including the input status explanation and the rule replace prompt.
Expected: The whole text is readable, as on 1.3.x.
Evidence: Core ButtonStyles sets MaxLines=1 on every TextBlock logically below a role button, and popup content is logically below its button. The new tests failed before the change.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: One application style wraps tooltip and flyout text under a Button. TooltipAndFlyoutTextUnderARoleButtonStaysWhole and StringTooltipUnderARoleButtonStaysWhole assert it. Core should own this rule; report it there.
