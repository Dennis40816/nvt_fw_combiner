# BUG-20261217-layout-tree-template-stretch: New display-tree templates must stretch their content

Status: fixed
Severity: P2
Found: 2026-12-17, Codex/GPT-6, during local display-tree implementation over 3882a1f5.
Where: `OutputLayoutNodeStyles.axaml`, `OutputLayoutTreeTests`.
Observed: The first local render painted only the label-sized area inside each proportional segment and row. Selected tiny segments also failed the required name-width check.
Expected: The v11 display reference requires full-width row headers and proportional segment fills, with selected names fitting inside the card.
Evidence: Initial headless run: 7 passed, 5 failed; PNG inspection confirmed undersized template content. Three failures were the first/middle/last tiny-segment cases. The other two were an incorrect font-feature collection assertion, corrected to compare parsed features.
Owner: Codex/GPT-6, `local/ui-layout-tree-view`.
Resolution: Explicitly stretch the buttons and their template content presenters. The corrected local patch passes the new 12-case tree suite and the 4 existing standalone-parts render cases. No firmware behavior changes. The work remains uncommitted for integration.
