# BUG-20261201-script-catalog-inherited-failures: Catalog changes inherited cancellation and hash admission

Status: fixing
Severity: P2
Found: 2026-12-01, primary Codex runtime, while closing script settings gaps at feature/1.3.0/script-settings-impl@a73094380.
Where: src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptCatalog.cs inherited library and approval methods.
Observed: The catalog catches cancellation and converts it to Unavailable; approval methods also replace the existing owner's malformed-hash exception with InvalidApprovalDocument. The underlying library and approval store reject cancellation and malformed caller hashes through exceptions.
Expected: IUserScriptCatalog says "Import and approval failures retain their existing types". InheritedMembersThrowOnCancellation and ApprovalPortsThrowOnMalformedHashAndUnpersistedConsent retain the existing owner's behavior.
Evidence: Source comparison against UserScriptLibrary and UserScriptApprovalStore; no C# execution is claimed.
Owner: script settings adapter lane; host reviews and verifies.
Resolution: Local patch delegates these four methods directly to their existing owners. The same unmodified assertions are now linked into the real-adapter suite. Build, analyzer and behavioral confirmation remain pending; unrelated blanket fault-injection expectations remain open under BUG-20261130-script-catalog-contract-fixtures.
