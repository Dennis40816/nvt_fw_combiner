# BUG-20270102-core-button-toolchain-candidate: A toolchain candidate is clipped to the button height

Status: fixed
Severity: P1
Found: 2027-01-02, Claude review of the Core button migration, at feature/1.3.x/c3-core-buttons@5f8606070
Where: src/NvtFwCombiner.Presentation.Avalonia/Resources/SettingsToolchainPageTemplate.axaml
Observed: The candidate button shows a full path above a version, and the role fixed it at 32 high with one line each.
Expected: The button grows to show the whole path and the version.
Evidence: Core ButtonStyles sets Height to NfcControlHeight and MaxLines=1.
Owner: Claude, feature/1.3.x/c3-core-buttons
Resolution: The button carries the toolchainCandidate class, which takes an automatic height and wraps its text. ToolchainCandidateShowsItsWholePathAndVersion asserts it.
