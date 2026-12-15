# BUG-20261215-retirement-tp-header-evidence: Retirement removed independent TP Header-copy Golden evidence

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, Task 53c retirement review
Where: TpSvnProfileDeclarationTests.ResolveTpSvnEveryCtrlRamLayoutStampMatchesOwnerHeaderPosition; GoldenInputsCarryTheHeaderCopyStampAtTheirDeclaredLayoutPosition; AbImagesCarryEachBankHeaderCopyStampBankLocally
Observed: Retirement removed nineteen rows (one model invariant, thirteen real Golden artifacts, three real AB artifacts and two synthetic AB vectors) whose fixture used the old profile catalog. Their independent owner offsets, direct four-byte reads, metadata-resolution comparisons and NT51926 opposite-layout counterexamples were lost with that fixture.
Expected: SPEC1833-1836 retains this model. Keep every original artifact path, map id, owner offset, opposite-layout byte value and assertion, using the admitted IC metadata family owner. Main TP SVN inspection and the one NT51923 Report fallback case do not cover these thirteen Header-copy positions.
Evidence: HEAD9bbf5b0162d5a715844f28d602139bb046862582, tests/NvtFwCombiner.Bootstrap.Tests/TpSvnProfileDeclarationTests.cs; $NFC_TEST_AREA_ROOT/53c/root-test-prune-analysis.json.
Owner: Task53c primary integration and bounded test migration writer.
Resolution: Restored all nineteen rows across the three methods and their original assertions. The model invariant retains all eleven members, version-specific offsets and canonical definition identity. Three real AB Golden artifacts and two explicitly synthetic bank-distinct stamps retain their original bank-local assertions. The fixture now finds the exact map through IcBuiltInFirmwareSource.ReadMetadataFamilies and resolves the existing Header-copy structure through FirmwareFamilyResolutionDefinition.ResolveMetadataStructure. No registry, compiler, expected bytes or expected hash changed. Primary narrow execution passed.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-header-cli.trx:21 passed, including all19 restored header-copy rows and the retained model guard.
