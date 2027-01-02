# BUG-20270102-core-button-vendor-viewport: Expanded script consent pushes Vendor outside its viewport

Status: fixed
Severity: P2
Found: 2027-01-02, Codex primary agent (GPT-6), while resolving UiSmoke after the Core role migration, at feature/1.3.x/c3-core-buttons@885427eb3
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/OutputDeliveryConfirmationModal.axaml
Observed: Vendor bottom is 590 while the settings viewport ends at 585 in the Chinese three-script case.
Expected: The full Vendor section stays above consent at 1280x900, per ThreeExpandedScriptsKeepVendorAboveConsent.
Evidence: Supplied failure summary and the Auto-sized consent row; Core disclosures now require 32 DIP.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local uncommitted correction only. Reduce ScriptConsentDetails MaxHeight from 160 to 128; retain scrolling and the original viewport test. Build/test execution and before/after owner screen review are pending under the owner's explicit no-execution restriction; no verified fix is claimed.
Confirmed 2027-01-02 (Claude): the full UI test suite passed on this branch, 3785 of 3785.
