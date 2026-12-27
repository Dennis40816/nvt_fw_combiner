# BUG-20261226-version-package-unavailable: An unavailable package is reported as a verification failure

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), reviewing Launcher and Settings at feature/1.3.x/launcher-findings-rest@0ae91d24502c
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/SettingsViewModel.VersionManagement.cs:675-689
Observed: PackageUnavailable sends users to a self-test that does not check their selection.
Expected: Identify the selected version and ask users to check the update source and refresh.
Evidence: v1.2.1 line 718 groups unavailable packages with mismatches.
Owner: Codex, feature/1.3.x/launcher-findings-rest
Resolution: The message names the package and asks to check the update source. Test: VersionPageTests.InstallationFailureNamesThePackageProblem (passed on Windows 2026-12-27).
