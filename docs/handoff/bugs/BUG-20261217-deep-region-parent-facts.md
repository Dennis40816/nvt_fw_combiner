# BUG-20261217-deep-region-parent-facts: Parent disclosures lose technical facts

Status: fixed
Severity: P2
Found: 2026-12-17, Codex/GPT-6, at feature/1.3.0/ui-layout-deep-levels@054bf8a4cc7c40ee308d877c5d7b42445eaee9bc with local analyzer fixes.
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/OutputLayoutDetails.cs
Observed: Opening a Replace row with declared descendants can leave its technical disclosure unattached. Returning from a child does not restore the top-level parent's technical facts.
Expected: Every selected row retains its published facts and the existing disclosure behavior, per brief-ui-mlc.md and ReplaceOutputLayoutDetailTests.
Evidence: host-mlc-t3.log, both RowSelectionKeepsItsPublishedFactsAndEscapeReturnsToItsDisclosure cases; .tmp/mlc-fix-narrow2.log passes both cases after the local fix.
Owner: Codex/GPT-6, feature/1.3.0/ui-layout-deep-levels.
Resolution: Extend OutputLayoutDetails.Show/SetOpen/ShowFacts. Keep the fixed parent summary while moving the existing technical disclosure to the current selection. Place top-level technical details after the child bands so selecting a child does not move a stationary pointer off its zoom slice (KeyboardSelectionIgnoresHoverWhenChoosingDetailsAndMapping). Firmware execution, bytes, ranges, integrity and support are unchanged.

Final verification: .tmp/mlc-fix-final2.log; UiSmoke 1291, Application 163, Architecture 588 passed; no failures or skips; build, format and structure passed.
