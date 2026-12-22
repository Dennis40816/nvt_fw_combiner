# BUG-20261222-ldc-declared-name-bank-override: Bank fallback overrides declared LDC names

Status: fixed
Severity: P2
Found: 2026-12-22, primary Codex, feature/1.3.0/n109-ldc-label@cca28c054e9cda1580f010ef1840ccc62a6db56f
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/OutputLayoutNodeViewModel.cs
Observed: Common AB Merge with an LDC BIN displays Bank A/B for declared Ldc Primary/Backup children.
Expected: The authorized NT51951 LDC declarations retain their names regardless of the selected input writer.
Evidence: artifacts/ldcpin-stage3-ui.out reproduces both Common LDC cases; artifacts/ldcpin-completed-ui.out passes all 18 scoped cases including the rendered control.
Owner: primary Codex, feature/1.3.0/n109-ldc-label
Resolution: Reuse region naming for declared nodes; retain the existing bank fallback for undeclared nodes. Update the existing rendered-control expectation, including DP-supplied gaps within LDC declarations.
