# BUG-20270102-diagnostics-export-failure-dropped: A failed diagnostics export is not recorded after the Message Center context changed

Status: suspected
Severity: P3
Found: 2027-01-02, Claude Sonnet 5.6 (independent review and code reading), at fix/1.3.x/close-during-export@f713bc10af31
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MessageCenterViewModel.cs:307-313
Observed: The context-generation check returns before ReportExportFailure, so neither the status nor the activity log keeps the failure.
Expected: The activity log records a failed export even when the Message Center is no longer showing it, as tests/NvtFwCombiner.UiSmoke.Tests/DiagnosticsExportFailureGuidanceTests.cs asserts for a failed export. No test or document covers the changed-context case.
Evidence: Code reading only; not reproduced.
Owner: unassigned
Resolution:
