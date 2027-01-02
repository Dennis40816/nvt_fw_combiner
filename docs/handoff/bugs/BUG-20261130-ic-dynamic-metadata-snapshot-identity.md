# BUG-20261130-ic-dynamic-metadata-snapshot-identity: Metadata projection loses map ownership

Status: fixed
Severity: P1
Found: 2026-11-30, primary Codex, during nfc-swdyn3 at feature/1.3.0/ic-swdyn2@0287770d758433eb9cd5af8266f5fbbd6256eb52
Where: IcBuiltInFirmwareSource.MetadataEnvelopes.cs; MetadataPlanEntry.IcContext.cs
Observed: Each ReadMetadataFamilies call creates another EnvelopeResolver and normalized map graph. A physical context resolved by one call cannot satisfy the next call's ReferenceEquals metadata-map admission.
Expected: One immutable source revision retains one owned metadata-family snapshot; equal geometry cannot replace map identity.
Evidence: IcMetadataEnvelopeProjector.Project constructs a new resolver; MetadataPlanEntry.RequireIcMap requires exact map identity. Regression: DynamicMetadataRetainsOneSourceSnapshot.
Owner: nfc-swdyn3
Resolution: Fixed in #820: `IcBuiltInFirmwarePublication` caches the metadata families in one `ExecutionAndPublication` Lazy; regression `DynamicMetadataRetainsOneSourceSnapshot`. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Cache one typed result with Lazy ExecutionAndPublication on the existing source snapshot. No declaration, firmware byte, or admission check changes. Build and test execution remain with the host.
