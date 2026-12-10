# BUG-20261203-q221-diagnostic-expectation: Existing diagnostic expectation conflicts with the accepted IC floor

Status: open
Severity: P2
Found: 2026-12-03, Codex, during nfc-q221 on feature/1.3.0/q221-minfw at 77e627766 plus the local Q221 patch
Where: tests/NvtFwCombiner.Bootstrap.Tests/HeadlessInputSlotInspectionContractTests.CtrlRamRepair.cs:87
Observed: CtrlRamAbUnreadableReplacementAndBankBVersionIssueKeepStrictRefusal expects the NT51929 Common FW 0.0.0 refusal to name a 1.0.0 minimum.
Expected: The accepted Q221 declaration raises NT51929 to 2.0.0; the shared selector names that floor.
Evidence: The existing assertion explicitly embeds 1.0.0; the new selector tests cover the 2.0.0 diagnostic. No dotnet execution was authorized for this lane.
Owner: host integration
Resolution: The lane explicitly forbids changing existing expected test values. The old assertion remains unchanged for the host to resolve; the lane does not claim a passing Bootstrap suite.
