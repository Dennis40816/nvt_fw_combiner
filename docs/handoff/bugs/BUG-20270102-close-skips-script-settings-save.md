# BUG-20270102-close-skips-script-settings-save: Window close does not wait for script settings writes

Status: suspected
Severity: P3
Found: 2027-01-02, Claude Sonnet 5.6 (independent review and code reading), at fix/1.3.x/close-during-export@f713bc10af31
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ScriptSettingsViewModel.cs:202-235; src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ScriptInterpretersViewModel.cs:87-121; src/NvtFwCombiner.Presentation.Avalonia/MainWindow.Lifetime.cs:321-342
Observed: ScriptSettingsViewModel.OperateAsync is not tracked by SettingsViewModel._operations, so Settings.WhenOperationsIdleAsync does not include script writes. The interpreter-path save in ScriptInterpretersViewModel is not tracked either.
Expected: Window close waits for an admitted Settings write until it completes or the drain deadline passes, as MainWindow.CaptureWindowWork does for saved rules and reports. Decision 2 of docs/adr/0082-window-lifetime.md does not name Settings writes, so this expectation needs confirmation.
Evidence: Code reading only; not reproduced.
Owner: unassigned
Resolution:
