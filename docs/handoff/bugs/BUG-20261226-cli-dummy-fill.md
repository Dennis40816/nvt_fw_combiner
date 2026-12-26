# BUG-20261226-cli-dummy-fill: Dummy acknowledgement always names the default fill

Status: fixed
Severity: P1
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 5 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/AbMergeCliCommandHandler.Dummy.cs
Observed: The acknowledgement says 0xFF even after an override.
Expected: Use the session fill for the acknowledgement. See CLI parity finding 5.
Evidence: Static inspection at the base revision. DummyAcknowledgementNamesEffectiveFill and DummyBuildUsesSessionFillOutsideTpRanges.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by DummyAcknowledgementNamesEffectiveFill.
