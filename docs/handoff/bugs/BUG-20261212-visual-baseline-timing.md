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
