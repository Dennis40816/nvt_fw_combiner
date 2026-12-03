# BUG-20261201-ic-general-capacity-refusal-code: General Replace capacity refusal differs from the canonical compiler

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Compilation.cs
Observed: WrongGeneralCapacityUsesV2RefusalCode pins map-capacity-unavailable although the independent V2 compiler returns map-selection-invalid.
Expected: GeneralReplaceV2Registration.Compile and its canonical bundle compilation define the comparison result for the same request.
Evidence: dy5-Bootstrap.txt: WrongGeneralCapacityUsesV2RefusalCode fails on the V2-side literal assertion. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Return map-selection-invalid in the IC adapter and update the stale literal; retain direct equality against the independently compiled V2 issue. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
