# BUG-20261201-script-catalog-last-run-missing: catalog omits the last-run audit

Status: open
Severity: P2
Found: 2026-12-01, Codex (runtime model not exposed), while following up report-nfc-sarev.md at `feature/1.3.0/script-settings-impl@1cc6f9d3c2308ad25df65c17f9e1aefe2929adc8`.
Where: `src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptCatalog.cs:174`;
`src/NvtFwCombiner.Application/UserScripts/IUserScriptCatalog.cs:12`.
Observed: catalog snapshots always receive null for LastRun, including after script execution; there is no history source seam.
Expected: the catalog retains the existing typed warnings and skip/applicability audit under the catalog contract, using an owner-approved history source and lifecycle.
Evidence: `ReadUnderLockAsync` constructs the snapshot with a literal null; report-nfc-sarev.md finding P2 records the contract gap. Existing real-file coverage establishes only the pre-run null state, not post-run history.
Owner: unassigned; history source, ownership, retention and lifecycle require an owner decision.
Resolution: pending that decision. No history implementation or production activation is authorized by this follow-up. Subsequent verification must exercise a real run and retrieve its audit through the chosen source.
