# BUG-20261129-tpsvn-empty-content-freshness: Empty observations bypass inspection content identity

Status: fixed on `feature/1.3.0/ui-tpsvn`; merge pending
Severity: P2
Found: 2026-11-29, independent Codex/gpt-6-astra static review, while reviewing the local nfc-tpsvn patch based on e02f01df4fd85cffe904693b2aebd01d7b8064bc
Where: src/NvtFwCombiner.Application/Composition/CompositionIssueSnapshotProjector.TpSvn.cs, CreateTpSvnInputs
Observed: The first candidate checked inspection ActualLength/ActualSha256 against the status FileStamp only when TP SVN observations were nonempty.
Expected: A present content inspection must retain the same complete content identity even when TP SVN is undeclared or AB input health blocks its read, per ADR 0015's accepted transport freshness contract.
Evidence: Static counterexample: preserve matching slot/status stamps, remove observations, and change the inspection hash. No test was executed.
Owner: nfc-tpsvn, feature/1.3.0/ui-tpsvn
Resolution: Fixed on `feature/1.3.0/ui-tpsvn`, merge pending, by checking every present content inspection independently of observation count. Genuine pre-content Error keeps null stamp/inspection. EmptyTpSvnInputsRejectForeignInspectionContent covers undeclared Standard and blocked AB with a valid empty-result control. The host test run is recorded in the pull request.
