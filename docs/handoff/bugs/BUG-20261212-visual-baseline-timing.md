# BUG-20261212-visual-baseline-timing: two PNGs differed between captures of one build

Status: fixing
Severity: P2
Found: 2026-12-12, Codex (GPT-6), work item 04 follow-up at feature/1.3.0/04b-visual-determinism@448af3468.
Where: ShellScreenInventoryTests.cs:233,280-286 and ReleaseExampleScreenshots.cs:233-242 at the base commit.
Observed: Windows run 48945990713 at 48923e28 produced 45 files per run. Only
`inventory-Preferences-dark-zh-TW.png` and `nt51950-ab-ctrlram-unsupported-details-closed.png` differed.
Expected: visual-baseline.yml compares identical names, sizes and SHA-256 values for both runs.
Evidence: history can finish before diagnostics refreshes Settings. The first CtrlRAM frame can precede
layout updates and the Fluent Expander chevron animation ending. The original images were unavailable
to identify the differing pixels.
Owner: Codex, feature/1.3.0/04b-visual-determinism.
Resolution: wait for shell startup and share the layout and animation wait before taking each frame.
The hosted two-run comparison is pending.
Residual (2026-12-15, PC-Board, not fixed): the capture is not fully stable yet. In 10 local runs of this fix
merged with 1.3.0 (61abb0f31, then 6aa92193a), the two screens above matched every time. But
`nt51926-gen-flash-details-closed.png`, `nt51927-gen-flash-details-closed.png` and
`nt51929-gen-flash-details-closed.png` switch between two versions. In 6 repeat runs, nt51926 and
nt51927 each gave 3 of one version and 3 of the other. In an earlier pair, nt51927 and nt51929 differed.
Each difference is 12 pixels (x 924-949, y 719-753 of 1440x1100), almost all off by 1 color level and
at most by 2. They sit at the bottom-right rounded corners of the DP input card and the outer input
panel. Nothing visible changes. So `visual / baseline` is
expected to fail on about half of its runs. It is optional and does not block a merge.
Next: NFC refactor tracker item 90, for Codex after the 1.3.0 freeze. A possible fix is to render each
capture from scratch (RenderTargetBitmap) instead of reading the window's last frame. This is not proven.
Fix (2026-12-16, tracker item 90): after the settle wait, `CaptureSettledFrameAsync` renders the whole
window with the product's `DesktopScreenshotCapture.Render(MainWindow)` on a new RenderTargetBitmap.
It no longer reads the window's last composed frame. In 10 local runs on 1.3.0 166131482, all 47 PNGs
had the same SHA-256 in every run, including the three gen-flash screens. The 47 new PNGs are
pixel-identical to an earlier capture of the old code (8816c61e6, run 1 of 6).
The hosted `visual / baseline` run is pending. Status stays `fixing` until it passes.
