# BUG-20261210-uismoke-supportmatrix-rebuilt-by-diagnostics: the Support Matrix keyboard tooltip test saw a closed tooltip once on a pull-request CI run

Status: fixed (test-side, in the commit that adds this record); reopen if the tooltip assertion fails again
Severity: P3
Found: 2026-12-10, Claude Code (Claude Opus 5.5), from the pull-request CI run named under Evidence, at
`feature/1.3.0/ui-smoke-timeout`@`7089477893efb0b56dc8a99d14c75669fb1982b2`; no local reproduction was attempted.
Where: `NvtFwCombiner.UiSmoke.Tests.SupportMatrixInteractionTests.PlainMatrixHidesInternalDetailsAndRestoresThemWithKeyboard(chinese: True)`,
`tests/NvtFwCombiner.UiSmoke.Tests/SupportMatrixInteractionTests.PlainStatus.cs`, line 68 at `87e7a2765`.
Observed: the test focused a matrix cell with `NavigationMethod.Tab` (line 66 returned true) and called `Render()`. Then
`ToolTip.GetIsOpen(cell)` was false. The shard had no time left for the in-job retry, so the job failed.
Expected: a Tab focus on a matrix cell opens its tooltip, and the test passes on its first attempt.
Evidence: run `48535093397`, job `dotnet / test (ui-part2)` (`149113575103`),
https://github.com/Dennis40816/nvt_fw_combiner/actions/runs/48535093397/job/149113575103, read on 2026-12-10. The pull
request changed only the history-ready wait, which this test passed at line 30 before it failed.
Cause: the test waited only for the history startup stage before it opened Settings. The diagnostics stage runs in
parallel with history (`ShellPreloadSession.RunExternalEnvironmentAndDiagnosticsAsync`). When it ends and the Settings
page is open, the window calls `Settings.Refresh` (`MainWindow.axaml.cs`, the diagnostics stage callback). That calls
`SupportMatrix.Refresh`, and `RebuildGrid` creates new cell view models and clears and refills `IcRows`
(`SupportMatrixPresentationViewModel.cs`). The `ItemsControl` then replaces every cell `Border`, so the focused cell
leaves the tree, and `FocusToolTipBehavior` closes its tooltip on `LostFocus`. The test fails only when that refresh
lands inside the cell loop. `MatrixExtremesAndKeyboardDetailsRemainReachable` in the same class has the same risk.
Confirmed and inferred: the call chain is in the code. That the diagnostics refresh landed in that `Render()` call is
inferred, because the log has no order of events. An earlier reading blamed jobs from parallel test classes. That is not
possible: Avalonia.Headless uses the default `PerTest` isolation, so each test has its own dispatcher and the headless
session runs one test at a time (`BUG-20260927-uismoke-headless-session-stall.md`).
Product impact: a user who opens the Support Matrix and Tab-focuses a cell before diagnostics ends loses that focus once.
Pressing Tab again restores it. This is a short window at startup, so the product does not change.
Owner: PC-NFC-UI.
Resolution: both keyboard tests in `SupportMatrixInteractionTests` now wait for `MainWindow.StartupWork`, which ends after
every startup stage including diagnostics, before they open Settings. Other UiSmoke tests already wait for it the same
way. No assertion changes, and the tests no longer run while startup work can rebuild the matrix.
