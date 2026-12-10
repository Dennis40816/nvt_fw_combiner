# BUG-20261209-ovl951-wide-gate: PR-A broader verification gaps

Status: open; host review required before integration
Severity: P1 (required gates fail)
Found: 2026-12-09
Source: `7b81bb374` plus trunk `15561b0ba` and locally regenerated publication pins

The ovl951f review-preparation task updates identity pins and executes broader
gates. It does not authorize changing firmware behavior or weakening comparisons.
No product fix or expected-output change is included in this record.

## Evidence

Heavy queue runs `ovl951f-2`, `ovl951f-3`, and `ovl951f-4` build and test the same
product source. The later trunk merge contains only ADR-index documentation and
its checker. All 413 discovered `IcRuleRouteComparisonTests` test methods were
selected across the three runs; no entire expensive class was run at once.

| Run | Project | Passed | Failed | Skipped |
| --- | --- | ---: | ---: | ---: |
| ovl951f-2 | Bootstrap | 2711 | 67 | 4 |
| ovl951f-2 | ProfileContract (complete project) | 1436 | 29 | 0 |
| ovl951f-2 | UiSmoke | 211 | 1 | 0 |
| ovl951f-3 | Bootstrap | 3679 | 11 | 0 |
| ovl951f-4 | Bootstrap | 1651 | 91 | 0 |

Counts are per execution, not a deduplicated suite total. Full filters, failures,
and pin changes are retained in the local ovl951f handoff artifacts.

## Observed groups

- Route/declaration/inventory consumers still expect 94 routes and 116 selections
  rather than the authorized 90 routes and 110 selections. Several tests select
  retired Standard layouts, and the immutable V2 comparison fixtures retain
  capacity-specific length requirements. These need deliberate test-contract
  migration; replacing expected values indiscriminately would hide coverage gaps.
- `ReportReloadParityTests.G4StandardMergeBuildReportReloadMatchesV2Async`
  fails for NT51951 with `The source-envelope template has no unique published
  route.` All eight method cases pass on trunk `15561b0ba` in
  `ovl951f-6-base`; the candidate has seven passing cases and this one failure.
- `MetadataBatchFormalPublicHostsMatchV2Async`,
  `MetadataBatchNt51925PublicHostsMatchV2Async`, and
  `MetadataBatchAbPrimaryInvalidRefusalsMatchV2Async` have candidate failures.
  Their 87 cases all pass on the same trunk in `ovl951f-6-base`.
  One concrete difference is
  `Inspection.ArtifactClassification.Signals[0].Status`: `Satisfied` versus
  `NotSatisfied`, with `RequiredEndExclusive` 524288 versus 262144 and a failed
  half-open range `[262144, 524288)` in that input address space. The remaining
  payload/identity differences require examination of each retained failure.
- Full-image metadata consumers and unknown-integrity proof controls also fail
  on removed layouts or changed publication facts. No blanket allowance has
  been added. Original public Standard Golden complete-byte cases pass.

The refreshed snapshot and row-identity checks pass. That does not establish
behavioral parity for the failing groups above. The host must distinguish
intentional contract migration from implementation defects, retain negative
controls, and rerun the affected gates before integration.

## Classification on 2026-12-10 (PC-NFC, Claude Opus 5.5)

Source: `feature/1.3.0/nt51951-overlay-sm` after the trunk merge `7033d724d`.
Trunk proof: heavy-queue run `ovl951i-base1` on `db1a4792e` passes all 263
selected Bootstrap tests, so none of the failures below is pre-existing.

- Contract migration, `bab8c61f0`: route counts (90 published, 94 in the
  frozen V2 baseline), exact retired-route pins, overlay DP-length pins for
  naming and slot status, per-host resolution tokens, and the discovery
  member set without the retired routes.
- Contract migration: `0f6801dd7` (DP capacity) and `95d55292a` (map-bound
  LDC compile without an explicit map ID).
- Product defect, `1d49c9fec`: capacity-free Standard classification lost
  the declared container lengths. Regression test
  `CapacityFreeStandardClassificationKeepsDeclaredContainerLengthsAsync`.
- Product defect, `551de4736` (review item F1): the page badge read route
  evidence instead of execution evidence.
