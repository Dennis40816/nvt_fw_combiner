# BUG-20261226-cli-footer-warning: The CLI omits the unverified footer warning

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 13 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/CliCompositionRunSupport.cs
Observed: A published unverified method is accepted silently.
Expected: Warn on the same unverified choice as VendorOptionsViewModel. See CLI parity finding 13.
Evidence: Static inspection at the base revision. StandardFooterWarnsForUnverifiedChoice.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by StandardFooterWarnsForUnverifiedChoice.
