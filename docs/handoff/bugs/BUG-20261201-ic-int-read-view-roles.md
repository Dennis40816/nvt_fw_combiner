# BUG-20261201-ic-int-read-view-roles: Discriminator and full-image metadata read views have conflicting owners

Status: open
Severity: P1
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: profiles/ic-files/ic/nt51925.yaml; scripts/ic_files_dynamic_declarations.py; IcMetadataEnvelopeProjector.cs
Observed: Two P1 NT51925 read views cause metadata-views.canonical-view and mask metadata, disclosure and physical route comparisons.
Expected: Dynamic discriminator declarations and full-image metadata ownership must both remain exact, without invented provider facts.
Evidence: The switch parent has no NT51925 read views; P1 adds two metadata:none discriminator views and layout references. Its discriminator_views validator requires both. The existing envelope has no fullImageMetadataViews; IcMetadataOwnerFactTests requires 13 total views and an empty NT51925 ReadViews set. The merge combines these contracts without changing their owners.
Owner: IC integration host
Resolution: A tentative deletion was fully reverted through the formatter after discovering the discriminator requirement. Owner must settle the role distinction before changing declarations, typed exposure or expectations. The canonical metadata refusal remains intact; 136 route-comparison failures need a host diagnostic rerun, not an assumed pass.
