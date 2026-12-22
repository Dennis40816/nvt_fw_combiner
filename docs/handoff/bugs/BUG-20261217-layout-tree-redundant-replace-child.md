# BUG-20261217-layout-tree-redundant-replace-child: One replacement target repeats its root

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, owner lt-ports brief at local/ui-layout-tree@7351847d91f1e4ba6399ee040b92195f12ea0e96
Where: MemoryLayoutProjector.ProjectDisplayTree CtrlRAM replacement projection
Observed: A replacement covering one entire declared target publishes an identical root and child range, requiring a redundant disclosure before Result appears.
Expected: Apply the existing declared-child equality rule: the root is the leaf when its only child covers all root ranges. Multiple distinct targets remain children.
Evidence: Owner-reported NF CtrlRAM scenario; CtrlRamFileRootsExcludeReferenceDeclarations previously required the redundant child.
Owner: primary runtime, local/ui-layout-tree
Resolution: Local projector correction. MemoryLayoutDisplayTreeTests.CtrlRamFileRootsExcludeReferenceDeclarations covers one and multiple targets; OutputLayoutIntegratedBehaviorTests.ReplaceLeavesShowNamesSourcesAndResultsWithoutOuterGaps checks root source, range, bytes and Result with one bar. Execution pending.
