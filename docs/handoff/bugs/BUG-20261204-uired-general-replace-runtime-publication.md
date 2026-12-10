# BUG-20261204-uired-general-replace-runtime-publication: IC General Replace cannot author the retained DP mapping

Status: open
Severity: P1
Found: 2026-12-04, Codex (runtime model identifier unavailable), during uired UI smoke reproduction, at feature/1.3.0/ic-uired@ad6e72ff51c9778503b16754a146170042a731da
Where: src/NvtFwCombiner.Infrastructure/Composition/BuiltInGeneralAuthoringPlanner.GeneralReplace.Readiness.cs
Observed: NT51926 General Replace has empty coverage and cannot Build for a valid DP mapping. The planner compiles with the V2 registration and binds against an IC publication; the source validator rejects that combination.
Expected: Retain the V2 display and readiness behavior required by ReplaceCoverageUsesReadableInclusiveSegments and ReplaceSelectionModalTabTests.
Evidence: uired-pin1 reproduced all six original failures (35/41 passed). A trial routing compilation through the existing IC compiler still failed all four original General Replace cases in uired-pin2. The additional PublishedGeneralReplaceRoutesPreserveV2DisplayAndReadiness test passed V2 readiness and failed IC readiness. IcBuiltInFirmwareRouteCompilation.PublishedPlan.cs selects exact plan binding for General Replace; IcBuiltInFirmwareSource.Runtime.Authority.cs admits runtime reference authority only for CtrlRAM. The published NT51926 General Replace route has one fixed plan fingerprint and no dynamic-publication declaration.
Owner: unassigned
Resolution: Open. The incomplete production trial was removed. Complete General Replace runtime publication and compilation binding through the existing owners; preserve source validation and plan admission. Do not substitute an arbitrary compiled plan for the published fingerprint.
