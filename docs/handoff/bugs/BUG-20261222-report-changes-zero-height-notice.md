# BUG-20261222-report-changes-zero-height-notice: Expanded Run hides replay guidance

Status: fixed
Severity: P2
Found: 2026-12-22, Codex, reproducing audit130 on 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4
Where: src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowReportAuditTemplates.axaml
Observed: At 1280 by 900, expanded Run details leave the replay notice at zero height and clip the selected range card.
Expected: The reason, range, next step, Why and Result remain reachable, per the approved Report messages design in audit130 row 1.
Evidence: ExpandedRunKeepsMissingReplayAndRangeExplanationReachable failed in all four theme/language combinations before the fix; the 33-test layout group passed afterward.
Owner: Codex, feature/1.3.0/audit130-fixes
Resolution: The existing Changes workspace now scrolls with a 300 DIP minimum content height. The viewport-height binding retains bounded range virtualization when more space is available. Regression checks bring each explanation into view. Before/after frames are retained in the owner's auditfix-shots directory; test evidence is in D:/NvtFwCombiner-TestArea/auditfix.
