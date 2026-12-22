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

## 2026-12-22 expanded mutation-details follow-up

The first correction still constrained the outer Changes grid to the viewport height. With Run summary and the mutation disclosure containing two details expanded at 1280 by 900, the Auto row consumed the diff workspace and the replay notice again measured zero height. The existing four-case language/theme regression was extended with two persisted mutation summaries and the expanded disclosure; all four cases reproduced the zero-height notice before this follow-up.

The existing viewport-height binding and 300 DIP minimum now belong to the inner diff workspace. The outer grid can grow with mutation details and its existing ScrollViewer exposes the full content. The regression also scrolls the final mutation detail into view and checks the scroll extent. All 13 ReportChangesLayoutTests pass locally. No firmware behavior, shared style, control or additional semantic path changed. The task retains local red/green logs and before/after English light frames; required committed-head verification is recorded in the local handover.
