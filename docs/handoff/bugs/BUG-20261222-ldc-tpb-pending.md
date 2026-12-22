# BUG-20261222-ldc-tpb-pending: AB Merge with LDC reports an unreadable TP-B count before TP-B is selected

Status: fixed (local change on feature/1.3.0/ldc-tpb-pending; not yet committed or integrated)
Severity: P2
Found: 2026-12-22, Claude Code (Claude Opus 5.5), static reading confirmed by a failing test, at origin/1.3.0 0c2c1f321
Where: src/NvtFwCombiner.Application/Composition/LdcTpIcCountAdmission.cs (Assess); caller src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.MapCompilation.cs (MaterializeMapBoundPublication)
Observed: an NT51951 AB Merge compile with DP, LDC and TP-A captured but no TP-B returns AB_LDC_TP_IC_COUNT_UNREADABLE for tp-b-input. The user sees the TP-B slot reported as unreadable although no TP-B file was chosen yet.
Expected: while either TP input is not yet selected, the admission leaves the count undecided and reports no issue, the same as when no TP is selected.
Evidence: the admission skipped only when no TP input at all was captured. With one of the two AB TP inputs captured, it read the missing slot as count 0 and refused. The new test PublishedAbLdcWithPendingTpBDoesNotReportUnreadableCount failed with that issue before the fix. It uses synthetic bytes only.
Resolution: Assess now returns no issue and count 0 unless every TP input of the workflow is captured. Standard Merge has one TP input, so its behavior is unchanged. Two selected TP files with an unreadable count or different counts still refuse with AB_LDC_TP_IC_COUNT_UNREADABLE or AB_LDC_TP_IC_COUNT_MISMATCH. Both TP inputs are required for an AB build, so the build compile still passes this admission with both files.
Owner: unassigned
