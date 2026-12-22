# BUG-20261215-retirement-ldc-oracle: Retirement removed independent omitted-LDC rows

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, Task 53c test writer's post-pruning self-review
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.Ldc.cs, LdcAbsentPreservesPublishedPlan
Observed: Two Standard Merge rows compare complete output to ExclusiveMergeByteOracle. They were removed together with one V2-only AB row because their shared method contained a retired comparison branch.
Expected: Preserve both Standard Merge independent byte-oracle rows and remove only the retired AB comparison row/branch.
Evidence: The original rows cover Standard 512 KiB and 1 MiB omitted-LDC output without deriving the expected bytes from the IC result.
Owner: stored_delivery_tests, primary integration.
Resolution: Restore the two Standard rows and execute them with the final Bootstrap evidence filter. No expected output bytes or hashes may change.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-restored.trx:699 passed; both original Standard full-byte oracle rows retained.
