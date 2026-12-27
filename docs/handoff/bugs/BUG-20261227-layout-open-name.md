# BUG-20261227-layout-open-name: Open row clips name descenders

Status: fixed
Severity: P3
Found: 2026-12-27, a review of headless captures on 1.3.x@d967d7d5a, fixed by Codex
Where: src/NvtFwCombiner.Presentation.Avalonia/Styles/OutputLayoutNodeStyles.axaml:11
Observed: The address line cuts off descenders in an opened source name.
Expected: The shaped name fits its line.
Evidence: The capture shows clipping in display.bin. The open style enlarged the font but retained the closed line height.
Owner: Codex, feature/1.3.x/refused-range-notice
Resolution: Local open-row style change verified by OpenRowFitsTheFullHeightOfTheSourceName.
