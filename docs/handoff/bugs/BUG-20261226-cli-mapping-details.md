# BUG-20261226-cli-mapping-details: Customized Merge drops issue details

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 16 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/MergeCliCommandHandler.ManualMappings.cs and MergeCliCommandHandler.Result.cs
Observed: Invalid mapping rows lose their identity and report requests hide execution details.
Expected: Keep the Application issues visible in both cases. See CLI parity finding 16.
Evidence: Static inspection at the base revision. InvalidSecondMappingPrintsTheAuthoringIssue and ExecutionIssuesRemainVisibleWithOrWithoutReport.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by InvalidSecondMappingPrintsTheAuthoringIssue.
