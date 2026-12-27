# BUG-20261226-version-table-status-overlap: Version status overlaps the published date

Status: fixed on `feature/1.3.x/version-draft-guard`; merge pending
Severity: P2
Found: 2026-12-26, reported to Codex
Where: src/NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowPageTemplates.axaml, SettingsVersionRowTemplate
Observed: At 940 DIP, the horizontal status panel measures the label without a width limit. A long recovery status overlaps the published date.
Expected: Both cells remain readable at the minimum 940 by 640 window in English and Traditional Chinese, with the existing six columns.
Evidence: SettingsViewModel.ProjectVersionRow selects VersionUnmanagedRecovery for an unadmitted folder. VersionPageTests.LongestStatusDoesNotOverlapPublishedDateAtMinimumSize pairs that status with a catalog date and compares both rendered bounds.
Owner: Codex, feature/1.3.x/version-table-narrow
Resolution: The header and the rows share one column definition, and a long status wraps inside its own column. The headless tests passed on 2026-12-27.
