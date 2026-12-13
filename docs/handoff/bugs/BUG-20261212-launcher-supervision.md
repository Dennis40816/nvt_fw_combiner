# BUG-20261212-launcher-supervision: Load can interrupt a healthy first launch

Status: fixed
Severity: P1
Found: 2026-12-12, owner-supplied smoke, reviewed by Codex (GPT-6) on feature/1.3.0/05b-launcher-supervision-guard@326fb97ff854c93e3ffe01203dad95b0dffbceb2
Where: ManagedInstallationSetup.cs, InstallAndLaunchCoreAsync and LauncherWindow.axaml.cs, Describe
Observed: Setup left bootstrap-launch-recorded and displayed the generic recovery message under load.
Expected: A healthy startup can exceed the former cutoff values under ADR 0094.
Evidence: The former five-second post-READY guard covered writer acquisition, state reload and marker removal. Expiry returned RecoveryRequired without a launch failure. Earlier timeouts produce stage-specific text. The marker alone cannot identify the failed operation.
Owner: Codex, feature/1.3.0/05b-launcher-supervision-guard
Resolution: Local shared guard. FinalizationWaitsForWriterUntilGuard passed with completion at six seconds and recovery with the marker retained at sixty. Packaged CPU-load confirmation remains with the host.
