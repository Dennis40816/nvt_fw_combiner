# N109 merged-trunk LDC completion, 2026-12-22

State: local uncommitted patch on feature/1.3.0/n109-ldc-label at
cca28c054e9cda1580f010ef1840ccc62a6db56f. No Git writes, push, GitHub writes,
downloads, SDK installs, testdata edits, firmware inspection or delegated work.
Implementation owner: primary Codex session. Integration is blocked by the
verification limitations below; this is not an integration-ready claim.

## Completed

- Recomputed all 95 policy route identities through the existing compiler-backed
  catalog bindings. Updated 72 route fingerprints, each in four policy fields;
  all policy decisions and source references remain identical.
- Rebound the four policy-source SHA pins, 72 recipe fingerprints, policy-row
  hashes, CtrlRAM expected capability identities, Saved Rule parent tree,
  complete catalog snapshot sections, seven G0 report snapshots and the NT51929
  compilation trace. Trace changes have dated comments. The existing formatter
  reports zero lock drift: the merged lock already matches the profile edits.
- Wrote the owner's flat old-to-new identity map to
  `ldc-fingerprints.json` (local run output): 84 distinct
  substitutions, including all 14 observed manifest identity mismatches.
- Added the two existing English resource keys to the Traditional Chinese resx.
  Both Standard windows read `Ldc Primary` in either language.
- Reused `OutputLayoutNodeViewModel`'s display-name selection. The bank-label
  fallback now applies only to LDC region nodes without declarations; declared
  LDC regions retain their canonical names, including when supplied by LDC BIN.
- Updated existing coverage and rendered-control expectations. The named failing
  `ReplaceSurfaceCompatibilityTests` method actually exercises Merge throughout.
  Its NT51951 DP suffix now has five segments instead of one; the writer remains
  DP BIN and the DP color and protected Customer Info color remain unchanged.

Semantic owners: Profiles own region declarations; Application's existing
`ProjectDeclaredChildren` owns display projection; `OutputLayoutNodeViewModel`
owns rendering the declared name. Disposition: reuse existing owners. No
execution, access, operations, write ranges or writable-area colors changed.
Owner-search evidence: `MemoryLayoutProjector.ClassifyContent`,
`UiCompositionRunner.ResolveCoverageFillRole`, `IcRuleCompiler.MappingAdmission`,
`ProjectInputAreas` and the existing CtrlRAM projection. No second semantic path,
helper, option, state or guard was added.

Minimality pass: src net nonblank **+6 relative to HEAD**, all six lines are the
two missing resx entries. The complete feature is **+14 relative to origin/1.3.0**.
The C# naming change replaces one existing pattern. Removed both temporary
capture test files and the temporary manifest diagnostic instrumentation.
No expected output bytes or output hashes changed. Independent JSON comparison
confirmed all seven G0 input/output/operation/admission fields remain identical
after excluding CompilationFingerprint, CapabilityFingerprint and ResolutionToken.

## Screen impact

- NT51951 AB Merge, 1024 KiB: Common 1/2 IC with or without LDC, and Desay 1/2 IC
  without LDC show `Ldc Primary [0x41000,0x5E000)` and
  `Ldc Backup [0xC0000,0xE1000)` in file/bank views. Supplied LDC children use these
  names instead of Bank A/B. DP-owned gaps inside those declarations also acquire
  the declared LDC names. Desay with LDC remains refused. No new nested names.
- NT51951 Standard Merge, 512/1024 KiB, 1/2 IC, with or without LDC: names
  `[0x41000,0x42000)` and `[0x43000,0x5E000)` as `Ldc Primary`. Without LDC,
  `[0x38000,capacity)` coverage is split at 0x41000, 0x42000, 0x43000 and 0x5E000;
  all five tail segments retain DP BIN ownership and its color. 256 KiB remains
  unsupported by the existing trunk contract.
- NT51950 Standard 256/512/1024 KiB and AB 512/1024 KiB: unchanged.
  Other IC screens: unchanged. CtrlRAM Replace for NT51950/NT51951, including
  single/cascade and full-flash/TP views: unchanged; retained LDC declarations
  do not enter its replacement-only display roots. No writable ranges, colors,
  operations or selections changed. No live desktop screenshots were captured.

## Verification and limitations

Every build/test held a heavy-slot lease and loaded user-level NFC_TEST_AREA_ROOT,
explicitly setting TEMP/TMP/TMPDIR to its existing temp child. Installed SDK
10.0.303 satisfies global.json latestPatch. Builds used Release --no-restore;
Core packages were already present locally. No package restore or download ran.

`artifacts/ldcpin-final.ps1` ran the eight specified project filters directly,
using the same heavy-slot tool. Its logs are `artifacts/ldcpin-final-*.out`:

| Project | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Domain | 1006 | 0 | 0 |
| Application | 2190 | 0 | 0 |
| Infrastructure | 1830 | 3 | 0 |
| Bootstrap | 3414 | 23 | 6 |
| ProfileContract | 1109 | 0 | 0 |
| UiSmoke | 3124 | 2 | 0 |
| Architecture | 584 | 0 | 0 |
| GoldenRegression | 22 | 0 | 0 |

