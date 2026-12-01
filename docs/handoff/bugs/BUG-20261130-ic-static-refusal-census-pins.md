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

## Publication merge observation (2026-12-01)

At HEAD 85ab63b90936351220f229c1bccbae49d924b3a9 merged with
7377bfe227a6b644fe357be6f684999ae655313b, source inspection derives 83 available
routes and 11 MissingFact refusals, with zero CompilationRejected and zero
UnknownIntegrity issues. The 73 dynamic declarations remove 62 CtrlRAM and one
General Replace missing-fact refusal plus ten General Merge compilation refusals
from the static lane's census. IcRouteDeclarationTests reconciles both sides and
keeps complete typed-refusal comparisons; host execution must prove the pins.
IcRuntimeSourceTests still pins 10 available / 84 refused and expects every
dynamic route to refuse. IcRuntimePhysicalContextTests still pins 94 dynamic-entry
refusals. Those unconflicted expectations remain with the host; changing their
expected values is outside the nfc-icmerge brief. The existing AB metadata gap
record also remains open; publication counts do not prove composition parity.

## Executed host evidence (2026-12-01, nfc-dyfix)

The dy5-Bootstrap.txt results on merged head
2227d252ad55b80663bc56734626c171e6bbfdbb invalidate the source-derived 83/11
claim above as executable evidence. The local patch updates only two General
Merge stage assertions to the explicit logical publication contract; their
map-only compilation refusal is retained. Old census/parity assertions remain
unchanged pending complete-product evidence. A further classification conflict
is explicit: CanonicalDynamicRouteInventory classifies three Perfect AB routes
as dynamic via their V2 registration, while the IC single-selection profiles
declare source-envelope-scope none and static tests count them as static. The
integration owner must settle that declaration contract before changing either
census. No arbitrary replacement counts are admitted by this audit.

## nfc-intfix audit at 253264bfd (2026-12-01)

The host rerun records three Assert.IsType failures in census helpers, plus the
three Perfect AB classification differences. RuntimeSource still requires ten
static products and 84 dynamic refusals; RuntimePhysicalContext requires 94
dynamic-entry refusals. RouteDeclaration instead assumes 83/11 while its helper
requires all CtrlRAM/General routes to be available. These contracts already
conflict in a450b0195. They cannot all be restored by a product correction without
inventing refusals or changing expected values. No census assertion was changed.
The AB classifier also equals that parent; V2 registrations explicitly retain
input-selection groups while IC single-selection classification ignores them.
The owner must settle this role/classification contract before reconciling pins.
Metadata-role failures remain a separate prerequisite; see
[BUG-20261201-ic-int-read-view-roles](BUG-20261201-ic-int-read-view-roles.md).
