# BUG-20261228-source-card-actions-overlap: Source card actions cover the Length field under a message

Status: fixed
Severity: P3
Found: 2026-12-28, Claude Sonnet 5.6, while checking headless captures, at 1.3.x@1027be6f9
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/FirmwareSlotCard.axaml (SlotActions)
Observed: When a Customized Merge source shows an error, Browse and Remove move down onto the Length field, at every window width.
Expected: The actions stay on the card header area and cover no field.
Evidence: Headless measurement at 940, 960, 1100, 1280 and 1536 wide. A local value hid the source card style.
Owner: Claude, feature/1.3.x/narrow-layout
Resolution: The card sets top alignment for a loaded source and a style keeps the position; verified by SourceActionsStayPutWhenTheCardShowsAnError.
