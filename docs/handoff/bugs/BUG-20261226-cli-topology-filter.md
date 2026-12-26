# BUG-20261226-cli-topology-filter: AB discovery rejects the displayed filter

Status: fixed
Severity: P3
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 20 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/CliApplication.Workflows.cs
Observed: The parser rejects --ab-topology even though discovery prints ab-topology.
Expected: Allow filtering on the published AB topology tokens. See CLI parity finding 20.
Evidence: Static inspection at the base revision. ListsAbTopologyChoicesAsync and UnknownAbTopologyNamesTheFilter.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by UnknownAbTopologyNamesTheFilter.
