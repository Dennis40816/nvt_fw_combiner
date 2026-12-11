# BUG-20261211-nt51951-ldc-card-dp-version: LDC card renders a DP version prerequisite

Status: fixed locally (uncommitted N-100 patch)
Severity: P2
Found: 2026-12-11, Codex, while capturing the N-100 before images at feature/1.3.0/nt51951-ldc-version@71f69972cf81a927dda2b358e2ae1fc450eb9123
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/FirmwareInspectionSession.cs, GetFirmwareFacts
Observed: Standard Merge with DP, TP and LDC selected shows `DP Version` and `Waiting for TP BIN: IC Count` on the LDC card, although the TP card is already verified.
Expected: N-100 requires the selected LDC's BKL MCU version, labeled `LDC version`, with no DP version fact on that card.
Evidence: Before and after Light/Dark captures under the test area's `ldc951-shots/ldc-version` directory; the localized actual-control regression `SelectedLdcDisplaysItsLocalizedVersion` covers both counts, themes, language changes and clearing the input.
Resolution: Project the profile-declared LDC version from the same accepted metadata batch, and select that typed fact by the LDC address-space binding before the existing DP projection.
Owner: N-100 coordinator
