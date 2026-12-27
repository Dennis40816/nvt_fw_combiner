# BUG-20261226-report-overwrite-message: The report toast suggests retrying a protected destination

Status: fixing
Severity: P2
Found: 2026-12-26, Codex (GPT-6), checking review item 4 at feature/1.3.x/script-report-parity@70bbd57adbd7
Where: ReportModal.axaml.cs:112 and ReportPresentationViewModel.cs:391
Observed: Only the diagnostic contains the overwrite refusal. The visible message suggests retrying.
Expected: Identify the protected file and direct the user to choose another file in both languages.
Evidence: ReportSavePreservesTheFilesOfTheOriginalBuild checks the visible and accessible text and the original files.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local correction awaiting the reserved test slot.
