# BUG-20261226-pending-script-summary: A pending script choice looks like a skip

Status: fixing
Severity: P3
Found: 2026-12-26, Codex (GPT-6), checking review item 6 at feature/1.3.x/script-report-parity@70bbd57adbd7
Where: OutputDeliveryConfirmationViewModel.cs:170 and OutputDeliveryConfirmationModal.axaml.cs:132
Observed: With no other selection, the summary says no script will run while the changed script still needs a decision.
Expected: Distinguish a pending decision from a saved skip under docs/contracts/saved-composition-rule-v3.md.
Evidence: BuildReplacesOnlyTheSkipsOfListedScripts checks the summary. OrdinaryConsentCannotRunAReplacementScript exercises Space.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local correction awaiting the reserved test slot.
