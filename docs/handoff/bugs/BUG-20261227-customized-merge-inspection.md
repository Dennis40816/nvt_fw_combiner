# BUG-20261227-customized-merge-inspection: Refused ranges offer Retry

Status: fixed
Severity: P2
Found: 2026-12-27, a headless probe on 1.3.x@d967d7d5a (Claude), traced by Codex
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MergePresentationViewModel.General.cs:197
Observed: Overlap and output bounds refusals show a failed inspection that Retry cannot resolve.
Expected: A rule refusal finishes inspection and blocks Build.
Evidence: The reported headless failures match the use of accepted-session Succeeded for inspection.
Owner: Codex, feature/1.3.x/refused-range-notice
Resolution: Local Application result and UI change verified by RefusedTargetRangeFinishesInspectionWithoutRetry.
