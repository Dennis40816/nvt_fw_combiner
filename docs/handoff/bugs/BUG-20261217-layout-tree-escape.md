# BUG-20261217-layout-tree-escape: Escape does not close the selected tree path

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, lt-ports at local/ui-layout-tree@7351847d91f1e4ba6399ee040b92195f12ea0e96
Where: OutputLayoutRowList.Navigate
Observed: The keyboard handler covers activation and arrow navigation but never handles Escape, so an open row cannot be closed with Escape.
Expected: Close the innermost disclosure, return focus to its row, and let Escape bubble when no disclosure is open, preserving the deleted interaction tests' behavior.
Evidence: Static comparison with OutputLayoutPanelInteractionTests.EscapeClosesButTabAndPointerExitKeepTheClickedPath and EscapeBubblesWhenItDidNotCollapseAnything at 3544d481c^.
Owner: primary runtime, local/ui-layout-tree
Resolution: Local correction and OutputLayoutTreeTests.EscapeCollapsesOneLevelWhileTabAndPointerExitPreserveThePath added. No test executed; dispatching-session validation pending.
