# BUG-20261226-setup-progress-overlap: Setup progress overlaps the benefits box at minimum height

Status: fixed
Severity: P3
Found: 2026-12-26, Codex (GPT-6), inspecting the minimum Setup layout at feature/1.3.x/setup-close-waits@f64cc776c
Where: src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml:34-86,108-130 and App.axaml:11-18,24-32
Observed: When progress is visible, the content grid has 414 units of height at the minimum window size. The top-aligned Setup rows can extend into the progress row.
Expected: The installation progress text and the benefits box should remain readable together.
Evidence: Screenshots at 760x560 show the progress line and the action buttons on top of the benefits box, also while Setup is idle.
Owner: PC-Commander
Resolution: The Setup content scrolls when the window is too low, and the benefits box is hidden while an operation runs. Test: DistributionLauncherLayoutTests.MinimumSizeKeepsSetupContentAboveActions.
