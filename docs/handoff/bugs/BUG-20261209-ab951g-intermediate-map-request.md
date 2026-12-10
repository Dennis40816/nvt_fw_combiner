# BUG-20261209-ab951g-intermediate-map-request: Receipt verification requested an unavailable map option

Status: fixed
Severity: P2
Found: 2026-12-09, Codex primary runtime, while continuing PR-B at feature/1.3.0/nt51951-overlay-ab@405f6a7e9
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.AbNativeReports.cs
Observed: The non-Desay NT51950 cascade Normal Build receipt check requests an explicit map while the route has no map-selection prerequisite, receiving capability.route.unavailable. Its primary bytes, mutation replay, operations, command audit, intermediate byte comparison and receipt/file hashes have already passed.
Expected: Use the route's existing capacity/topology selection, without requesting an unoffered explicit-map option.
Evidence: ab951g-5; IcBuiltInFirmwareSource.Runtime.MapCompilation.cs rejects an explicit map when ReadDynamicMapPrerequisite returns null.
Owner: Codex primary runtime, feature/1.3.0/nt51951-overlay-ab
Resolution: Pass null for explicitMapId and retain the capacity, captured TP inputs, topology and intermediate length assertion. Verified in ab951h-pin1: NT51950 cascade/count=3/Common/Normal Build passes, including delivered intermediate bytes and receipt hashes. Build exit 0; Bootstrap exit 1 only for 11 separate Desay cases.
