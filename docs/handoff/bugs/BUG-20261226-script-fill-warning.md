# BUG-20261226-script-fill-warning: Clearing the fill byte hides a script blocker

Status: fixing
Severity: P2
Found: 2026-12-26, Codex (GPT-6), checking review item 3 at feature/1.3.x/script-report-parity@70bbd57adbd7
Where: OutputDeliveryConfirmationViewModel.Summary.cs:45
Observed: The inline warning hides the script warning even though both issues block Build.
Expected: Keep the decision required by docs/contracts/saved-composition-rule-v3.md visible while editing the fill byte.
Evidence: OrdinaryConsentCannotRunAReplacementScript and SavedSkipAllowsBuildWithoutTheInterpreter cover both script blockers.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local correction awaiting the reserved test slot.
