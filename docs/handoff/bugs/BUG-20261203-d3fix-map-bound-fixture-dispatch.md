# BUG-20261203-d3fix-map-bound-fixture-dispatch: Standard comparison cases use the AB compiler fixture

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-03, primary Codex, during d3fix at feature/1.3.0/ic-d3fix@17535b098
Where: IcRuleRouteComparisonTests.OptionalInputs.cs:131
Observed: MapBoundCompilationCase unconditionally calls CompileSelectedAb for Standard Merge routes. NT51925/28 have no AB registration; NT51950 has multiple AB registrations; NT51951 receives Standard slot IDs in an AB compiler.
Expected: Reuse CompileSelectedStandard for Standard Merge, retaining CompileSelectedAb for AB Merge.
Evidence: Six distinct truncated log signatures, ten failure records; the fixture dispatch and registry selection establish the causes.
Owner: d3fix
Resolution: Reuse the existing workflow-specific fixture owners. Complete-composition assertions remain unchanged; source/policy capability identity remains an independent blocker. Host verification pending.
