# BUG-20261210-ab-language-inspection-health: Language change clears collateral DP_AB health

Status: locally corrected; final verification is recorded in the impl5 run report
Severity: P3
Found: 2026-12-10, primary Codex runtime and independent scoped reviewer, during repeat6 review fixes above `1207d0d19`
Where: `WorkflowSessionPresentationViewModel.RelocalizeInputInspection` and `FirmwareInspectionProjection.ApplyAuthoringIssues`
Observed: For the AB cascade TP count mismatch, localization replays compilation issues and clears DP_AB's `InputInspectionSeverity` from Blocking to null when no TP-owned issue applies to DP_AB. Its typed selection readiness remains Blocked; visible Error, BlocksBuild and the shared issue count remain correct.
Expected: ADR 0048 separates inspection health from selection readiness; localization should not change either dimension's typed state.
Evidence: impl4 queued run 3, `MergeIssueHostTests.AbMergeBlockingIssuesAreLocalizedAndWithdrawAfterCorrection`, cascade case. Both production files are unchanged from `052af31a9`.
Owner: primary Codex runtime, `feature/1.3.0/ui-repeat6`; shared inspection projection owner
Resolution: Localization now reapplies the slot's current `InputIssueStatus` or current `InputAuthoringIssues`, rather than replaying the entire cached batch's compilation issues. This preserves the producer-applied health, readiness and per-card issue assignment. The AB regression snapshot also includes `InputInspectionSeverity`. The impl5 second queued run passed all seven AB blocking cases, including the cascade mismatch, across language changes. No Application or Infrastructure change.
