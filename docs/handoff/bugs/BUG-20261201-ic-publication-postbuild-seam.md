# BUG-20261201-ic-publication-postbuild-seam: Publication resolves compatibility postbuild profiles outside the tool adapter

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Publication.cs
Observed: ReadDynamicPostbuild introduces a BuiltInPostbuildProfileCatalog caller outside its closed production caller set.
Expected: The existing Tools partial owns compatibility postbuild loading and selector translation.
Evidence: dy5-Architecture.txt: RemainingCompatibilityAuthoritiesHaveClosedProductionCallerSets. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Move the unchanged method and required import into Tools.cs; do not expand caller allowlists. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
