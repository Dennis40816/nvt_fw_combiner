# BUG-20261201-ic-int-read-view-roles: Discriminator and full-image metadata read views have conflicting owners

Status: fixed
Severity: P1
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: profiles/ic-files/ic/nt51925.yaml; scripts/ic_files_dynamic_declarations.py; IcMetadataEnvelopeProjector.cs
Observed: Two P1 NT51925 read views cause metadata-views.canonical-view and mask metadata, disclosure and physical route comparisons.
Expected: Dynamic discriminator declarations and full-image metadata ownership must both remain exact, without invented provider facts.
Evidence: The switch parent has no NT51925 read views; P1 adds two metadata:none discriminator views and layout references. Its discriminator_views validator requires both. The existing envelope has no fullImageMetadataViews; IcMetadataOwnerFactTests requires 13 total views and an empty NT51925 ReadViews set. The merge combines these contracts without changing their owners.
Owner: IC integration host
Resolution: Fixed in #820: geometry-only discriminator views have their own exact role (`IcMetadataEnvelopeProjector.Discriminator.cs`, `IcMetadataOwnerFactTests.Discriminator.cs`). Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: A tentative deletion was fully reverted through the formatter after discovering the discriminator requirement. Owner must settle the role distinction before changing declarations, typed exposure or expectations. The canonical metadata refusal remains intact; 136 route-comparison failures need a host diagnostic rerun, not an assumed pass.

## nfc-intfix2 local correction (2026-12-01)

The owner now selects retained V2 declarations/runtime as the arbiter. The local nfc-intfix2 patch extends IcMetadataEnvelopeProjector with the exact geometry-only discriminator role from scripts/ic_files_dynamic_declarations.py:115. The V2 provider declaration is profiles/built-in/package-trust-index.json:583; its family declares version starts at profiles/built-in/nt51925-standard-merge-candidate/families/nt51925-standard-merge.json:621 and :652 and has no fullImageMetadataViews. Identity, map, members, empty metadata, access, evidence, original source identity and capacity must all match. Complete inspection-envelope checks remain unchanged. New tests mutate each field, provider status and the explicit version-slot fact; another test first admits a valid synthetic inspection envelope, then proves it cannot also acquire the geometry-only role. The complete product read-view comparison includes the two independent V2 map projections without filtering actual views. No IC declaration or lock changed.

Verification: based on 63771f7554462f16b07e8c9cff1873f02d8ed7de plus an uncommitted local patch. No dotnet, Git write or independent review was run. The Python validator did not start because the user-level NFC_TEST_AREA_ROOT declaration was absent. Host build, relevant tests and review remain mandatory; this record does not close the bug or certify parity.
