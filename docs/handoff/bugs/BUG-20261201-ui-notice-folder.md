# BUG-20261201-ui-notice-folder: Build notice lost its folder action

Status: fixing
Severity: P2
Found: 2026-12-01, Codex (runtime model not exposed), during the owner-authorized UI lane, at 25a3d67af31c970f50d98670699965687ff4278e
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/BuildCompletedNotice.axaml
Observed: The preceding lane removed the notice folder button and its text resource; the host reported the folder-action outcome test failing.
Expected: The owner requires the notice and rail entry points to remain, sharing BuildResult.RevealOutputCommand.
Evidence: BuildOutcomeTests.BuildCompletedRevealFailureKeepsNoticeOpen(true); commit 1d2c73de4 geometry assertion.
Owner: Codex, current task branch
Resolution: Uncommitted local patch only. Restored the action, text, tab order, focus and geometry assertions; consolidated the latest-output command. Host execution pending.
