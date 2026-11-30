# BUG-20261130-report-toast-behind-modal: report-save toast is drawn behind the report window

Status: open; fix planned after 2026-12-05
Severity: P2
Found: 2026-11-30, Claude (claude-sonnet-5-5), while capturing screenshots for the report localization change.
Where: `src/NvtFwCombiner.Presentation.Avalonia/MainWindow.axaml` (`ReportToastHost`, `ReportModalHost`).
Observed: After saving a report while the report window is open, the save toast is hidden behind that window. It is visible only after the window is closed, if it has not expired.
Expected: The toast is visible above the report window.
Evidence: `ReportToastHost` is declared before `ReportModalHost` and neither sets `ZIndex`, so the modal draws on top. A headless capture with the report window open did not show the toast. The same order exists at v1.2.1.
Owner: NFC UI line.
Resolution: Not changed yet.
