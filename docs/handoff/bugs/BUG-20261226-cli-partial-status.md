# BUG-20261226-cli-partial-status: Partial AB delivery is headed Succeeded

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 15 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/CliApplication.Result.cs
Observed: The status uses the execution result even when an additional delivery failed.
Expected: Display the partial delivery state while retaining exit 1. See CLI parity finding 15.
Evidence: Static inspection at the base revision. AbMergeCliCommandTests.Delivery.cs read-only destination case.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by the read-only destination case in AbMergeCliCommandTests.Delivery.cs.
