# BUG-20261225-launcher-silent-start-failure: Failed startup has no message window

Status: fixing
Severity: P2
Found: 2026-12-25, Codex, in a read-only review of the Launcher at 1.3.x@e8e9c0cea
Where: src/NvtFwCombiner.DistributionLauncher/Program.cs and App.axaml.cs
Observed: When the installed version cannot start, the Launcher ends with an exit code and shows nothing. Example: the
application is already running (exit 17).
Expected: The seven failed outcomes show one small message window. Success, cancellation, Setup, Recovery and
command-line calls show no extra window.
Evidence: Found by reading the code. `Main` returned the exit code at once, and `ConfigureAndRun` shut down when it had
no main window. No user report is known.
Owner: Commander, feature/1.3.x/launcher-setup-messages
Resolution: One message window for the seven outcomes, with UI tests. The exit codes do not change.
