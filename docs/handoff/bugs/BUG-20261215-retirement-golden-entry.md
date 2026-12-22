# BUG-20261215-retirement-golden-entry: Retirement removed an independent Golden entry

Status: fixed; entry restored and the private output executed
Severity: P1
Found: 2026-12-15, independent Codex reviewer, Task 53c uncommitted retirement patch
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleGoldenExecutionTests.cs, PrivateFooterCaseMatchesCompleteGoldenAsync
Observed: The comparison-test pruning removed a caller of VendorFooterSharedHostTests.VerifyCanonicalFooterCaseAsync even though that helper executes the current host and compares the complete owner-certified private footer output. The remaining synthetic footer vectors do not execute that private case.
Expected: Retirement removes only the displaced V2 path. Independent Golden entry points and their existing private-evidence gates must remain.
Evidence: The deleted method at HEAD calls the shared host helper without a V2 source/compiler dependency; the local tree has no remaining caller.
Owner: Codex primary integration; stored_delivery_tests owns the affected fixture.
Resolution: Restore the independent entry, retain its existing private-evidence gate, and rerun the required Bootstrap Golden filter. No expected bytes or hashes may change.

Verification: acceptance-bootstrap.trx retains the original private footer skip. The complete262160-byte output was not executed locally; integrator evidence remains required.

Host verification 2026-12-15: on tree 5b672c3e8c4fb67cfaa344f499ea27bb6d7fce27 the private Golden filter passed
107 of 107 with 0 skipped. It includes PrivateFooterCaseMatchesCompleteGoldenAsync, so the complete private
footer output was compared. No expected bytes or hashes changed.
