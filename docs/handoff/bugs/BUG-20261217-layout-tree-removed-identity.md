# BUG-20261217-layout-tree-removed-identity: Removed input reopens its stale disclosure

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, lt-ports at local/ui-layout-tree@7351847d91f1e4ba6399ee040b92195f12ea0e96
Where: OutputLayoutRowList.OnPropertyChanged and OutputLayoutPanelPresenter.Rebuild
Observed: Replacing Nodes leaves nonexistent ids in OpenPath. Returning the removed input can reopen its former disclosure.
Expected: Retain only the surviving identity prefix for accepted publications. Temporary pending publications must preserve the same-input reselection path.
Evidence: Static comparison with OutputLayoutPanelInteractionTests.RemovedIdentityDropsItsExpansionAndFocus and OutputLayoutBuildTests.StandardMergeReselectingSameDpKeepsTpDetailsOpen at 3544d481c^.
Owner: primary runtime, local/ui-layout-tree
Resolution: Local correction; OutputLayoutTreeTests.RemovingAnIdentityDropsItsPathAndFocus and OutputLayoutIntegratedBehaviorTests.StandardReselectionKeepsTheOpenFileFactsAndIssueSelection cover both lifetimes. Execution pending.
