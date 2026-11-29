# BUG-20261129-tpsvn-general-empty-freshness: Empty General observations bypass status freshness

Status: fixed on `feature/1.3.0/ui-tpsvn`; merge pending
Severity: P2
Found: 2026-11-29, independent Codex/gpt-6-astra static review, while reviewing the local nfc-tpsvn patch based on e02f01df4fd85cffe904693b2aebd01d7b8064bc
Where: src/NvtFwCombiner.Application/Composition/CompositionIssueSnapshotProjector.TpSvn.cs, CreateTpSvnInputs
Observed: The first candidate returned an empty General result before validating present status identities and the inspection publication.
Expected: Empty observations must not hide stale status route, token, revision or content identity, per the TP SVN transport contract in ADR 0015 agreed with the UI session.
Evidence: Static counterexample: keep the session/wrapper identity current while replacing a General status with a foreign token, revision, route or stamp. No test was executed.
Owner: nfc-tpsvn, feature/1.3.0/ui-tpsvn
Resolution: Fixed on `feature/1.3.0/ui-tpsvn`, merge pending. Exact capability validation now precedes General handling; every present status requires the inspection publication and complete identity checks. The actual General shape without slot statuses returns empty without fabricating a TP SVN publication. Regressions cover both General workflows, foreign statuses, missing publication and foreign exact capability. The host test run is recorded in the pull request.
