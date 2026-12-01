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

## 2026-12-01 source assessment at a73094380

The current shared tests already reject 1.5 seconds and use a matching PowerShell source extension. Those two historical conflicts no longer describe this HEAD.

The nfc-sagap patch adds IUserScriptCatalogContractFixture and links the exact same contract source into the real Infrastructure test suite. Every assertion remains unchanged; no test is skipped. The real fixture provisions actual synthetic files and uses the existing usage-reader seam for dependency failure injection. It does not wrap successful import/approval calls in an artificial refusal, and it does not manufacture a previous run.

Still open: StorageFailureCannotGrantApproval assumes one injected failure applies to every independent storage operation (all eight failure rows); ApprovalPortsThrowOnMalformedHashAndUnpersistedConsent assumes the same blanket failure reaches approval persistence; SkipSelectionDoesNotPersistOrRewriteLastRun unconditionally requires seeded historical audit. These are source-predicted failures, not executed results. The owner must decide the per-operation failure fixtures and the history source before the entire real contract can pass. See report-nfc-sagap.md for contract quotations and handoff commands. Cancellation and malformed hash delegation are tracked separately by BUG-20261201-script-catalog-inherited-failures.
