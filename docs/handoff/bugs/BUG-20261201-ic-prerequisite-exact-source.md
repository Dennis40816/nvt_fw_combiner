# BUG-20261201-ic-prerequisite-exact-source: Map prerequisite scans unrelated family revisions

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.MapCompilation.cs
Observed: Seven map prerequisite comparisons refuse Dynamic.MapSelection.ExactFamily because member/mode search includes unrelated family revisions/providers.
Expected: Published profile MetadataPlan.Source owns the exact family/version/content-hash tuple.
Evidence: dy5-Bootstrap.txt: seven MapCapacitiesAndPrerequisiteMatchV2 failures; declaration inventory confirms exact source tuples. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Filter projected families by declared source tuples before the existing applicability, uniqueness and capacity checks. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
