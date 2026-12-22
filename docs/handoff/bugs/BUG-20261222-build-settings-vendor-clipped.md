# BUG-20261222-build-settings-vendor-clipped: Expanded scripts clip Vendor settings

Status: fixed
Severity: P2
Found: 2026-12-22, Codex, reproducing audit130 on 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/OutputDeliveryConfirmationModal.axaml
Observed: At 1280 by 900 with three scripts and Detail expanded, Vendor extends 23 DIP below the settings viewport in English and 30 DIP in Traditional Chinese.
Expected: The full Vendor section remains above consent, per the approved N-45 picture and audit130 Merge row 1.
Evidence: ThreeExpandedScriptsKeepVendorAboveConsent failed in all four theme/language combinations before the fix; the 33-test layout group passed afterward, including the existing stable fill-byte validation layout tests.
Owner: Codex, feature/1.3.0/audit130-fixes
Resolution: Raise the existing modal maximum height from 760 to 800 DIP. This preserves the accepted three-line validation reserve and independent consent scrolling. Available window space still constrains the modal. Before/after frames are retained in the owner's auditfix-shots directory; test evidence is in D:/NvtFwCombiner-TestArea/auditfix.
