# BUG-20261225-launcher-incompatible-install-message: Recovery says healthy when this Launcher cannot start

Status: fixing
Severity: P2
Found: 2026-12-25, Commander review, confirmed by Codex at dcfe1389a
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml.cs
Observed: A Bootstrap identity mismatch enters recovery; diagnosis has no transaction to recover and shows healthy with the action disabled.
Expected: Explain the mismatch and name the usable installed Launcher.
Evidence: The materializer copies NvtFwCombiner.DistributionLauncher.exe to the installed root. Entry uses the saved root rather than the copy's adjacent default whenever bound state exists.
Owner: Codex, feature/1.3.x/launcher-setup-messages
Resolution: Project NoRecoveryNeeded in this recovery-only window as incompatible Launcher guidance. The existing missing/present state UI theory covers the message and disabled action.
