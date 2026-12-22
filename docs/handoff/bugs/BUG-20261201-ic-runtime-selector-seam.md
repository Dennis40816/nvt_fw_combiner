# BUG-20261201-ic-runtime-selector-seam: Runtime classification invokes a selector outside its migration seam

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.cs
Observed: IsRuntimeDynamic adds an IcRuleSelector caller in the runtime facade, outside the closed admitted production set.
Expected: IcRuleCompilerStaysInsideItsMigrationSeam keeps selection inside the admitted compiler adapter.
Evidence: dy5-Architecture.txt: IcRuleCompilerStaysInsideItsMigrationSeam. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Move the unchanged classification method to Runtime.Compiler.cs, already admitted for selection; remove the unused facade import. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
