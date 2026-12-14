# BUG-20261213-item34-locator-end-flag-comparison: Route comparisons reject an approved TP read revision in locator outcomes

Status: fixed
Severity: P2
Found: 2026-12-13, Codex (GPT-6), investigating PR #967 on `feature/1.3.0/34-shared-layout` at `39a5fad36d87c2f92439fb730ec850b60ab394f4`.
Where: `FirmwareFamilyResolutionDefinition.MetadataResolution.cs:376` and `FirmwareMetadataStructureResolution.cs:109`.
Observed: The comparison accepts the map's TP read revision but reports the same declaration again through the newly exposed locator outcome, including bank-local compositions.
Expected: Only matching copies of the exact revision admitted by `IcMetadataComparisonFixture.CompareEndFlagReadRevision` may differ. Observed ranges, fallback evidence and decoded values must still match.
Evidence: PR #967 at `9323ee5a9`, `Group06.CtrlRamPublicHostRuntimeMappingMatchesV2`, reported both physical and resolved-map locator deltas for NT51926.
Owner: Codex, `feature/1.3.0/34-shared-layout`.
Resolution: The comparator drops a locator EndFlag difference only where it repeats the accepted TP read revision of the same map; `LocatorReadRevisionRequiresTheSameMapDeltaAndPreservesFallback` guards it. Fixed 2026-12-13 by PC-Worker1 in the commit that adds this file. Release build passes; Bootstrap tests pass in four batches: 25/25, 271/271, 498/498 and 1506/1506 (EdgeCascadeNativeCountHostsMatchV2).
