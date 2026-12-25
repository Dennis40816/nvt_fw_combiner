# BUG-20261225-ab-optional-ldc-count — AB Merge counts an optional LDC as required

Status: fixing
Severity: P2
Found: 2026-12-25, Commander report confirmed by Codex GPT-6 on `feature/1.3.x/merge-card-owner@3ba87ba52fea`
Where: `MergePresentationViewModel.State.cs:209-210`
Observed: NT51951 AB Merge reports 3/4 selected with DP_AB, TPA and TPB present and LDC empty.
Expected: The optional LDC in ADR 0090 contributes to warnings and errors only.
Evidence: The original status counted every card and used the full collection size as the target.
Owner: Codex, `feature/1.3.x/merge-card-owner`
Resolution: The local patch counts required cards and selected required cards. The caller still needs to run `LdcSlotCardTests.AbReadinessCountsRequiredSelectionsAndIncludesLdcIssues` in a reserved slot.
