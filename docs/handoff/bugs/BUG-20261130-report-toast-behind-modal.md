# BUG-20261130-report-toast-behind-modal: report-save toast is drawn behind the report window

Status: fixed (2026-12-11, branch `feature/1.3.0/ui-report-toast-front`)
Severity: P2
Found: 2026-11-30, Claude (claude-sonnet-5-5), while capturing screenshots for the report localization change.
Where: `src/NvtFwCombiner.Presentation.Avalonia/MainWindow.axaml` (`ReportToastHost`, `ReportModalHost`).
Observed: After saving a report while the report window is open, the save toast is hidden behind that window. It is visible only after the window is closed, if it has not expired.
Expected: The toast is visible above the report window.
Evidence: `ReportToastHost` is declared before `ReportModalHost` and neither sets `ZIndex`, so the modal draws on top. A headless capture with the report window open did not show the toast. The same order exists at v1.2.1.
Owner: NFC UI line.
Resolution: `ReportToastHost` moved out of the shared top-centre toast stack into its own layer, `ReportToastLayer`, declared after `ReportModalHost`. The waiting toast (`ActionToast`) stays in the old stack under every blocking surface, as `FirmwareMismatchNoticeTests` requires. A spacer in the new layer takes the height of the waiting toast while it is visible, so the passive toast still sits below it. The navigation clear confirmation (`ZIndex` 100), Settings and the catalog loading surface still draw above the toast. `ReportToastLayerTests.SavedReportToastIsDrawnAboveTheOpenReportWindow` reads the rendered toast frame pixel inside the report window area, in light and dark themes.
