# BUG-20261221-nt51951-ab-metadata-regions: AB metadata omitted named bank tails

Status: fixed locally; not committed or integrated.
Scope: N-109 NT51951 AB.
Observed: all five AB Merge selections refused Context.CapturedMetadata.ExactSource and catalog Disclosure.CompleteInventory because physical geometry had 24 regions and metadata had 15.
Cause: the retained metadata family envelope did not include the nine newly named physical-map children.
Correction: add a nine-child supplemental region set derived from the declared NT51951 physical map, bind it only to the NT51951 metadata map, and retain the independent accepted-revision comparison. NT51950 shares the original base set and keeps it unchanged.
Evidence: owner-specified heavy-slot verify helper; Bootstrap 680/680, final snapshot/report rerun 6/6, StandardMergeWorkbenchGoldenTests 11/11; final Release build zero warnings/errors; structure and duplication ratchet pass. TRX evidence is under the approved test area, g6pins-final and g6pins-final-golden.
Review: two scoped self-review passes; no open normal-use defect in this scope. Independent firmware-owner review and integration approval remain outside this local run.
