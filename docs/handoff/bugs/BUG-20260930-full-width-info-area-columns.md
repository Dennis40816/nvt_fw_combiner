# BUG-20260930-full-width-info-area-columns: the full-width firmware info area keeps three columns on wide windows

Status: fixed (four fact columns are implemented)
Severity: P3
Found: 2026-09-30, owner review of v1.1.15 on a wide window.
Where: `src/NvtFwCombiner.Presentation.Avalonia/Views/FirmwareSlotCard.axaml.cs` `ApplyResponsiveLayout` (1 column
below 480 DIP, 2 below `CompactLayoutBreakpoint`, otherwise at most 3): the firmware facts grid of the slot cards
(for example TP Version, PID, Common FW Version, Event Buffer Version, TP SVN).
Observed: the info area spans the full card width but lays facts out in three columns, leaving wide gaps.
Expected: owner decision 207 (owner wording "由於寬度比較寬 我認為滿版 info 區域預設長度可以調整為 4"), made exact by
decision 291: four label/value groups per row when the area is wide enough, and fewer as the width shrinks.
Evidence: owner review; v1.1.15 screenshots of the Merge and Replace slot cards.
Owner: Codex, `feature/1.3.0/drain-test-and-records` (record closure).

Resolution: closed on 2026-11-29 after source inspection at `a08ba948d`.
Commit `d7a95ce40` implements four fact columns under decision 291. It is an ancestor of this checkout.
`src/NvtFwCombiner.Presentation.Avalonia/Views/FirmwareSlotCard.axaml.cs:81` selects one, two, three or four columns.
The thresholds are 480 DIP, 820 DIP and `820 / 3 * 4` DIP.
`tests/NvtFwCombiner.UiSmoke.Tests/FirmwareSlotFactColumnsTests.cs:106` covers widths 400, 600, 900 and 1200.
The assertions at lines 149 and 152 check the control and the actual grid.
This closes the three-column defect. No new visual acceptance or test pass is claimed.
Tests and screenshots were not run.
