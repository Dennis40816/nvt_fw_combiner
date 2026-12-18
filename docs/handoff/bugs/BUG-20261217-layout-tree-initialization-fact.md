# BUG-20261217-layout-tree-initialization-fact: Initialized gaps lose their source fact

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, lt-ports at local/ui-layout-tree@7351847d91f1e4ba6399ee040b92195f12ea0e96
Where: OutputLayoutNodeViewModel leaf facts
Observed: An unowned gap in a blank-initialized General Merge layout shows From: Unassigned even though the snapshot declares its actual initialization byte.
Expected: Publish the existing initialization fact for known fill; unknown initialization must not claim fill bytes. Supplied child gaps retain their file source.
Evidence: Static comparison with OutputLayoutPanelDetailsTests.UnwrittenRowsRetainSuppliedSourceOrInitialization at 3544d481c^ and MemoryLayoutSnapshot.BlankFillByte.
Owner: primary runtime, local/ui-layout-tree
Resolution: Reused ShellTextResources.GetMemoryUnassignedSource in the existing leaf-fact owner. OutputLayoutIntegratedBehaviorTests.CustomizedMergeMappingAndProblemNavigationUseThePublishedTree asserts the initialization fact; OutputLayoutTreeTests.UnassignedSourcesClaimInitializationOnlyWhenKnown checks unknown/known fill in both languages. Execution pending.
