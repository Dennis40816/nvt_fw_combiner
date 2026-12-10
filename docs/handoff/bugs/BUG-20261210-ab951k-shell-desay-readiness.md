# BUG-20261210-ab951k-shell-desay-readiness: Fifteen AB shell lifecycle cases cannot reach their build setup

Status: open
Severity: P1
Found: 2026-12-10, Codex, while expanding AB UI filters for ab951k
Where: tests/NvtFwCombiner.UiSmoke.Tests/ShellNavigationSystemTests.AbMergeClear.cs; CreateLoadedFormatAbViewModelAsync in ShellNavigationSystemTests.EventBufferFormat.cs
Observed: Fifteen cases fail before exercising delayed output or navigation because CanBuildMerge is false: AbMergeUnchangedInputsPreserveDelayedOutput (4), AbMergePageClearRejectsDelayedOutput (5), AbMergeReadinessWaitPreservesOnlyCurrentOrOwnedBuild (4), and AbMergeSlotClearRejectsDelayedOutput (2). The displayed readiness sentence nevertheless says the inputs are ready.
Expected: These tests require an accepted setup before lifecycle assertions. The setup helper explicitly constructs NT51950 Dummy DP with TP format 0x97. The task excludes Desay changes, so the setup and product policy must remain unchanged here.
Evidence: ab951k-after-pin1 and ab951k-after-pin2 each fail the same fifteen cases. The latter UiSmoke run also has seven failures using the known OSD/0x97 fixture and one screenshot failure, for 77 passed / 23 failed in total. The final screenshot-only correction passes in ab951k-final-pin1.
Owner: host / Desay removal workstream
Resolution: Open. The 0x97 setup connects these cases to the excluded format, but a clean pre-task baseline was not executed; do not call the fifteen failures proven pre-existing or silently add them to the earlier ten-case census. No Desay code, fixture or expectation was changed.
