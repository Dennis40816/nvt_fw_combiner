# BUG-20261215-retirement-ic-admission: Retirement removed current IC admission tests

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, Task 53c test writer's post-pruning self-review
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcCatalogCompatibilityTests.Admission.cs
Observed: Reachability pruning removed nineteen current IC admission methods through a shared helper classification, although the methods use current Catalog, Policy and Publications and do not depend on the retired V2 source.
Expected: Preserve current IC fail-closed admission tests for missing selections, foreign axes, duplicate policy and unknown integrity; remove only live V2 comparisons and their unused helpers.
Evidence: The current fixture retains Catalog/Policy/Publications, so the admission methods can reuse those exact owners without a second compiler or old bundle data.
Owner: stored_delivery_tests, primary integration.
Resolution: Restore the IC admission methods and their minimal current IC projection/issue helpers, audit similar classifications, and execute the changed methods. No expected output or fingerprint may change.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-restored.trx:699 passed, including restored IC refusal/source-custody assertions.
