# BUG-20261215-retirement-golden-fixtures: Retained Golden fixtures still assume V2-only provenance

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, Task 53c requested Bootstrap filter after V2 removal
Where: CanonicalV2StandardMergeGoldenTests, Nt51950Nt51951V2StandardMergeGoldenTests, V2StandardMergeGoldenTestSupport; BuiltInCtrlRamFirmwareConfigSourceModelTests
Related fixtures: MemoryLayout built-in fixtures retained legacy family-map getters, reused bound production fingerprints in synthetic projection capabilities, and supplied a pre-ADR-0076 minimal CtrlRAM marker. AbMergePrimaryFirmwareConfigTests also created another IC source instance before asserting shared definition reference identity.
Observed: Retained Golden tests reached a legacy-only ResolvedMap provenance getter; synthetic DP Perspective host runs failed before output comparison; a source model guard enumerated deleted V2 family JSON and obtained an empty map set.
Expected: Preserve complete independent expected output bytes and hashes while constructing fixtures through current IC products and checking current IC physical/source facts. Native source guards must inspect admitted IC declarations.
Evidence: $NFC_TEST_AREA_ROOT/53c/step4-bootstrap-acceptance.log. The five stored-expectation methods independently pass all 74 rows on the same source.
Owner: Codex primary integration and bounded test migration writer.
Resolution: Diagnose typed run issues, migrate obsolete fixture assumptions and data reads, and rerun affected methods plus the requested filter. Do not alter Golden bytes, expected hashes, independent byte-oracle construction or production behavior to make the tests pass.
Accepted disposition: ADR 0089 supersedes seven old TP-overwrite success vectors; retire those rows intact, retaining current ExclusiveMerge independent oracles and actual owner Golden cases. One duplicate count-3 direct numeric compiler row is retired with the old compiler API; actual count-3 public Cascade authoring remains covered. These are not output-byte fixes or product support changes.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-root.trx:111 passed; acceptance-bootstrap.trx:504 passed/4 private skips. Obsolete ADR0089 vectors retired without expected-value edits.
