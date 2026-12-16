# BUG-20261217-replace-reference-open-path: Same-reference Replace reload clears the open path

Status: fixed
Severity: P2
Found: 2026-12-17, primary Codex runtime, while fixing the memory-layout deeper-levels review at feature/1.3.0/ui-layout-deep-levels@24929feb7.
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/OutputLayoutPanelModel.cs
Observed: Reloading the NT51929 AB reference from ReplaceOutputLayoutScenarios.LoadAbAsync publishes pending layout and clears the presenter restore path.
Expected: The same-session reference reload restores the existing recursive disclosure path. Per the owner's MLC fix brief.
Evidence: ReplaceReferenceReloadKeepsTheDeclaredOpenPath fails at the visible restored-inline assertion with only this fix withdrawn (.tmp/mlc-fix2-restore-red.log); final UiSmoke passes.
Owner: primary Codex runtime, feature/1.3.0/ui-layout-deep-levels.
Resolution: Fixed in the local uncommitted patch. Extend AwaitingInspection to Replace so OutputLayoutPanelPresenter retains its existing pending restore. No firmware byte, range, order, integrity, profile, schema or support changes.
Verification: .tmp/mlc-fix2-final2.log: UiSmoke 1296, Application MemoryLayout 163, Architecture 588 passed; zero failures or skips. Build, format, derived non-agent projections and Polytail passed. Full structure was not run because the run forbids the folders it reads.
