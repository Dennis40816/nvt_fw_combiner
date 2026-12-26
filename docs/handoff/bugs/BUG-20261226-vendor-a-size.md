# BUG-20261226-vendor-a-size: Build omits the A FlashCode footer from its size

Status: fixed
Severity: P2
Found: 2026-12-26, Codex GPT-6, confirming the delivery brief on feature/1.3.x/vendor-delivery-facts@f61a09b32651
Where: OutputDeliveryConfirmationViewModel.Summary.cs:36 and OutputDeliveryConfirmationViewModel.VendorOptions.cs:26-33
Observed: The A row displays only the payload length and receives no size notification when the footer changes.
Expected: Show the complete additional file length under ADRs 0092 and 0100.
Evidence: CompositionRunService.cs:445-459 finishes each extracted payload separately. VendorFooterReader.Length shares the builder's 16-byte length.
Owner: Codex, feature/1.3.x/vendor-delivery-facts
Resolution: Fixed on feature/1.3.x/vendor-delivery-facts. AdditionalFlashCodeSizeTracksTheFooter covers it.

## Admission

- R2, local change to the vendor port. Codex owns the vendor session and port, vendor and confirmation view models, the UI test and this record.
- Searched for GetOutputLength, VendorFooterReader.Length, AdditionalOutputSize and NotifyVendorOptions. Extend IVendorOptionsSession with the existing primary length calculation. Reuse VendorOutputSize, so both rows write the footer the same way, and the vendor change notification.
- Check the bound A size when switching the footer on and off, and compare the finished file length. Keep the primary display and all payloads, ranges, ordering, integrity, names and support unchanged.
- Review the frozen diff and run the focused UI, session and architecture checks before integration.
