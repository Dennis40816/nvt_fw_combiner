# BUG-20261221-ldc-bank-child-labels: LDC bank rows inherited DP region names

Status: fixed by the pull request of `feature/1.3.0/n109-ldc-bank-label`; the owner chose this on 2026-12-21.
Severity: P2
Found: 2026-12-21, owner-reported N-109 follow-up at f4151bf70f5b2e213f8df311d4bb301457a07405.
Where: OutputLayoutNodeViewModel and OutputLayoutPanelModel input-title projection.
Observed: NT51951 AB Merge with LDC selected displayed DP A/B (after TP) under LDC AB.
Expected: Those LDC children display Bank A/B; DP regions retain their declared names.
Owner: primary runtime, feature/1.3.0/n109-ldc-bank-label.
Resolution: Reuse the existing InputTitle bank formatter for LDC region nodes carrying BankId. No profile, range, identity, or execution changes.
Evidence: Synthetic-input LdcChildrenKeepBankLabelsWithoutRenamingDpRegions failed before the fix and passed after it (1/1); existing MemoryLayout/OutputLayout cases passed (112/112). Slot-held Release build: zero warnings/errors; structure and duplication ratchet passed.
Review: Scoped self-review and smallest-change pass complete. Production changes total +2 nonblank lines; both existing routing and formatting owners must recognize the LDC rows. No helper, option, or alternate naming formatter added; no existing implementation deleted.
