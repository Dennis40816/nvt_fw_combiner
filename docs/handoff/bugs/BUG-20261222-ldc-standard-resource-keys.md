# BUG-20261222-ldc-standard-resource-keys: Standard LDC resource keys differ by language

Status: fixed
Severity: P2
Found: 2026-12-22, primary Codex, feature/1.3.0/n109-ldc-label@cca28c054e9cda1580f010ef1840ccc62a6db56f
Where: src/NvtFwCombiner.Presentation.Avalonia/Resources/ShellText.zh-Hant.resx
Observed: English defines ldc-primary-low/high; Traditional Chinese lacks both keys.
Expected: Both resource files supply identical keys; both windows read Ldc Primary in both languages.
Evidence: artifacts/ldcpin-completed-ui.out, 18/18 including resource parity and all Standard LDC cases.
Owner: primary Codex, feature/1.3.0/n109-ldc-label
Resolution: Local patch adds both missing entries; no resource lookup fallback or check changed.
