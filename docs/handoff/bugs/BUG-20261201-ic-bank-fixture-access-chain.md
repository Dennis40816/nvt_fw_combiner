# BUG-20261201-ic-bank-fixture-access-chain: Bank capacity fixture fails at an unrelated access-chain guard

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: tests/NvtFwCombiner.Application.Tests/Capabilities/IcBankContextRefusalTests.cs
Observed: The local-capacity case changes the geometry root but retains access chains referencing the old root, throwing before the asserted bank constructor.
Expected: The setup reaches IcReferenceBankCompilationContext local-capacity validation while V2CompiledCompositionDetails keeps exact canonical chain identity.
Evidence: dy5-Application.txt: IcBankConstructorRefusesInvalidParents(local-capacity). Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Rebuild the synthetic access chains from the changed canonical geometry; preserve the invalid capacity and original view ranges. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
