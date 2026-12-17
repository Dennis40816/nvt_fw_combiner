# BUG-20261217-layout-tree-automation-notification: Row disclosure changes do not notify automation

Status: fixing
Severity: P2
Found: 2026-12-17, Codex primary runtime, lt-ports at local/ui-layout-tree@7351847d91f1e4ba6399ee040b92195f12ea0e96
Where: OutputLayoutRowList and OutputLayoutDisclosureButton
Observed: Row providers expose the current expansion state, but the tree never calls the existing NotifyExpansion method. The row callback also compares against the original captured open state.
Expected: Notify an attached row peer when its expansion actually changes, with idempotent Expand/Collapse and correct sibling switching.
Evidence: Static owner search finds NotifyExpansion without callers before this patch; deleted OutputLayoutDisclosureAutomationTests.OnlyActiveLineExposesExpandedStateAndNotifiesOnSwitch at 3544d481c^ establishes the retained behavior.
Owner: primary runtime, local/ui-layout-tree
Resolution: Reused NotifyExpansion and the provider's existing idempotence check. OutputLayoutTreeTests.DisclosurePeersReportOnlyActualTransitionsAndSwitchTheActiveRow added; execution pending.
