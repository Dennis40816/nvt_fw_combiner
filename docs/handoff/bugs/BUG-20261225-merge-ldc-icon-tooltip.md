# BUG-20261225-merge-ldc-icon-tooltip — LDC icon identifies the file as DP

Status: fixed
Severity: P3
Found: 2026-12-25, Commander report confirmed by Codex GPT-6 on `feature/1.3.x/merge-card-owner@3ba87ba52fea`
Where: `FirmwareSlotViewModel.Icons.cs:18-24`
Observed: Hovering over the LDC icon in Standard or AB Merge shows `DP BIN`.
Expected: The tooltip should match the `LDC BIN` card title and retain the DP picture.
Evidence: Both cards use `FirmwareSlotKind.Dp`. The original tooltip used the icon category alone.
Owner: Codex, `feature/1.3.x/merge-card-owner`
Resolution: The LDC card icon shows the card title, found by the LDC input address space. `LdcSlotCardTests.LdcIconNamesLdcAndKeepsTheDpPicture` fails on the base and passes with the fix.
