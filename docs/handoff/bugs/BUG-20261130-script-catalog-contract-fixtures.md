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

## 2026-12-01 real-suite correction at 45ffe1f26 (local, host verification pending)

The host observed exactly those ten failures: eight storage rows, the void approval persistence assertion and the historical warning assertion. This lane changes test provisioning and scope only; no production adapter or port changes.

Owner search / disposition:

- `UserScriptCatalogContractTests`, `FakeUserScriptCatalogContractTests`, `RealUserScriptCatalogContractTests` and `RealScriptCatalogContractFixture`: `extend-owner`. Preserve the original eight-row storage theory and historical-warning test verbatim in a fake-only partial. Keep the shared malformed-hash/persistence test unchanged.
- `ScriptCatalogFixture`, `TempWorkspace`, `UserScriptLibrary`, `UserScriptApprovalStore`, `UserScriptUserFolder` and `UserScriptCatalogSeams`: `reuse`. Real tests use actual files and the existing readers, lock, revision reservation and atomic writers. No new fault seam is needed. Injecting unrelated failures through the usage reader is removed.
- A second rule-library scanner, approval validator or run-history implementation: `reject-duplicate`. This task supplies no production registration or history policy.

The port scopes exclude a blanket cross-owner fault contract:

- `IUserScriptLibrary.ImportAsync`: "Copies a bounded regular .py or .ps1 source; never replaces an existing version." `InvalidName`, `NameCaseConflict`, `NotFound` and `HashMismatch` are exercised with reserved/case-alias names, absent sources/versions and tampered stored bytes. `IUserScriptApprovalRepository.SetApprovalAsync` instead "Explicitly adds or removes one exact-hash approval under an interprocess lock." It takes no source name or version. Requiring those four library faults from a valid independent approval write is a fake-only assumption, not a missing approval policy.
- ADR 0086, "Versioned library and approval format": "An absent file means no approvals" and "a corrupt file is preserved and cannot be silently replaced by an approval write." Real approval corruption must produce `InvalidApprovalDocument` in the approval store and whole-catalog operations. It cannot imply that an independent source import has failed. The real regression checks read/write/boolean/void approval results, all three catalog operations, retained corrupt bytes and an unaffected library read.
- `IUserScriptCatalog`: "Import and approval failures retain their existing types." Real `UnsafePath` and `TooLarge` inputs are injected separately into source and approval files. Real `Unavailable` comes from malformed `script-revision.json`, which both mutation owners read before promotion and the catalog reads before returning a snapshot. The three real rows retain every original storage assertion. The shared void persistence assertion now reaches the actual approval writer through that revision failure.

Remaining product gap / owner decision: `UserScriptCatalogSnapshot` says "LastRun is absent before a run and retains existing typed warnings and skip/applicability audit." `RuleRunScriptAudit` / sequence audit own per-run evidence; the catalog currently returns null and has no run-history read seam or persistence/query owner. The unchanged fake historical-warning test remains fake-only. A separate real test proves exact run-local skips, unchanged globals/usage/approvals/revision and null history before any run. Historical projection after a real run remains unverified, not passed. The owner must select the history owner, session versus persistent lifetime, success/failure/cancellation inclusion and which run to display. The previously recorded exact-identity rule-library binding gap also remains outside this correction.

Resolution: Local test/fixture correction prepared; no dotnet execution or independent review in this lane. Host compilation, analyzers and affected suites must pass before integration. This bug stays open for the historical-audit owner decision. See report-nfc-sareal.md for the ten dispositions and host commands.
