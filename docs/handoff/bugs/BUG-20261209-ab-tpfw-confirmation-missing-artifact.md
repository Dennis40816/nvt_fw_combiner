# BUG-20261209-ab-tpfw-confirmation-missing-artifact: confirmation omits mandatory TPFW delivery

Status: fixed
Severity: P2
Found: 2026-12-09, Codex (original model not recorded in repository evidence; record findings by Claude Opus in PR-B2), during abtpfw6 review preparation at feature/1.3.0/ab-tpfw-intermediate@4ad3436127f41d8b993f0d8a4a832709a97e3b70.
Where: OutputDeliveryConfirmationViewModel.Summary.cs and OutputDeliveryConfirmationModal.axaml, DeliveredItemsSummary.
Observed: Normal AB confirmation has no TPFW filename or artifact row. Its delivery description counts the primary and sources; the mandatory intermediate is not projected into the modal. The default bundle folder is shown.
Expected: The abtpfw6 owner brief requires the separate `NT{ic}_TPFW_A_{tp-a}_B_{tp-b}_{date}.bin` in the Normal AB delivery list. ADR 0036 and ADR 0050 declare the mandatory delivered intermediate.
Evidence: Commit 16b0f46805e6590043a2acde73873049764ba083 adds TpFirmwareFileNameValue in OutputDeliveryConfirmationViewModel.Summary.cs and the read-only TPFW row in OutputDeliveryConfirmationModal.axaml. Tests in tests/NvtFwCombiner.UiSmoke.Tests/OutputConfirmationTests.TpFirmware.cs compare the confirmation name with the written artifact.
Owner: Codex, feature/1.3.0/ab-tpfw-intermediate.
Resolution: Fixed in 16b0f46805e6590043a2acde73873049764ba083; row spacing corrected in 4333f3a65ba1f8b1265ef5dd1786652aeaf8a55d. Application projects the mandatory filename through the accepted proposal. TpFirmwareConfirmationMatchesWrittenFile covers NT51929/NT51950/NT51951, both deliveries and languages; the existing release capture theory guards the viewport. Bundle-only delivery hides the name row and lists TPFW in the contents line, because the row overflowed the 720-pixel frame with CI CJK fonts (4b7765578caebe3ad25dcdfc49469fc04f247d72). See the implementation and test changes in those commits for repository evidence.
