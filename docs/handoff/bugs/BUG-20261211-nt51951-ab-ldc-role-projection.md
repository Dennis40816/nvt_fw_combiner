# BUG-20261211-nt51951-ab-ldc-role-projection: The published AB auxiliary role is missing from inspection and Desktop projection

Status: fixed
Severity: P1
Found: 2026-12-11, Codex primary, while publishing the second NT51951 LDC change, at feature/1.3.0/nt51951-ldc-ab-publish@11c3d34853d920a9c0e52db4a4c932315b2fda23 plus the local publication patch.
Where: src/NvtFwCombiner.Application/InputInspection/CompiledInputArtifactObservationService.cs; src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ShellTextResources.DynamicText.cs; MergePresentationViewModel.Requirements.cs
Observed: AB inspection throws for the ldc role, and Desktop context selection throws Unknown AB input role ldc. The new field also defaults to a required TP card.
Expected: Keep LDC without version observations, reuse Standard LDC description and icon, and project optionality from Application readiness. Per ADR 0090 and the owner's 2026-12-11 AB publication task.
Evidence: ReleaseExampleScreenshots.Nt51951AbMergeOffersOptionalLdc passes twice and asserts a selectable optional LDC, successful file inspection, and a visible product card.
Owner: Codex primary, feature/1.3.0/nt51951-ldc-ab-publish.
Resolution: Fixed in the uncommitted local patch. Frozen Bootstrap verification: 658 passed, 1 existing provenance skip; screenshot cases: 2 passed. No integration or publication claimed.
