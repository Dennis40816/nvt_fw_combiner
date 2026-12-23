# BUG-20261222-merge-vendor-popup-left-offset: Upward Vendor popup is shifted left

Status: open
Severity: P2
Found: 2026-12-22, Codex, during the Merge 1.3.0 screen audit at detached HEAD 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4.
Where: src/NvtFwCombiner.Presentation.Avalonia/Styles/MainWindowStyles.axaml:266
Observed: Opening the Vendor dropdown gives a 190 DIP popup at x=790 for a 190 DIP control at x=806. All four English/Traditional Chinese and light/dark combinations reproduce the 16 DIP left offset.
Expected: PR #1110 requires the popup to share the control's left edge and width. The original approved vendor design also aligns them. The documented exception for upward opening concerns vertical gap, not horizontal offset.
Evidence: audit130-merge/app/vendor-open-light-en.png and app/measures.txt in the private UI audit run. The current popup and control use the same three example vendors as the approved vendor sample.
Owner: unassigned
Resolution: Not fixed; audit only. VendorOptionsSection.axaml.cs:24 forces PlacementMode.Top, while the shared popup style uses a -16 DIP horizontal offset. The correction needs a fresh placement-specific check.
