# BUG-20261201-ic-unknown-field-mutation: Unknown-field fixture mutates repeated nested declarations

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRouteDeclarationAdmissionTests.cs
Observed: Two UnknownDeclarationFieldsAreRejected cases get DuplicateKey because global replacement also changes nested counterparts.
Expected: The test injects one unknown field and retains the UnknownField assertion.
Evidence: dy5-Bootstrap.txt: two UnknownDeclarationFieldsAreRejected failures. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Replace only the first exact occurrence in LoadChanged; schema admission is unchanged. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
