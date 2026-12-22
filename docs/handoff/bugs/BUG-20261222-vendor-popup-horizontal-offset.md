# BUG-20261222-vendor-popup-horizontal-offset: Upward Vendor list shifts left

Status: fixed
Severity: P3
Found: 2026-12-22, Codex, reproducing audit130 on 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/VendorOptionsSection.axaml.cs
Observed: The upward Vendor popup starts at x=790 while its control starts at x=806, with both 190 DIP wide.
Expected: Both edges align, per the approved dropdown design and audit130 Merge row 2.
Evidence: UpwardVendorPopupAlignsWithBothControlEdges failed in all four theme/language combinations before the fix; the 33-test layout group passed afterward. Shared IC and Mode dropdown tests retain both horizontal edges and their 4 DIP downward gap.
Owner: Codex, feature/1.3.0/audit130-fixes
Resolution: Use TopEdgeAlignedLeft for Vendor instead of centered Top placement. Reuse the existing shared shadow-margin offsets without changing shared styles or tokens. Before/after frames are retained in the owner's auditfix-shots directory; test evidence is in D:/NvtFwCombiner-TestArea/auditfix.
