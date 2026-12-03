# BUG-20261203-vendor-method-refusal-readback: Refused footer method stays selected

Status: fixed
Severity: P2
Found: 2026-12-03, independent review of feature/1.3.0/ui-vendor
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/VendorOptionsSection.axaml
Observed: The port turns the method read-only while the user picks, refuses the write and republishes the same choice list. The drop-down keeps showing the refused method.
Expected: The control displays the port's accepted value, also when the choice list instance does not change.
Evidence: RefusedMethodReturnsToTheAcceptedChoice failed with expected checksum32, shown crc32 (host run vendor-9-red). The earlier version of the test passed only because the fake copied the list on every publication.
Owner: Claude Code, feature/1.3.0/ui-vendor
Resolution: The method drop-down uses the same readback as the switch after each selection change. The fake keeps an immutable choice list, so the test publishes the same instance.
