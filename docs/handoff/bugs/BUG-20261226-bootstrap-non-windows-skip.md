# BUG-20261226-bootstrap-non-windows-skip: Local skip list names a retired method

Status: open
Severity: P2
Found: 2026-12-26, Codex/GPT-6, during the CI partition inventory on
`feature/1.3.x/stale-test-names` at `ab96a3d55c22`.
Where: `scripts/verify.py` in `WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS`.
Observed: A local non-Windows Bootstrap run expects a skipped result for
`Nt51951PublicHostBuildAcceptsOneTpFileForBothLogicalSlotsAsync`. The method
no longer exists, so discovery cannot supply that identity.
Expected: `require_discovered_test_results` requires the observed skipped
identities and their multiplicities to equal the approved set.
Evidence: Commit `2635abf0b` replaced the fact in
`AbMergeGoldenRegressionTests.PublicHost.cs` with the two-row theory
`Nt51951SharedTpPublicHostEnforcesPrimaryValidityAsync`. Static inspection
only. Hosted CI uses `DOTNET_PRODUCER_WINDOWS` and omits this list.
Owner: unassigned
Resolution: Open for a separate review of the non-Windows skip inventory.
The CI partition cleanup leaves skip approvals unchanged.
