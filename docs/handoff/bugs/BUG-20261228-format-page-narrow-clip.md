# BUG-20261228-format-page-narrow-clip: Event Buffer Format cuts off its inputs at the minimum width

Status: fixed
Severity: P3
Found: 2026-12-28, Claude Sonnet 5.6, while checking headless captures, at 1.3.x@1027be6f9
Where: src/NvtFwCombiner.Presentation.Avalonia/Resources/SettingsEventBufferFormatPageTemplate.axaml
Observed: At 940x640 the Unique ID, Alias name and Add value controls are cut off.
Expected: Each control shows its text at the minimum window size (MainWindow.axaml MinWidth 940).
Evidence: Headless capture at 940x640: the alias input is 69 wide.
Owner: Claude, feature/1.3.x/narrow-layout
Resolution: A narrow card stacks the start addresses under the fields; verified by the 940x640 geometry case.
