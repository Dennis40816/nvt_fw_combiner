# BUG-20261203-vendor-shared-spacing: New vendor XAML bypasses spacing tokens

Status: fixed
Severity: P3
Found: 2026-12-03, Codex primary, while fixing the vendor review findings on feature/1.3.0/ui-vendor
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/VendorOptionsSection.axaml
Observed: CommonLayoutSpacingAndTypographyUseSharedScaleTokens rejects raw Spacing and ColumnSpacing.
Expected: Reuse NfcSpace8 and NfcSpace12 without changing geometry.
Evidence: Host run test-vendor-1 and XamlControlStyleContractTests.ThemeTokens.
Owner: Codex and Claude Code, feature/1.3.0/ui-vendor
Resolution: The new XAML uses the shared spacing tokens; host run test-vendor-3 (Architecture 502 and UiSmoke 498 pass).
