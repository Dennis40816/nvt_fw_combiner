# BUG-20261222-user-scripts-link-above-folder: a link above the user-scripts folder blocked every run

Status: fixed
Severity: P1
Found: 2026-12-22, Claude Code session, release review of `1.3.0` at `0c2c1f3218a1832382e84fcfcdfa3b81d02289a4`.
Where: `src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptUserFolder.cs`, `RejectLinkedAncestors`.
Observed: the link check walked from each user-scripts path up to the drive root. A junction above the folder, such as a redirected AppData, returned `UnsafePath` even with no user script installed. Customized Merge could not produce output. Reproduced with a junction in a test directory, not on a real redirected profile.
Expected: links above the user-scripts folder belong to the Windows profile. Links at the folder or below it are still refused.
Evidence: `JunctionAboveUserDirectoryStillReadsAndPreparesRun` failed for both cases before the change.
Owner: claude/claude-sonnet-5-5. Scope approved by the project owner on 2026-12-22.
Resolution: the walk stops at the user-scripts folder. A path outside that folder, such as an import source, never reaches it and is still checked up to the drive root.

Not changed, still open:

- Writes under a junction above the folder (import, saving script settings or globals) are still refused by the Core atomic writer, which compares the resolved directory path.
- A OneDrive placeholder import source is refused by the Core regular-file guard, which is a separate check.
- Not tested on a real redirected profile.
