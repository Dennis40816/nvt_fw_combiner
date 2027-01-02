# BUG-20261226-changed-rule-skip: Consent can run a replacement for a skipped script

Status: fixed
Severity: P1
Found: 2026-12-26, Codex (GPT-6), checking the supplied finding at feature/1.3.x/script-report-parity@f61a09b32651
Where: MergeCliCommandHandler.Skips.cs and OutputDeliveryConfirmationViewModel.cs
Observed: The app checks the replacement by default while the CLI refuses it.
Expected: Both entry points require a decision on the new content. See docs/contracts/saved-composition-rule-v3.md.
Evidence: Static comparison of the paths above. Regression coverage in OrdinaryConsentCannotRunAReplacementScript and RunRefusesWhenASkippedScriptHasChanged.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Fixed in #1428: a changed skipped script has no run, which blocks both the app and the CLI; regressions `OrdinaryConsentCannotRunAReplacementScript` and `RunRefusesWhenASkippedScriptHasChanged`. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Local patch awaiting the reserved test slot.
