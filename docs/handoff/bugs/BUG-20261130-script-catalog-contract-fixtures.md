# BUG-20261130-script-catalog-contract-fixtures: Reusable catalog tests contain fake-specific assumptions

Status: open
Severity: P2
Found: 2026-11-30, primary Codex runtime, while implementing lane nfc-scrimpl on feature/1.3.0/script-settings-impl.
Where: tests/NvtFwCombiner.Application.Tests/UiPorts/UserScriptCatalogContractTests.cs and UserScriptCatalogContractTests.Settings.cs.
Observed: The contract imports imported.ps1 from import.py, requires a seeded historical execution audit, injects arbitrary store failures through Create, and requires a 1.5-second timeout round trip. The real library requires a matching source extension; this lane explicitly requires a whole-second globals document and allows InvalidTimeout for fractional seconds.
Expected: The reusable real-adapter contract must distinguish fixture provisioning from product behavior and permit the owner's explicit fractional-timeout refusal. Existing expectations must not be silently changed by this lane.
Evidence: Source inspection of ImportedSourceIsListedVerifiedAndUnapproved, SkipSelectionDoesNotPersistOrRewriteLastRun, StorageFailureCannotGrantApproval and TimeoutWithinHostBoundsRoundTrips; no test execution is claimed.
Owner: host / catalog contract owner.
Resolution: The lane adds equivalent filesystem-backed behavior cases and explicit fractional refusal without changing the existing contract or expected values. Literal shared-suite execution remains blocked on a host-approved fixture seam or contract adjustment.
