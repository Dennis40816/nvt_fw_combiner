# BUG-20261201-ui-card-value-test: Blocker test requires identity from a value projection

Status: fixing
Severity: P2
Found: 2026-12-01, Codex (runtime model not exposed), during the owner-authorized UI lane, at 25a3d67af31c970f50d98670699965687ff4278e
Where: tests/NvtFwCombiner.UiSmoke.Tests/XamlControlStyleContractTests.IssueCards.cs
Observed: Assert.Same compares separate IssueCardViewModel records returned by a computed shell property.
Expected: Validate the complete record value and retain disabled-button coverage and input-correction assertions.
Evidence: MainWindowViewModel.MessageCenter.cs creates a new record for every MergeBuildBlockerCard read; the host reported equal content with different identities.
Owner: Codex, current task branch
Resolution: Uncommitted local patch only. Changed only identity comparison to typed record equality. Host execution pending.
