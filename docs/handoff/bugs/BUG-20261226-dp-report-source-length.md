# BUG-20261226-dp-report-source-length: DP warning shows the longer output size

Status: fixed locally, execution pending
Severity: P2
Found: 2026-12-26, Codex, confirming the reported case on feature/1.3.x/report-dp-length@f61a09b32651
Where: ReportReadModel.cs:65 and ReportReviewViewModel.Parsing.cs:134
Observed: Both readers select 524,288 bytes for a 262,145-byte DP when TP extends the output.
Expected: Preserve the supplied DP size in the warning per SPEC.md section 10.2.1 and ADR 0011.
Evidence: IcRuleOverlayTests.Routes.cs:20 and CompositionRunReport.cs:340-341 retain both lengths.
Owner: Codex, feature/1.3.x/report-dp-length
Resolution: Reuse SourceEnvelopeRunSummary.ActualSourceLength in both readers and retain the saved output length for older reports. ReportDpWarningUsesRecordedEnvelopeAndHistorySummary covers both formats. Execution pending in the caller's test slot.
