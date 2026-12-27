# BUG-20261226-setup-warning-color: Setup presents blocking statuses in green

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), reviewing Launcher and Settings at feature/1.3.x/launcher-findings-rest@0ae91d24502c
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml:77-79
Observed: Recovery required, Location in use and Update source not ready share the verified status brush.
Expected: Show warning text and dot with readable contrast and restore green after verification.
Evidence: v1.2.1 line 77 fixes the brush to success for source and recovery failures. Location in use inherited it later.
Owner: Codex, feature/1.3.x/launcher-findings-rest
Resolution: The three statuses use the warning colour until the source is verified. Tests: DistributionLauncherLayoutTests.SetupChecksAgainAfterMissingOrInvalidatedSourcePlan and XamlControlStyleContractTests.LauncherPrimaryActionKeepsReadableCoreLabel (passed on Windows 2026-12-27).
