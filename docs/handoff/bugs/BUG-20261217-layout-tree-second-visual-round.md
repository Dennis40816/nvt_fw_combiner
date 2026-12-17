# BUG-20261217-layout-tree-second-visual-round: Output tree attribution and visual facts

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, owner-supplied second visual round at local/ui-layout-tree base c31ac9d75aaa58cebe183158754e30f5b674e791
Where: MemoryLayoutProjector.DisplayTree.cs, OutputLayoutNodeViewModel.cs, OutputLayoutPanelModel.cs and shared output-layout controls/styles
Observed: Problems text permits contextual hex alternates; CtrlRAM roots include retained targets and concatenate their names; Customized sources share teal; sibling fading is weaker than v11; supplied unnamed children are hatched; Merge loses its declared IC count; AB bank containers hide declared regions.
Expected: Owner's lt-fix2 brief and v11 reference: file-owned roots/ranges/colors, solid supplied unnamed bytes, 58% sibling fading, literal hex, declared device count and declared AB regions.
Evidence: All ten previous scene/theme comparisons inspected. NT51929 fact-set declares six DP regions across its banks. IC source catalog declares ic-count: 1 for Merge, while the current display snapshot derives count only from topology or authoring selection.
Owner: primary runtime, local/ui-layout-tree
Resolution: Items 1-5 and AB have an unverified local patch with regression assertions. Item 6 remains open. No build/test/capture executed: required heavy-work helper/slot unavailable, caller question pending. git diff --check passed. No integration or publication claim.

2026-12-17 lt-ports update: Item 6 now has a local, unverified correction. The IC projection retains the existing typed ic-count fact as DeclaredChipCount, independently of topology policy, and MemoryLayoutSnapshot consumes it for display. OutputLayoutIntegratedBehaviorTests.StandardMergeDeviceLineRetainsTheDeclaredIcCountWithoutTopologySelection checks the selector-free Standard Merge route and device line. Compilation plans, fingerprints and output bytes are unchanged. Build/test execution belongs to the dispatching session; this record remains fixing until that evidence exists.
