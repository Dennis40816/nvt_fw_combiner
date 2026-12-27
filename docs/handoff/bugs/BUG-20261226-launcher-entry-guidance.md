# BUG-20261226-launcher-entry-guidance: Blocked startup gives no usable retry step

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), reviewing Launcher and Settings at feature/1.3.x/launcher-findings-rest@0ae91d24502c
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml.cs:162-170 and App.axaml.cs:131-133
Observed: Busy recovery offers no enabled retry. Installed entry gives no next step for Busy, HealthUnavailable or LaunchFailed.
Expected: Explain how to reopen the Launcher, check the drive or contact support.
Evidence: v1.2.1 LauncherWindow.axaml.cs:116-123,460 leaves Busy without guidance. The later entry window still supplies only a statement.
Owner: Codex, feature/1.3.x/launcher-findings-rest
Resolution: Entry and recovery messages name the next step. Tests: DistributionLauncherLayoutTests.RecoveryWithoutPlanShowsApplicableGuidance and FailedEntryShowsOneMessageAndCanClose (passed on Windows 2026-12-27).
