# BUG-20261222-version-switch-drops-hex-edits: Switching versions closes the app without asking about unsaved Hex edits

Status: open
Severity: P2
Found: 2026-12-22, claude-sonnet-5-6 (independent review), while reviewing the Hex Editor discard question, at feature/1.3.x/n131-hex-discard-confirm@471f1e02d
Where: src/NvtFwCombiner.Presentation.Avalonia/MainWindow.axaml.cs:185, caller MainWindow.VersionManagement.cs
Observed: A restart through the stable launcher skips the exit confirmation. Unsaved Hex Editor edits are lost after Settings > Version > switch. The version switch prompt only says the app closes.
Expected: The unsaved edits are mentioned or confirmed before the app closes, as the exit confirmation does.
Evidence: Code reading of the `!_restartThroughStableLauncher` condition in `OnClosing`. Not run.
Owner: unassigned
Resolution:
