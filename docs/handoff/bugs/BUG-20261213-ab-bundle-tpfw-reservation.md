# BUG-20261213-ab-bundle-tpfw-reservation: Bundle preview omits the locked TPFW name

Status: fixing
Severity: P2
Found: 2026-12-13, Codex, work item 38 at feature/1.3.0/38-output-delivery@f9776ae11
Where: src/NvtFwCombiner.Infrastructure/Files/CompositionOutputBundlePlatform.cs:65
Observed: Destination validation allocates the optional delivery and source copies without the mandatory intermediate. A source named like TPFW receives a suffix only at writer preflight. A conflicting primary or A can also pass confirmation.
Expected: Confirmation and commit reserve the same locked TPFW before source allocation under ADR 0050 and work item 38.3 E.
Evidence: At the base, ProtectedCompositionDestinationProvider.Intermediate.cs includes the intermediate in CreatePlannedArtifacts while the validator supplies only the optional name to AllocateArtifactNames.
Owner: Codex, feature/1.3.0/38-output-delivery
Resolution: Local change with PreviewReservesIntermediateBeforeAllocatingSourcesAsync and PreviewAndWriterRefuseLockedIntermediateCollision. Execution pending CI.
