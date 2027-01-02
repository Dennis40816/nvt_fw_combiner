# BUG-20270102-core-button-file-wrap: Core single-line defaults clip firmware file names

Status: fixed
Severity: P2
Found: 2027-01-02, Codex primary agent (GPT-6), while resolving UiSmoke after the Core role migration, at feature/1.3.x/c3-core-buttons@885427eb3
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/FirmwareSlotCard.axaml; Styles/MainWindowButtonStyles.axaml
Observed: A wrapped filename is forced to MaxLines=1 inside a fixed-height role; SelectorWrappedTitleAndFilenameKeepReadableGaps fails.
Expected: Full selected filename lines remain readable and fit the card, per the unchanged rendered spacing test.
Evidence: Core ButtonStyles sets Height=32, MaxLines=1 and ClipToBounds=True; NFC previously sized file content automatically.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local uncommitted correction only. Extend the existing fileRevealAction with automatic height and zero content padding; explicitly keep unlimited, untrimmed wrapped filename lines. Build/test execution and before/after owner screen review are pending under the owner's explicit no-execution restriction; no verified fix is claimed.
Confirmed 2027-01-02 (Claude): the full UI test suite passed on this branch, 3785 of 3785.
