# BUG-20261210-rule-run-saved-rule-blocks-on-changed-file: A saved Customized Merge rule blocks on a changed file in the RuleRun stage, the GUI only warns

Status: open
Severity: P3
Found: 2026-12-10, Claude Sonnet 5.5 (PC-NFC), while fixing an independent review of review of #841, at feature/1.3.0/review-1210-fixes@db1a4792e
Where: `src/NvtFwCombiner.Application/RuleRun/RuleRunApplicationStages.Execution.cs:16-21`
Observed: The stage calls the selected-file check without `warnChanges`, so a changed or unreadable file blocks the saved rule. The GUI General Merge path only warns and still builds with the accepted bytes. The command line does not use this stage yet (`RunCliCommandHandler.cs:11`), so no user sees the difference today.
Expected: The command line and the GUI behave the same for a saved Customized Merge rule (owner 2026-12-09 13:18), and CHANGELOG 1.3.0 says Customized Merge does not refuse.
Evidence: Code reading of the stage and `CompositionExecutionExperience.cs:167-171`; review report r4 finding F1.
Owner: PC-NFC, feature/1.3.0/review-1210-fixes
Resolution: Not fixed in this branch. Fix when the command line is wired to this stage: pass `warnChanges: true` for General Merge rules and carry the warnings as advisory issues.
