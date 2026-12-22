# BUG-20261211-findings-selection-reset: an open finding row in the Issues list closed on every refresh when no session was accepted

Status: fixed (in the commit that adds this record)
Severity: P3
Found: 2026-12-11, Claude Code (Claude Opus 5.5), while re-shooting the pull request 896 pictures on
`feature/1.3.0/ui-allowedlen`@`c565301cdd9fdf6fd4a35e834d478c9006915b8e`. A code read on trunk `1.3.0`@`c279ae1c5` found the cause.
Where: `MergeIssueProjection.PublishFindings`, `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MergeIssueProjection.cs`.
Observed: the Replace page showed a CtrlRAM Base length mismatch. The user opened its Issues row. A later refresh
closed the row while the same finding was still listed. The first capture of the NT51929 dark zh picture and the
NT51950 dark en Before picture for pull request 896 showed the row closed for this reason.
Expected: a refresh keeps the row open while the same finding is still listed. The session path already does this
(`MergeIssueProjectionTests`: "A selected member survives a same-scope refresh" and "Translation retains selection").
Cause: most CtrlRAM input errors do not create an accepted session. The list then shows findings through
`PublishFindings`. That method called `Publish(null)`, which cleared the selected key. It also gave every row a new key
on every publish, so the old key could not match again. The findings path was added on 12-08 (`19e86dfec`) without a
retention rule, and no record asks for the reset.
Triggers in normal use: a late startup stage, a Message Center refresh, a language switch, and another input's
inspection finishing. Each one reaches `MergeIssuePresentationViewModel.Refresh` through `RefreshCommandState` or a
text change. The Merge page uses the same projection, so its findings state (a compile refusal on a Standard or AB
input) had the same behavior.
Product impact: the user had to open the row again to read its details. No output or Build decision changed.
Owner: PC-NFC-UI.
Resolution: a finding row now keeps its key while the same finding is listed. Findings use
`CompiledInputArtifactFindingIdentity` as the key source, and refusal rows use the tuple that already removes duplicates.
`PublishFindings` keeps the selected key when a row with that key is still listed. A finding that leaves the list still
clears the selection, so changing a file still closes the row. `Publish` still closes an open Hex dialog on each refresh,
in both modes. The language-switch test expects that, so it is unchanged.
Test: `CtrlRamIssueTests.OpenFindingSurvivesRefreshWhileStillListed` opens the Base length row, then runs the startup
Message Center refresh and a language switch. The row stays selected and its details stay visible.
