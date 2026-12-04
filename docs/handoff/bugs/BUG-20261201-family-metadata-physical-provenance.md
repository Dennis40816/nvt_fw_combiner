# BUG-20261201-family-metadata-physical-provenance: Family metadata resolution drops physical provenance

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: src/NvtFwCombiner.Domain/Firmware/FirmwareFamilyResolutionDefinition.MetadataResolution.cs
Observed: Application EnvelopeMetadataRetainsActualSourceLength fails because the ordinary family resolver calls the artifact-only core, dropping MemberId, ModeId and map-capacity inputs.
Expected: Both resolver entry points retain the exact inputs required by IcPhysicalMapCompilationContext metadata admission.
Evidence: dy5-Application.txt: one failure; corresponding regression remains unchanged. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Reuse the input-aware core and share its successful-result wrapping with ResolvePhysicalMetadataStructure; no locator, bytes or extent checks change. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
