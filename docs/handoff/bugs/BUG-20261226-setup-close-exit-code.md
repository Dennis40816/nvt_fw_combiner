# BUG-20261226-setup-close-exit-code: Alt+F4 retains the recovery exit code after removal

Status: fixed
Severity: P2
Found: 2026-12-26, independent review, confirmed by Codex at feature/1.3.x/setup-close-waits@4b96c726ab4127e8a9eee2d07c45283ce3125fa5
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml.cs and App.axaml.cs
Observed: After successful removal, Alt+F4 returns 11 during and after Setup refresh. Both buttons return 10.
Expected: All three close actions return RecoveryRequired (11) before removal and SetupRequired (10) afterward.
Evidence: PrimaryAsync clears the recovery session before PrepareSetupAsync. The direct Closed handler shut down without updating the entry code.
Owner: Codex, feature/1.3.x/setup-close-waits
Resolution: All three actions use CloseExitCode unless the operation has supplied its result. Test: DistributionLauncherLayoutTests.ClosingInterruptedSetupReportsCurrentStateBeforeAndAfterRemoval (passed on Windows 2026-12-26).
