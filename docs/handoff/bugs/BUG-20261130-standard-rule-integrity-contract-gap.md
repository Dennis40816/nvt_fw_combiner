# BUG-20261130-standard-rule-integrity-contract-gap: Standard and CtrlRAM Replace execution lack an integrity contract

Status: fixed
Severity: P1 (blocks Standard and CtrlRAM Replace execution parity and production switch)
Found: 2026-11-30, Codex primary session, during the nfc-g2-run owner search at feature/1.3.0/g2-run@196a2abd672ed96ff9684cd8a5723d3ca0c501f7
Where: profiles/ic-files/parts/nt51926.facts.yaml:119 and the corresponding header declarations and layout integrity references in the other IC files
Observed: the source explicitly declares header-crc as unknown and says Standard preserves existing integrity. The existing V2 route compiler can supply the Standard plan, and the comparison helper compares its operations without discharging this unknown-integrity declaration. The new run adapter refuses with rule.integrity.unknown rather than treating it as none. This is source evidence; no runtime build/test was executed in this lane.
Expected: the owner brief requires fail-closed unknown integrity and complete output parity, with no changes to IC files in this lane. An explicit owner-certified contract must reconcile those requirements for Standard and CtrlRAM Replace before the switch.
Evidence: IcRuleRouteComparisonTests.CompareSelection/CompileSelectedStandard, SavedRuleBinder.Steps unknown-integrity admission, and RuleRunStandardMergeRetainsUnknownIntegrityBlocker. The new Standard plan-fingerprint comparison is deliberately separate from execution admission.
Owner: unassigned; host / firmware owner
Resolution: Obsolete: the RuleRun executor and its `UnknownIntegrityBlocker` were removed in #958. Most IC rules now declare header preservation, and the formal route closure builds the Standard and CtrlRAM routes. Raw layouts still record `header-crc` as `unknown`, admitted on purpose by the ADR 0087 plan-equality exception (`IcPublishedPlanIntegrityTests`). The review of this closure counted three supported CtrlRAM cascade routes (NT51919 and NT51929 FW1.x, NT51932 FW2.00) that still declare no preservation and run only through that exception; the remaining work is BUG-20270102-ctrlram-cascade-integrity-exception. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: pending owner contract and fixture-backed execution evidence. No IC/profile data or expected bytes were changed. The primary session requested an owner disposition and continued only independent work.

## 2026-11-30 scope correction from nfc-g2-run2

The original record incorrectly limited the blocker to Standard. CtrlRAM Replace
layouts also retain `header-crc` references even when their executable plan has a
separate Combiner integrity step. That step does not discharge an unknown layout
declaration. Application retains the identical fail-closed decision in
`RuleRunApplicationStages.UnknownIntegrityBlocker`. The three dependent CtrlRAM
tests retain their existing expected outcomes; their known integrity blocker is
not an architecture-fix pass.

Recounted from `982a98ec7b8a7b285fa4c80852c6b956de347859`, with no IC edits:

```powershell
rg -n --no-ignore 'integrity-refs:.*header-crc' profiles/ic-files/ic
```

| IC file under `profiles/ic-files/ic/` | Matching lines |
| --- | ---: |
| `nt51917.yaml` | 11 |
| `nt51923.yaml` | 7 |
| `nt51925.yaml` | 14 |
| `nt51926.yaml` | 17 |
| `nt51927.yaml` | 11 |
| `nt51928.yaml` | 11 |
| `nt51929.yaml` | 60 |
| `nt51950.yaml` | 17 |
| `nt51951.yaml` | 15 |
| **Total: 9 files** | **163** |

The dispatch brief states 164. A second source count over complete bracketed
`integrity-refs` lists, including possible multiline lists, also finds 163 and no
multiline match. Record the checkout evidence rather than inventing the extra
line. These are declaration-reference counts, not a count of certified routes or
successful Golden executions. No firmware or expected values were changed.

## 2026-11-30 transitional disposition

A built-in rule with an accepted host plan may run while `header-crc` stays `unknown`.
The plan fingerprint must equal the fingerprint of the accepted plan. Support admission
does not change. Saved rules and plans without an accepted host plan stay blocked.
The owner approves the end state at the switch: the IC files declare that the rule
preserves the original value, as an R3 data change. That change deletes the exception
in `RuleRunApplicationStages.UnknownIntegrityBlocker`.
Tests: `RuleRunRejectsAdmissionForDifferentPlan` (one byte less, and the same length one
byte later), `RuleRunSavedRuleKeepsUnknownIntegrityBlockerWithHostPlan` and
`RuleRunStandardMergeRetainsUnknownIntegrityBlocker`.

## 2026-11-30 nfc-swig local declaration checkpoint

The local patch adds `kind: preserve` only on an exact rule/layout/plan binding,
with named immutable sources, processor stage IDs and the unchanged header
locations. It computes no CRC and asserts no observed or verified CRC value.
The raw layout stays unknown, so saved rules cannot inherit the built-in proof.
`IcCatalogPolicyProjection` still rejects supported unknown-integrity routes.

The checker compares V2 copy/clone operations, `regionAccessRules`, stage
`integrityDisposition: recalculate-and-write`, execution and exact write ranges.
56 selection bindings cover 54 of the 94 published routes. 40 routes remain
unknown; 19 of those have a supported policy (previously 63). The remaining
routes still require their missing proof. No regions, ranges, access/support facts, built-in profiles,
firmware bytes or expected bytes change.

The transitional `UnknownIntegrityBlocker` exception remains necessary and is
unchanged. The local test process has no user-level `NFC_TEST_AREA_ROOT`, so
Python tests/checkers and receipt verification await host setup. The formatter
ran successfully. C# compilation/tests are explicitly host-owned for this lane.
This checkpoint is not a fixed bug, a Golden pass or switch approval. Host
review, combined-lane tests, accepted firmware evidence and firmware-owner R3
approval remain outstanding.
