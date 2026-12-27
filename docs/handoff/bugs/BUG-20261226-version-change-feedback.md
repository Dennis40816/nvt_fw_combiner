# BUG-20261226-version-change-feedback: Slow version changes leave the previous result visible

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), reviewing Launcher and Settings at feature/1.3.x/launcher-findings-rest@0ae91d24502c
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/SettingsViewModel.VersionManagement.cs:630-705
Observed: Install, delete and switch preparation have no progress label and other rows can still open questions.
Expected: Show the operation and version while waiting and disable competing controls.
Evidence: v1.2.1 lines 657-734 set busy before the calls but publish only their results.
Owner: Codex, feature/1.3.x/launcher-findings-rest
Resolution: The page shows the running change and disables the row actions. Test: VersionManagementSettingsTests.VersionChangeShowsProgressUntilCompletion (passed on Windows 2026-12-27).
