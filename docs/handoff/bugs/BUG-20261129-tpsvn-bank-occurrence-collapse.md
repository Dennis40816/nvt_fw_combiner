# BUG-20261129-tpsvn-bank-occurrence-collapse: Equal bank-local TP SVN anomalies collapse

Status: fixed on `feature/1.3.0/ui-tpsvn`; merge pending
Severity: P2
Found: 2026-11-29, Codex (runtime model not exposed), during nfc-tpsvn implementation, at feature/1.3.0/ui-tpsvn@e02f01df4fd85cffe904693b2aebd01d7b8064bc
Where: src/NvtFwCombiner.Application/Composition/CompositionIssueSnapshotProjector.cs, AddTpSvn
Observed: Two CtrlRAM banks with the same slot, local range and anomaly have the same cause key and become one occurrence with two references.
Expected: Preserve both occurrences using the original BankId, with unchanged bank-local coordinates, per the 2026-11-29 TP SVN transport decision in ADR 0015 agreed with the UI session.
Evidence: Static inspection of the base cause construction, which omitted bank identity; not executed. The regression specifies complete ordered occurrences and group membership for equal local ranges.
Owner: nfc-tpsvn, feature/1.3.0/ui-tpsvn
Resolution: Fixed on `feature/1.3.0/ui-tpsvn`, merge pending, by optional RegionId transport and location identity. Regression: TpSvnBanksWithIdenticalLocalRangesRemainDistinctOccurrences; single-bank and output-layout boundary cases added. The host test run is recorded in the pull request.
