# BUG-20261225-launcher-saved-state-copy-advice: Copy advice cannot bypass saved state

Status: fixing
Severity: P2
Found: 2026-12-25, Commander review, confirmed by Codex at dcfe1389a
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml.cs
Observed: Non-actionable recovery advises copying the Launcher even when per-user state still selects the same root.
Expected: Copy advice applies only when saved state is missing; other results explain folder/drive availability and support.
Evidence: ManagedLauncherEntryCoordinator observes saved ManagedRootIdentity before considering its default root.
Owner: Codex, feature/1.3.x/launcher-setup-messages
Resolution: Reuse the host's state reader through the existing recovery session. Extend the existing UI theory across missing and existing invalid state, including Busy and NoRecoveryNeeded.
