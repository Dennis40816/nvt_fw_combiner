# BUG-20261225-launcher-primary-label-contrast: Setup uses white text on a light blue button in Dark

Status: fixed
Severity: P2
Found: 2026-12-25, Codex GPT-6, during N-75 on feature/1.3.x/n75-core-theme@76927a999
Where: src/NvtFwCombiner.DistributionLauncher/App.axaml:22
Observed: The enabled Setup primary action forces white text in both themes.
Expected: Use the Core primary label on the accent background with at least 4.5:1 contrast,
as in the primary action checks in XamlControlStyleContractTests.DarkTheme.cs.
Evidence: White on Core 0.9.18 Dark NfcAccentBrush (#5FA5FA) gives 2.55:1 by the
existing relative luminance formula. Core's Nvt.Button.PrimaryLabelBrush (#0B1220)
gives 7.35:1. Both Light labels are white on #1557E9 (5.88:1).
Owner: Codex, feature/1.3.x/n75-core-theme
Resolution: The Launcher uses the Core label. LauncherPrimaryActionKeepsReadableCoreLabel
passed in the local Release run of the whole UiSmoke project at 0ee2b5bad (2026-12-26).
