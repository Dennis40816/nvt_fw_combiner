# BUG-20270102-close-skips-diagnostics-export: Window close does not wait for a diagnostics export

Status: suspected
Severity: P2
Found: 2027-01-02, Claude Sonnet 5.6 (independent review and code reading), at fix/1.3.x/close-during-export@f713bc10af31
Where: src/NvtFwCombiner.Presentation.Avalonia/MainWindow.Lifetime.cs:321-342; src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MessageCenterViewModel.cs:288-315
Observed: CaptureWindowWork has no Message Center task, so the window can close while ExportAsync is still writing. The user then gets no diagnostics bundle and no message.
Expected: Window close waits for an admitted file write until it completes or the drain deadline passes, as MainWindow.CaptureWindowWork does for Hex Editor saves, saved rules and reports. Decision 2 of docs/adr/0082-window-lifetime.md lists run, startup, READY, discovery, Report JSON and preload work; it does not name diagnostics export.
Evidence: Code reading only; not reproduced. The exporter writes to a temporary file and moves it, so no partial bundle is expected.
Owner: unassigned
Resolution:
