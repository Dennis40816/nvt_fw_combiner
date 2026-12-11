# BUG-20261211-ldcver-ab-ldc-version-fact: AB LDC card omits the typed LDC version fact

Status: open
Severity: P2
Found: 2026-12-11, Codex primary, while inspecting task2's AB optional-LDC screenshots at feature/1.3.0/nt51951-ldc-version-stack@842d5cec409f3d68c0ae8fd7803539654310d2cb plus the local stack.
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MergePresentationViewModel.Requirements.cs, AB slot construction; FirmwareInspectionSession.cs, GetFirmwareFacts
Observed: The actual AB page loads the optional LDC and previews an `L00` filename token, but the LDC card has no version fact in either theme or Details state. The existing screenshot test passes because it checks selection and card visibility, not the version fact.
Expected: The selected LDC displays its typed version under the localized LDC version label, per ADR 0090's LDC version display amendment.
Evidence: the local UI test log and the AB LDC screenshots in the test area. AB constructs FirmwareSlotViewModel without addressSpaceId, leaving AddressSpaceId null; the shared LDC fact projection requires AddressSpaceId == LdcInput. Standard Merge's actual-control LDC fact tests pass.
Owner: Integrating session / LDC version UI owner.
Resolution: Open. This run regenerated the seven requested derived surfaces and did not expand that scope into a new production UI correction. Reuse the existing input binding address space and shared fact renderer; add the fact assertion to the existing AB screenshot test rather than a second workflow.
