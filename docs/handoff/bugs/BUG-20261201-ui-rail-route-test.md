# BUG-20261201-ui-rail-route-test: Shell boundary test still expects the workspace Build event

Status: fixing
Severity: P2
Found: 2026-12-01, Codex (runtime model not exposed), during the owner-authorized UI lane, at 25a3d67af31c970f50d98670699965687ff4278e
Where: tests/NvtFwCombiner.Architecture.Tests/PresentationBoundaryTests.ShellSurface.cs
Observed: The assertion looks for BuildRequested on MergeWorkspace after Build moved to the shared rail.
Expected: The shared Merge BuildActions host must route BuildRequested to BuildMergeButton_OnClick.
Evidence: ShellUsesCleanHomeAndIndependentWorkflowPages; MainWindow.axaml MergeBuildActions binding.
Owner: Codex, current task branch
Resolution: Uncommitted local patch only. Retargeted the same event assertion to the rail host, preserving its exact handler name. Host execution pending.
