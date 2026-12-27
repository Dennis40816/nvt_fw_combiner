# BUG-20261226-changed-rule-skip: Consent can run a replacement for a skipped script

Status: fixing
Severity: P1
Found: 2026-12-26, Codex (GPT-6), checking the supplied finding at feature/1.3.x/script-report-parity@f61a09b32651
Where: MergeCliCommandHandler.Skips.cs and OutputDeliveryConfirmationViewModel.cs
Observed: The app checks the replacement by default while the CLI refuses it.
Expected: Both entry points require a decision on the new content. See docs/contracts/saved-composition-rule-v3.md.
Evidence: Static comparison of the paths above. Regression coverage in OrdinaryConsentCannotRunAReplacementScript and RunRefusesWhenASkippedScriptHasChanged.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local patch awaiting the reserved test slot.
