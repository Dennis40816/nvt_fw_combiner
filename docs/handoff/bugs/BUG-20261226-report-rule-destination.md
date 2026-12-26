# BUG-20261226-report-rule-destination: A local report save can replace the input rule

Status: fixing
Severity: P1
Found: 2026-12-26, Codex (GPT-6), checking the supplied finding at feature/1.3.x/script-report-parity@f61a09b32651
Where: ReportModal.axaml.cs and LocalFileStore.cs
Observed: The local writer replaces the selected rule path without checking run inputs.
Expected: Local report saves preserve the rule, bound inputs and committed files. See docs/contracts/saved-composition-rule-v3.md.
Evidence: Static comparison of the paths above. Regression coverage in ReportSavePreservesTheFilesOfTheOriginalBuild and RunProtectsRuleFromOutputAndReport.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local patch awaiting the reserved test slot.
