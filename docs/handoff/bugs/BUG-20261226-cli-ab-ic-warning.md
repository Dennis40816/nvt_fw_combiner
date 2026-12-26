# BUG-20261226-cli-ab-ic-warning: AB inputs lack the IC mismatch advisory

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 14 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/AbMergeCliCommandHandler.cs
Observed: A supported unrelated filename marker does not prompt a CLI warning.
Expected: Apply the window advisory without changing the selected IC. See CLI parity finding 14.
Evidence: Static inspection at the base revision. AbFilenameIcHintIsAdvisory.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by AbFilenameIcHintIsAdvisory.
