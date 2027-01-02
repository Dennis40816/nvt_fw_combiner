# BUG-20270102-core-button-glyph-size: Icon glyphs change size on the Core icon role

Status: fixed
Severity: P2
Found: 2027-01-02, Claude (claude-sonnet-5-6), while comparing the before and after screenshots, at feature/1.3.x/c3-core-buttons
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml, src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowShellPanels.axaml
Observed: The Setup close and edit-location glyphs filled the whole 32 px button, and the shell bar back arrow became smaller.
Expected: The glyphs keep their old sizes: close 18 px, edit location 16 px, back arrow font 18.
Evidence: The removed local styles sized them through button padding (close 40 with 11, edit 34 with 8) and through FontSize 18. The Core icon role sets neither.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: The close path declares 18 by 18, the pencil path 16 by 16 and the back arrow FontSize 18. SetupPathPencilIsCompactAndOutsideThePathField and BackButtonAndHomeCrumbHaveNoFrameAndFillOnHover assert the sizes.
