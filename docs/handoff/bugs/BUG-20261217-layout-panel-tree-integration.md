# BUG-20261217-layout-panel-tree-integration: Real panel still used the retired drawing

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, local/ui-layout-tree@93d0a834a5
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/OutputLayoutPanelPresenter.cs
Observed: The main window used Canvas drawing and separate file rows despite the accepted display tree. Open sibling segments were not masked and the disclosure chevron used a text glyph.
Expected: The task's v11 reference and one Application-owned two-level display tree drive both bar and rows.
Evidence: Real main-window five-scene captures; OutputLayoutTreeTests; local broad and correction logs.
Owner: primary runtime, local/ui-layout-tree
Resolution: Local uncommitted integration builds. Broad UI initially passed 826 and failed 17; corrections passed 45 and failed 1; the remaining resource check subsequently passed. Application MemoryLayout passed 174. Visual acceptance remains open.

## Handoff

Done: Wired the real panel to the tree, removed the displaced drawing and its dependent internal tests, joined admission problems, added warning/conflict badge coverage, retained stable node paths, and added Application-owned bank cropping.

Left:
1. CtrlRAM still presents large unnamed roots and screenshots open the first gap instead of the CtrlRAM content.
2. Standard/AB device headers omit the declared IC count; source that fact without inferring firmware topology.
3. Finish v11 pill/shadow, zero-problem color and spacing; check AB names and both sides of rejected-draft conflicts.
4. Complete the behavioral test migration and input-card/issue/layout synchronization evidence. Review the large test-deletion diff before treating coverage as complete.
5. Remove remaining dead visual resources/helpers, add bank-crop regression, rerun the broad UI and Application filters, and repeat visual inspection.

Next command: `Get-Content src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutProjector.DisplayTree.cs`

No Git write or publication was performed. The working tree is the checkpoint; it is compilable but not integration-ready.