- Open, firmware-semantic decision needed:
  BUG-20261210-ovl951-ctrlram-memory-layout-map (4 failures) and
  BUG-20261210-ovl951-nt51950-bank-metadata (1 failure).
- Open, outside the .NET gate: BUG-20261210-ovl951-unused-source-identity.

Narrow run `ovl951i-7` (Bootstrap, 300 selected tests): 295 passed, 5 failed,
all 5 in the two open records above. Run `ovl951i-6`: ProfileContract 26/26,
UiSmoke 58/58.

## ovl951o verification on 2026-12-10

The five reproduced product failures are fixed by `02c5c7974` and `e9a2989f2`;
`ovl951o-five` passes 154 selected cases. On `91ff2bf5f`, `ovl951o-g3` passes
3721 Bootstrap cases and `ovl951o-g4` passes 1773. G2 passes Architecture
102, ProfileContract 50 and UiSmoke 212; Bootstrap has 2721 passed, 38 failed
and 4 skipped. It is not a full pass, and no trunk `39b8a9117` comparison was run.

The 38 failures are two retired NT51951 LDC inventory selectors, one exact
inventory test still expecting 132 rows, four provisional snapshot digest
pins, 30 reference-bank recipe fingerprint comparisons and the all-route byte
measurement's retired-route census. `LoadFrozenRoutes` reads the now-retired
active inventory rather than a separate immutable inventory, so its derived
retired set is empty. Recipe consumers compare the frozen g.0 capability pin
directly to the newly measured IC publication pin. Frozen V2 and g.0 files
were deliberately preserved. No comparison was skipped or relaxed. These
consumer migrations and snapshot pin regeneration remain with the host;
they are not firmware-byte parity failures or proven pre-existing failures.

## ovl951p update on 2026-12-10

Source: `feature/1.3.0/nt51951-overlay-sm` after trunk merge `a62c9c742`
(1.3.0 at `5290ccce3`).

- Fixed in `a440802ea`: the retired Standard set now comes from
  `retired-template-replacements` in `scripts/ic_files_routes.json`. The
  census counts four retired routes, and the optional-LDC evidence keeps
  only the retained NT51951 512k route.
- Fixed in `17e3a3f59`: BUG-20261210-ovl951o-retained-layout-size-inventory.
- Pins regenerated in `4c129aab4`: 65 dynamic route pins change and 25 stay.
  A fresh diagnostic verifies all 90 routes. The snapshot digest pins come
  from the measured output.

Still open, owner decision needed: the g.0 recipe pins. In
`EveryRouteOutputMatchesG0OrProductAsync`, 65 routes stop at the exact
check that the `docs/references/g0-output-baseline/recipes.json`
`capabilityFingerprint` equals the policy pin. The recipes still hold the
2026-12-09 pins. Earlier pin updates rebound these recipe pins with the
policy. This task keeps the g.0 baseline byte-identical, so no accepted
mechanism applies here. The recipe inputs and `baseline.json` captures are
not in question. No comparison is skipped or relaxed.

Still open, outside the gate filters:
`BuiltInCanonicalCapabilityPolicyTests.FormalSupportInventoryMatchesReviewedDecisions`
(Infrastructure) expects 94 policy routes. The policy publishes 90 after
the 2026-12-09 retirement. The G2, gate3 and gate4 filters do not select
this project, so earlier runs did not report it. It is not fixed here.

Still open, found by `verify.py --structure-only` on `a73aa13e4`:

- `testdata/golden/canonical/manifest.json` keeps four `routeEvidence`
  entries for the retired NT51950 512k/1024k and NT51951 256k/1024k
  Standard routes. The policy has no matching `evidenceId`, so
  `canonical_golden_validation.py` reports them as extra. The same entries
  and the same check exist on `b030533a6`, so this lane did not cause it.
  Removing Golden evidence needs the Golden owner; it is not changed here.
- The code-size policy reports `MergePresentationViewModel` 2100 against
  baseline 2095 and `ReplacePresentationViewModel` 2221 against 2217. The
  growth comes from earlier branch commits such as `551de4736`; this lane
  does not touch these files. A baseline raise needs owner approval in the
  pull request.
