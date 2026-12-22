# BUG-20261215-retirement-metadata-reload: Retirement removed IC reload retention coverage

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, independent Codex reviewer, Task 53c uncommitted retirement patch
Where: tests/NvtFwCombiner.Bootstrap.Tests/CanonicalFullImageMetadataTests.cs, InvalidFullImageProviderRetainsCompletePublication
Observed: Pruning removed four IC provider mutation rows because the method ended with a retired V2 bundle inventory assertion. The IC portion independently verifies atomic reload failure retains the exact previous snapshot and resolved metadata plan.
Expected: Preserve the IC provider ownership and reload retention behavior; delete only the V2-only tail.
Evidence: The existing method constructs IcBuiltInFirmwarePublication from changed IcReadView/MetadataFamilies. Current IcMetadataEnvelopeProjector still owns those provider checks.
Owner: Codex primary integration.
Resolution: Restore the IC portion with its four original mutation rows, remove the obsolete V2 bundle-only tail, and run the changed Bootstrap method.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-restored.trx:699 passed; four IC metadata mutation rows retained.
