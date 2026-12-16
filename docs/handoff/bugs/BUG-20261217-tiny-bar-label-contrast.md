# BUG-20261217-tiny-bar-label-contrast: Tiny bar labels use fill text on a surface background

Status: fixed
Severity: P2
Found: 2026-12-17, primary Codex runtime, while fixing the memory-layout deeper-levels review at feature/1.3.0/ui-layout-deep-levels@24929feb7.
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/CtrlRamZoomBar.cs
Observed: A selected tiny slice label is white on a light surface; the same foreground assignment exists at f7d72cec7 for CtrlRAM bars.
Expected: Tiny labels remain readable before and after selection in both themes. Per the owner's MLC fix brief.
Evidence: TinyLabelsUseSurfaceTextRatherThanFillText fails in both themes before the fix and passes in the final run. The requested after PNG was overwritten and visually inspected.
Owner: primary Codex runtime, feature/1.3.0/ui-layout-deep-levels.
Resolution: Fixed in the local uncommitted patch. Use the existing NfcTextStrongBrush token for tiny targets; retain fill-label foreground for labels drawn on bars. No firmware byte, range, order, integrity, profile, schema or support changes.
Verification: .tmp/mlc-fix2-final2.log: UiSmoke 1296, Application MemoryLayout 163, Architecture 588 passed; zero failures or skips. Build, format, derived non-agent projections and Polytail passed. Full structure was not run because the run forbids the folders it reads.
