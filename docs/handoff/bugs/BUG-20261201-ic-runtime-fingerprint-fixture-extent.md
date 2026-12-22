# BUG-20261201-ic-runtime-fingerprint-fixture-extent: Runtime fingerprint fixture captures the wrong artifact extent

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: tests/NvtFwCombiner.Domain.Tests/Composition/IcRuntimeReferenceContextTests.cs
Observed: Fourteen fingerprint tests fail while constructing the baseline: the envelope declares actual length 16 but the metadata fixture captures length 8.
Expected: Captured metadata retains the immutable artifact extent, per IcPhysicalMapCompilationContext declaration validation.
Evidence: dy5-Domain.txt: fourteen failures in IcRuntimeReferenceContextTests. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Pass the existing envelope actual length to the existing synthetic metadata helper; retain negative cases and all expected fingerprints/byte values. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
