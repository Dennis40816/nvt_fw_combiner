# BUG-20261203-vendor-host-signature-test: Startup test pins the previous host constructor

Status: fixed
Severity: P3
Found: 2026-12-03, Codex primary, while fixing the vendor review findings on feature/1.3.0/ui-vendor
Where: tests/NvtFwCombiner.UiSmoke.Tests/XamlControlStyleContractTests.Startup.cs
Observed: CatalogWarmupUsesAccessibleRetryableForegroundLoadingSurface expects 11 parameters and no vendor session.
Expected: Follow the new 12-parameter host signature, retaining the dependency-type assertions.
Evidence: Host run test-vendor-1 lists the constructor ending in IIcFileStateSession and IVendorOptionsSession.
Owner: Codex and Claude Code, feature/1.3.0/ui-vendor
Resolution: The test follows the new host constructor; host run test-vendor-3 (Architecture 502 and UiSmoke 498 pass).
