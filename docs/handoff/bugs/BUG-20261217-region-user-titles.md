# BUG-20261217-region-user-titles: Declared region IDs appear as user-facing titles

Status: fixed
Severity: P2
Found: 2026-12-17, primary Codex runtime, while fixing the memory-layout deeper-levels review at feature/1.3.0/ui-layout-deep-levels@24929feb7.
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MemoryCoverageBarProjection.cs and UiCompositionRunner.Common.cs
Observed: Standard Merge NT51929 nt51929-gen-flash exposes initial-code region IDs as row and bar names.
Expected: Use existing localized role labels and parent labels with address-ordered ordinals; retain opaque identity and technical facts. Per the owner's MLC fix brief.
Evidence: DeclaredFieldsUseReadableParentNamesAndKeepOpaqueIdentity failed in both languages before the fix and passes in the final UiSmoke run.
Owner: primary Codex runtime, feature/1.3.0/ui-layout-deep-levels.
Resolution: Fixed in the local uncommitted patch. Reuse GetMemoryContentTitle and the existing ordinal formatter; add no name table. No firmware byte, range, order, integrity, profile, schema or support changes.
Verification: .tmp/mlc-fix2-final2.log: UiSmoke 1296, Application MemoryLayout 163, Architecture 588 passed; zero failures or skips. Build, format, derived non-agent projections and Polytail passed. Full structure was not run because the run forbids the folders it reads.
