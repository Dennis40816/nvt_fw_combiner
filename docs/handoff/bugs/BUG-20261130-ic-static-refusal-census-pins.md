# BUG-20261130-ic-static-refusal-census-pins: Existing census assumes every IC runtime product is refused

Status: open (source contradiction; runtime execution pending)
Severity: P2
Found: 2026-11-30, Codex primary runtime, nfc-stfacts source inspection on feature/1.3.0/ic-swstat2@4f2dd029feb3727e021824629a41ecdb6bc3c2a5
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRouteDeclarationTests.cs
Observed: RuntimeProductsPinEveryRemainingRefusalWithoutClaimingParity pins 94 refusals, zero available products, 19 unknown-integrity refusals and 75 missing-fact refusals. DiagnosticIntegrityAllowanceCannotCountAsAnEqualRuntimeProduct also pins 94 refusals.
Expected: The static-facts task requires the ten genuinely static routes to publish complete products; four former candidates are explicitly dynamic. A census must retain all routes and their actual typed outcomes after complete-product parity passes.
Evidence: Source assertions in the two named tests and the unchanged full-product comparison in IcStaticRoutePublicationTests. No C# build or test was run; this record does not claim an observed runtime count or test failure.
Owner: host / IC integration owner
Resolution: Left unchanged because this lane may extend IcStaticRoutePublicationTests and must not alter existing expected test values. The host must execute the complete product tests, then reconcile the old census expectations with the admitted outcomes. Do not weaken refusal checks or substitute expected bytes.


## Current declaration inventory (2026-12-01)

Code inspection on nfc-stfix2 finds ten static products and 84 dynamic refusals:
74 MissingFact (62 CtrlRAM counterpart declarations, 11 Standard/AB dynamic
contracts, one General Replace input mode) and ten CompilationRejected from the
logical-family publication compiler. Those literal typed reasons are compared in
full; a refusal is never counted as parity. The dynamic lane owns subsequent
declaration completion and must reconcile these pins at its merged tree.
The supported unknown-integrity join inventory is six, all NT51950/NT51951
Standard routes. Former AB/Replace entries are removed by the already-declared
binding-scoped preserve contracts, not by sorting or by converting unknown to
none. Ordinal axis order remains deterministic. Host execution remains pending.
