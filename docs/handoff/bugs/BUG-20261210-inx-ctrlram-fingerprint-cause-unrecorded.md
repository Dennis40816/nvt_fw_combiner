# BUG-20261210-inx-ctrlram-fingerprint-cause-unrecorded: The INX branch changes every CtrlRAM Replace capability fingerprint without a recorded cause

Status: fixed
Severity: P2
Found: 2026-12-10, independent review (Claude Opus, finding P2.3) of `feature/1.3.0/inx-footer-exec@36482bb8c`; cause traced by Claude Code (Claude Opus 5.5) at `feature/1.3.0/inx-footer-exec@abfe95e9e`
Where: `docs/contracts/canonical-capability-policy-v1.json` and the pins that hash it
Observed: 62 of the 94 policy routes change `capabilityFingerprint`. All 62 are CtrlRAM Replace routes. The 15 Standard Merge, 11 General and 6 AB routes keep their fingerprints. The branch recorded no cause and named no release-owner role.
Expected: every release identity pin change names its cause and its approving role, per root `AGENTS.md` (Risk-adaptive gates, R3).
Evidence: the cause chain, file by file:

1. `profiles/ic-files/catalog/vendor-options.yaml` is a new locked IC source. `profiles/ic-files/ic-files.lock.yaml` gains its entry. The lock has 76 entries instead of 75.
2. `eng/ic-tree/build_receipt.py` computes the receipt `TreeDigest` as H3 over the union of all locked sources, through `scripts/ic_files.py` (`ic_unit_sha256`). The new entry changes `TreeDigest` from `0b1e0b3f00766db52ac64357ee1b98d9ee60e213e632baa311e7b8310c0ed4c3` to `27cc92431a12fd71bc36a20c8a185fa07daa10dc553930125691e0b6dc5bdd84`. Removing only that entry from the new lock gives the old digest again. The other 75 entries are identical, and every per-IC unit hash (`UnitH3`) is unchanged. The changed `profiles/ic-files/schema/routes.schema.json` is not a locked source, so it does not enter `TreeDigest`.
3. `src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.Dynamic.cs` (`PublishDynamicContract`) binds the tree only for CtrlRAM Replace. It calls `CanonicalCapabilityCompilationContract.WithRuntimeSourceTree`, which adds the binding `runtime-source-tree:<TreeDigest>` (`src/NvtFwCombiner.Application/Capabilities/CanonicalCapabilityCompilationContract.RuntimeTree.cs`). `CapabilityDefinitionFingerprint.Compute` hashes the semantic bindings, so every CtrlRAM Replace fingerprint changes. Other workflows do not bind the tree digest.
4. The new fingerprints flow into these pins:
   - `docs/contracts/canonical-capability-policy-v1.json`: 62 routes, each in its route, authoring, publication and evidence records.
   - The policy file SHA-256 (`85c57c6a…` to `d8b2449f…`) in `src/NvtFwCombiner.Infrastructure/Capabilities/BuiltInCanonicalCapabilityPolicy.cs`, `scripts/package.ps1` and `scripts/smoke-release.ps1`.
   - `testdata/golden/canonical/manifest.json`: `sourceCapabilityFingerprint` values of the CtrlRAM cases.
   - `docs/references/g0-output-baseline/recipes.json`.
   - Test pins: `tests/NvtFwCombiner.Bootstrap.Tests/Combiner114IdentityPins.cs`, `tests/NvtFwCombiner.Bootstrap.Tests/CtrlRamDirectTpGoldenExecutionTests.cs` and the CtrlRAM tests in Bootstrap and UiSmoke.

The check recomputed both digests from the lock files at `db1a4792e` and `36482bb8c` with the repository's own `ic_unit_sha256` and loader semantic version `1`.
Owner: Claude Code (Claude Opus 5.5), feature/1.3.0/inx-footer-exec
Resolution: cause recorded. No pin changed, because the attribution shows no pin is wrong: one new locked source explains every changed value. Any later change to the locked IC sources changes these pins again. The release owner must approve these identity pin changes, by name, in the R3 last-push approval.