That run preceded the final rendered-control expectation correction. Completed
patch logs `artifacts/ldcpin-completed-{build,ui,bootstrap,golden}.out` report
build 0 warnings/errors, UiSmoke 18/18, Bootstrap identity/report 9/9 and
GoldenRegression 22/22. These are scoped passes, not a fresh full-suite pass.
`python -B scripts/dup_ratchet.py --repo nfc --root .` passes at 194 tokens,
baseline 194. `git diff --check` passes. Formatter reported zero lock drift.

The prescribed `verify-any.ps1 -Key ldcpin ...` was **not run**, and its
`verify-ldcpin.out` was not produced by this session. Inspection established
that its structure step reads forbidden .agents/.codex files and SKILL.md.
The owner was asked whether the explicitly requested check processes may read
those paths; no answer was received. For the same reason, the requested full
`python -m pytest tests/scripts -q` and `python scripts/verify.py --structure-only`
remain unexecuted. No replacement structure pass is claimed. The existing
checks were not edited, skipped internally, or weakened to conceal this blocker.

Fourteen expected manifest failures are identity assertions in
`IcRuleGoldenExecutionTests.AssertCaseRoute`, before output comparison:

- `PackagedCertifiedCaseMatchesGoldenOrExactPinnedBlockerAsync`: cases
  `nt51951-fw200-cascade2-auto-prj-599-20260731`,
  `nt51926-fw200-cascade3-auto-prj-597-20260718`,
  `nt51950-fw200-single-auto-prj-676-20260717`,
  `nt51923-fw141-single-auto-prj-662-20260717`,
  `nt51926-fw200-single-auto-prj-597-20260718`,
  `nt51927-fw141-single-auto-prj-529-20260717`,
  `nt51923-fw141-cascade3-auto-prj-734-20260717`,
  `nt51926-fw141-single-auto-prj-747-20260717`,
  `nt51951-fw200-single-auto-prj-695-20260718`,
  `nt51926-fw141-cascade2-auto-prj-597-20260717`,
  `nt51932-fw200-cascade3-auto-prj-525-20260718`,
  `nt51929-fw200-single-auto-prj-594-20260717`.
- `PortableCertifiedCaseMatchesGoldenOrExactPinnedBlockerAsync`: cases
  `51950-dp-256k`, `51951-dp-512k`.

The full run also has three Infrastructure failures, nine other Bootstrap
failures and one remaining UiSmoke failure. Process startup/timeout/output-drain
errors are retained in their logs; cause and repeatability remain unverified.
The obsolete Bank A/B expectation accounts for the other UiSmoke failure and
passes after correction. Do not classify the remaining failures as manifest-only
or treat narrow passes as their resolution. No unrelated product fix was made.

## Left and next command

1. Resolve the pending check-process permission question without permitting
   manual inspection of forbidden paths. Then run the exact owner-specified
   verify-any command, pytest and structure-only with their required test area
   and heavy slot. Investigate the recorded non-manifest failures in their own
   authorized scope. Preserve failed-run evidence.
2. The owner can apply the 84 exported identity substitutions to the manifest
   in a separately authorized run; never change expected outputs or hashes.
3. Independent review, exact-source full verification and integration remain
   outstanding. This session intentionally performs no Git write.

Next command: `Get-Content docs/handoff/1.3.0/N109-ldc-ab-finish.md`.

## Mutable file inventory

- `docs/contracts/canonical-capability-policy-v1.json`
- `docs/references/g0-output-baseline/recipes.json`
- `scripts/package.ps1`
- `scripts/smoke-release.ps1`
- `src/NvtFwCombiner.Infrastructure/Capabilities/BuiltInCanonicalCapabilityPolicy.cs`
- `src/NvtFwCombiner.Presentation.Avalonia/Resources/ShellText.zh-Hant.resx`
- `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/OutputLayoutNodeViewModel.cs`
- `tests/NvtFwCombiner.Bootstrap.Tests/CanonicalCatalogSnapshotDigestTests.IcSource.cs`
- `tests/NvtFwCombiner.Bootstrap.Tests/Combiner114IdentityPins.cs`
- `tests/NvtFwCombiner.Bootstrap.Tests/CtrlRamDirectTpGoldenExecutionTests.cs`
- `tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/RunReportJsonG0.json`
- `tests/NvtFwCombiner.Bootstrap.Tests/SavedRuleCliCommandTests.ParentIdentity.cs`
- `tests/NvtFwCombiner.GoldenRegression.Tests/StandardMergeWorkbenchGoldenTests.cs`
- `tests/NvtFwCombiner.UiSmoke.Tests/AbMemoryLayoutControlTests.cs`
- `tests/NvtFwCombiner.UiSmoke.Tests/ShellViewModelDpPerspectiveTests.cs`
- `tests/scripts/test_ic_build_receipt.py`
- `tests/scripts/test_release_package_policy.py`

This handover and four dated bug records are additional repository text changes.
