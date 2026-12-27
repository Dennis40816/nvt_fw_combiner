# BUG-20261226-report-linked-source: A linked rule folder blocks unrelated report saves

Status: fixing
Severity: P2
Found: 2026-12-26, Codex (GPT-6), checking review item 2 at feature/1.3.x/script-report-parity@70bbd57adbd7
Where: LocalFileStore.cs:137 and ProtectedPathGuard.cs:68
Observed: The report writer rejects a readable rule's parent reparse point even for a separate local destination.
Expected: Protect the files of the run under docs/contracts/saved-composition-rule-v3.md while allowing a distinct report.
Evidence: EnsureDoesNotAlias walks source ancestors. ReportSaveAllowsLinkedSourcesAndRejectsAliases exercises both paths.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local correction awaiting the reserved test slot.
