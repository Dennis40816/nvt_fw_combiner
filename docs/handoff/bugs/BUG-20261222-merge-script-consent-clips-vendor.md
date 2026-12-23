# BUG-20261222-merge-script-consent-clips-vendor: Expanded script consent clips the Vendor row

Status: open
Severity: P2
Found: 2026-12-22, Codex, during the Merge 1.3.0 screen audit at detached HEAD 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4.
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/OutputDeliveryConfirmationModal.axaml:43
Observed: In the normal 1280x900 English Customized Merge dialog with three scripts and Detail expanded, the initial settings viewport ends at y=571 while the Vendor section ends at y=594. The Vendor label and dropdown are visibly clipped before the consent section. Both themes reproduce it.
Expected: PR #1114 after-expanded-light.png and the approved N-45 board show the complete Vendor row above consent. The accepted N-45 differences do not include clipping this row. Later accepted flow-message exceptions also do not list this combined state.
Evidence: audit130-merge/app/scripts-all-light.png, scripts-all-dark.png and app/measures.txt in the private UI audit run. Settings extent is 444 DIP versus a 421 DIP viewport, at offset zero. The same three-script names, English language and 1280x900 frame are used; hashes remain 64 hex digits.
Owner: unassigned
Resolution: Not fixed; audit only. The fill-byte validation reservation at line 181 and fixed 760 DIP surface cap at line 25 are relevant layout constraints; exact correction remains to be assessed.
