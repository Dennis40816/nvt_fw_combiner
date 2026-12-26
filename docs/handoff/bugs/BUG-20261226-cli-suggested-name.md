# BUG-20261226-cli-suggested-name: Selecting the automatic name changes override reporting

Status: open
Severity: P2
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 8 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/CliCompositionRunSupport.cs
Observed: Any explicit output path sets the override flag. The window compares filenames.
Expected: Keeping the suggested filename should retain automatic naming. See CLI parity finding 8.
Evidence: Static inspection at the base revision. OutputDeliveryConfirmationModal.axaml.cs and CompiledOutputNameResolver.cs set different override inputs.
Owner: unassigned
Resolution: Deferred. Changing OutputNaming.IsExplicitOverride would change the JSON report contract for this command.
