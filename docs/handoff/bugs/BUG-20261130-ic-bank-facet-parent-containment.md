# BUG-20261130-ic-bank-facet-parent-containment: Preserve parent containment when projecting bank facets

Status: fixing
Severity: P2
Found: 2026-11-30, codex/gpt-6-astra independent local review, at feature/1.3.0/rx-bank-ab on bba9b214cca4c7e50f746fa61032e82d0221cdbd plus uncommitted lane patch
Where: src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.Banks.cs, AdmitBankViews
Observed: The initial local projection removed bank facets and lifted their children before validating the physical graph. A B-bank physical child with an incorrect A-bank parent could then be selected by geometric overlap into B's coverage, hiding its invalid declared parent.
Expected: The original declared parent containment, cycles and capacity checks remain mandatory under FirmwareRegionGraph; only facet partition diagnostics may be superseded by physical/view projections.
Evidence: Read-only review of the initial local diff; negative case FacetProjectionPreservesDeclaredParentContainment changes tpb-code's parent to a-bank. No C# execution was permitted in this lane.
Owner: nfc-rx-bank, feature/1.3.0/rx-bank-ab
Resolution: The local patch first recomputes the original RegionChecks and retains every non-partition diagnostic. The regression is added; host build/test evidence remains required before marking fixed.
