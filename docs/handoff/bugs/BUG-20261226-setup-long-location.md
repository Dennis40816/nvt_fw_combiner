# BUG-20261226-setup-long-location: Setup hides the selected installation folder suffix

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), reviewing Launcher and Settings at feature/1.3.x/launcher-findings-rest@0ae91d24502c
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml:61-66
Observed: Setup clips long sibling paths without a tooltip. Recovery shows only the shared child name until hover.
Expected: Keep the selected folder visible and expose the full target on hover.
Evidence: v1.2.1 line 64 trims the end of the installation path.
Owner: Codex, feature/1.3.x/launcher-findings-rest
Resolution: The path wraps, carries a tooltip, and a default folder shows its parent. Tests: DistributionLauncherLayoutTests.LongSetupLocationKeepsTheSelectedFolderVisible and RecoveryWithoutPlanShowsApplicableGuidance, ManagedSetupRecoveryExecutionTests.InterruptedLauncherEntryRecoversAndReachesReady (passed on Windows 2026-12-27).
