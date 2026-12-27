# BUG-20261226-version-failed-activation: Rollback hides the failed startup reason

Status: fixed
Severity: P3
Found: 2026-12-26, Codex (GPT-6), reviewing Launcher and Settings at feature/1.3.x/launcher-findings-rest@0ae91d24502c
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/SettingsViewModel.VersionManagement.cs:830
Observed: A failed candidate and a version with missing files both read Damaged.
Expected: Show Failed to start for FailedActivation and retain the damaged count and switch restriction.
Evidence: v1.2.1 line 892 presents the generic label regardless of the inventory reason.
Owner: Codex, feature/1.3.x/launcher-findings-rest
Resolution: A failed start reads "Failed to start". Test: VersionPageTests.FailedActivationDoesNotDisplayASecondCurrentButton (passed on Windows 2026-12-27).
