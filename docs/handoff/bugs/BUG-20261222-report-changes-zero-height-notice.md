# BUG-20261222-report-changes-zero-height-notice: Expanded report summary hides Changes recovery guidance

Status: open
Severity: P2
Found: 2026-12-22, Codex, during the 1.3.0 design audit, detached at 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/ReportModal.axaml:39; src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowReportAuditTemplates.axaml:125
Observed: At 1280x900, expand the Run summary and open Changes for a report with one unaccepted four-byte output difference and no replay bytes. The three-line recovery label is arranged with height zero, and the selected range card is clipped after its first line. Collapsing the Run summary restores both areas. This is an ordinary supported window size and report state.
Expected: The missing-replay explanation and selected range remain readable, as pictured in the approved R21/R25 Changes panels in PR 1183 (also carried by PR 1255).
Evidence: The temporary ZzCaptureAuditReport.ReportScenes probe captures R21-en-light.png and R21-summary-collapsed-en-light.png under the owner-designated audit130-report/current output directory. Their text-layout dumps show the notice at y=809, height=0 versus y=479, height=44. The same one-range sample uses preserved-reference classification and no Explanation override. Capture-only Release build and five final cases passed. No product fix was made.
Owner: unassigned
Resolution: open; audit only. Preserve the output images and text-layout dumps for reproduction. Compare the approved right-hand column of n132-report-messages/report-en-light.png.
