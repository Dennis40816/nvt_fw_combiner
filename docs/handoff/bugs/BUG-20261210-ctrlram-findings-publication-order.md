# BUG-20261210-ctrlram-findings-publication-order: Layout misses adopted findings before batch completion

Status: fixed
Severity: P1
Found: 2026-12-10, primary Codex runtime, during repeat6 visual review above `1207d0d19`
Where: `MergeIssuePresentationViewModel.Refresh`, CtrlRAM no-session findings publication
Observed: A Base-length refusal has one localized Issues entry but the output panel retains `1 error` and a raw English length diagnostic. The layout is published after Base results are adopted while the batch lifecycle is still Running. The global lifecycle gate omits findings from that publication; the list refreshes later, leaving the panel stale.
Expected: Per the owner's repeat6 brief, Issues owns the reason and all three surfaces use its count, including in the initial selected language.
Evidence: impl4 queued run 3, `CtrlRamIssueTests.InvalidBaseLengthKeepsLocalizedMarkerAndRecordsEvidenceGap(chinese: true)` and `r6-base-length-light-zh.png`; the other language case timed out before its behavior.
Owner: primary Codex runtime, `feature/1.3.0/ui-repeat6`
Resolution: Fixed in #887: adopted slots are published without a batch gate; regression `InvalidBaseLengthKeepsLocalizedMarkerAndRecordsEvidenceGap`. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Remove the batch-lifecycle gate and publish currently adopted slots through the existing `!IsInputUnread` predicate, which already excludes pending, failed and changed inputs. Retain selected-file/context invalidation and the existing projector. Base-length coverage now asserts null notice and the readiness/layout count text as well as absence of English diagnostic sentences. No Application or Infrastructure change.

Verification update (impl5): The second queued build passed both Base-length language cases and the no-session publication lifecycle cases. The publication test now mirrors canonical catalog refresh by invalidating both sessions and cached inspections; session invalidation alone does not clear those projections. Its run completed 269 tests, 268 passed and one unrelated newly tightened AB reapply assertion failed. The AB failure exposed an initial withdrawal publication using the old panel's Issues state; its existing reapply owner now refreshes the withdrawn publication before returning, with one issue expected before and after explicit refresh. The final full-filter results and source identity are retained in the impl5 run report.
