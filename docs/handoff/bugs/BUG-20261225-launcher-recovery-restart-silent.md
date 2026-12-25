# BUG-20261225-launcher-recovery-restart-silent: Failed recovery restart closes silently

Status: fixing
Severity: P2
Found: 2026-12-25, Commander review, confirmed by Codex at dcfe1389a
Where: src/NvtFwCombiner.DistributionLauncher/App.axaml.cs
Observed: After completed recovery reruns entry, its completion callback shuts down even when the new entry fails to start.
Expected: The same round-2 failure window remains visible until Close, with the existing exit code retained.
Evidence: LauncherWindow.PrimaryAsync maps RefreshedHost and calls the completion callback; the callback previously only invoked Shutdown.
Owner: Codex, feature/1.3.x/launcher-setup-messages
Resolution: Completion reuses CreateOutcomeWindow, hides the completed Setup/Recovery window, and shuts down when the message closes. The seven existing failure cases now exercise this lifetime path and the working Close control.
