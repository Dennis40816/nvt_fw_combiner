# BUG-20261221-n118-blank-schema: Blank initializer schema still requires fill

Status: fixed
Severity: P2
Found: 2026-12-21, Codex, continuing N-118 on
feature/1.3.0/n118-fill-default@b0509f8f64baa94063954ee1dea2fe592246a0e0
Where: profiles/ic-files/schema/rule.schema.json, $defs.initial
Observed: build_receipt.py rejected the ordinary AB rule initializer at line 77
with "expected one unambiguous oneOf schema branch" after explicit default fill
was removed by the N-118 patch.
Expected: Omitted blank fill inherits the Domain default, as implemented by
IcRuleBinder.Initial and required by the pending N-118 SPEC change.
Evidence: The build receipt diagnostic reproduced the schema rejection; after
removing fill from required, it reaches only five stale IC lock hash failures.
Owner: Codex, feature/1.3.0/n118-fill-default
Resolution: Fixed in the uncommitted patch. The supplied queued helper reports
zero warnings and two receipt errors caused by frozen IC lock pins. No tests
executed; complete verification remains blocked by those pins.
