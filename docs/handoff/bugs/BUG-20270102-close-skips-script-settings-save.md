# BUG-20270102-close-skips-script-settings-save: Window close does not wait for a script import or global-list save

Status: suspected
Severity: P3
Found: 2027-01-02, Claude Sonnet 5.6 (independent review and code reading), at fix/1.3.x/close-during-export@f713bc10af31
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ScriptSettingsViewModel.cs:202-235; src/NvtFwCombiner.Presentation.Avalonia/MainWindow.Lifetime.cs:321-342
Observed: ScriptSettingsViewModel.OperateAsync is not tracked by SettingsViewModel._operations, so Settings.WhenOperationsIdleAsync does not include script writes.
Expected: Window close waits for an admitted Settings write until it completes or the drain deadline passes.
Evidence: Code reading only; not reproduced.
Owner: unassigned
Resolution:
