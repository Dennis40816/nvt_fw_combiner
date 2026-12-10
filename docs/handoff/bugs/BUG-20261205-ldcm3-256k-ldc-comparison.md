# BUG-20261205-ldcm3-256k-ldc-comparison: Missing exact 256K LDC declaration allowance

Status: fixed and verified locally; host integration pending
Severity: P2
Found: 2026-12-05, primary runtime, at 23a425c7cd7c85f56180ae4c57db7204bf3381bd plus local publication pins
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcContractProjection.LdcPins.cs
Observed: ldcm3-2 AllRoutesAndIcsHaveFullValueComparisonsAndBlockingPins rejects the additional NT51951 Standard 256K LDC input slot after formal publication admission succeeds.
Expected: ADR 0090 explicitly accepts optional whole-file LDC at 256K, 512K and 1024K. The comparison must retain the exact old/new slot arrays as a visible approved difference, without admitting any other route, field, order or value change.
Owner search: ExpectedLdcDifferences / MatchesExpectedDifferences; reuse and extend the existing exact allowance table, not the general comparator or product declarations.
Resolution: Include the exact 256K publication, selection-group and catalog-slot coordinates in the existing allowance owner; extend its singleton, coordinate-erasure and catalog-mutation controls. No firmware bytes, integrity admission, public selection gate or legacy window test changes.

Verification: ldcm3-3 format/build pass; Architecture 667/667; affected Bootstrap 381 passed with only the ten retained old-window failures. The complete catalog comparison and 19 additional 256K allowance/control rows pass. GoldenRegression 15/15; policy Infrastructure 23/23. All allowances still require an exact route, path, complete singleton difference and exact ordered old/new values; unknown integrity and the closed publication gates remain asserted.
