# BUG-20261215-retirement-selective-vn-evidence: Preserve the archived selective-VN Golden entry

Status: fixed locally and verified
Severity: P2 evidence regression
Found: 2026-12-15, Task 53c before/after Bootstrap case inventory
Observed: Deleting the V2 runtime fixture removed RuntimeReferenceCandidateMatchesArchivedTpBaseLegacyCombinerGoldenAsync. Independent review mapped its exact three artifacts and full-output oracle to the existing ReplaceCliCommandTests.Nt51926CtrlRamReplaceAcceptsTpFirmwareBase; only immutable-input snapshots were absent there.
Expected: Retain the same Standard Merge TP input, CtrlRAM VN input and selective-vn-regression-output oracle without duplicating the current IC entry point.
Resolution: Extended the existing CLI preview/build test with before/after snapshots for both input files. Its original complete bytes, manifest hash and exact changed-range assertions remain. No compiler, expected byte/hash, Golden BIN, or production behavior changed. Removed the unused OwnerRegressionCase record; the retired V2 compile/execution helpers remain deleted.
Evidence: $NFC_TEST_AREA_ROOT/53c; the primary records the fresh narrow and acceptance results there.
Owner: Task 53c primary; integration remains blocked on the other declared gates.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-header-cli.trx:21 passed, including CLI Preview/Build complete-output and immutable input-file assertions.
