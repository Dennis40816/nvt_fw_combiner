# BUG-20261130-standard-rule-integrity-contract-gap: Standard rule execution lacks an integrity contract

Status: open
Severity: P1 (blocks the requested Standard execution parity and production switch)
Found: 2026-11-30, Codex primary session, during the nfc-g2-run owner search at feature/1.3.0/g2-run@196a2abd672ed96ff9684cd8a5723d3ca0c501f7
Where: profiles/ic-files/parts/nt51926.facts.yaml:119 and the corresponding Standard header declarations in the other IC parts
Observed: the source explicitly declares header-crc as unknown and says Standard preserves existing integrity. The existing V2 route compiler can supply the Standard plan, and the comparison helper compares its operations without discharging this unknown-integrity declaration. The new run adapter refuses with rule.integrity.unknown rather than treating it as none. This is source evidence; no runtime build/test was executed in this lane.
Expected: the owner brief requires both fail-closed unknown integrity and complete Standard output parity, with no changes to IC files in this lane. An explicit owner-certified preservation contract must reconcile those requirements before the switch.
Evidence: IcRuleRouteComparisonTests.CompareSelection/CompileSelectedStandard, SavedRuleBinder.Steps unknown-integrity admission, and RuleRunStandardMergeRetainsUnknownIntegrityBlocker. The new Standard plan-fingerprint comparison is deliberately separate from execution admission.
Owner: unassigned; host / firmware owner
Resolution: pending owner contract and fixture-backed execution evidence. No IC/profile data or expected bytes were changed. The primary session requested an owner disposition and continued only independent work.
