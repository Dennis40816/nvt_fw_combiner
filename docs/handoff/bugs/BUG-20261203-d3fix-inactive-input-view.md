# BUG-20261203-d3fix-inactive-input-view: IC access projection retains an absent input view

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-03, primary Codex, during d3fix at feature/1.3.0/ic-d3fix@17535b098
Where: IcContractProjector.Views.cs:111
Observed: All six omitted-DP AB selections retain dp-ab-source even though their input contracts and plans omit dp-ab-input. The log reports one extra ResolvedViews element in each case.
Expected: Project declared source views only for active input spaces, retaining output-side views and all existing access requirements, as the V2 input-selection compiler does.
Evidence: AB rule view declarations; ProjectDeclaredAccess; V2CompositionPlanCompiler.InputSelection.cs and LowerRegionAccess; six recorded count differences.
Owner: d3fix
Resolution: Reuse ProjectActiveInputSlotIds and existing binding identities to omit inactive source views. Added complete access-contract comparison across all map-bound compilation selections, including present and absent controls. No plan, byte, range, declaration, identity allowance or pin changes. Host verification pending.
