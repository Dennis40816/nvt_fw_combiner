# BUG-20261201-ui-resize-sync: Narrow workspace test loses its injected issue list on resize

Status: fixing
Severity: P2
Found: 2026-12-01, Codex (runtime model not exposed), during the owner-authorized UI lane, at 25a3d67af31c970f50d98670699965687ff4278e
Where: tests/NvtFwCombiner.UiSmoke.Tests/MergeWorkspaceNarrowTests.cs
Observed: The issue toggle stayed hidden after resizing from 1000 to 999. The list moved to the narrow host, its bindings were read again, and the model the test had set by hand became null.
Expected: The same issue list and selection must move at the 1000 boundary, per MergeWorkspaceNarrowTests.ResizeAcrossTheThresholdKeepsTheSelection.
Evidence: Host run at 999 reported a narrow layout (wide column hidden) with a null list model. A late ClientSize publication was not the cause.
Owner: Codex, current task branch
Resolution: The test now publishes a warning through the issue projection and keeps the same 999/1000 assertions. No product change.
