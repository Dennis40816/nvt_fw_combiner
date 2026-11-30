# BUG-20261130-rule-file-native-error-details: Windows atomic errors lose their native cause

Status: fixing
Severity: P2
Found: 2026-11-30, Codex, while implementing the staged v1 rule file service.
Where: `src/NvtFwCombiner.Infrastructure/Files/WindowsAtomicFileWriteScope.cs`,
`OpenDirectory`, `NativeInspectionFailure` and `AnchorFailureForStatus`.
Observed: The existing methods constructed generic IOExceptions from message
text alone. The adapter could not distinguish access denial, disk full or
path length from an unclassified IO failure without parsing human text.
Expected: The v1 file service returns typed filesystem failures while keeping
the established atomic writer and legacy HRESULT contract.
Evidence: Static source inspection; no dotnet execution is authorized in this
lane. Existing `WindowsAtomicFileWriteScopeTests` pin the generic HRESULT for
access-denied anchor status.
Owner: nfc-rule-file, existing atomic writer and saved rule storage adapter.
Resolution: Retain the native cause as an inner Win32Exception, including
explicit mappings for known anchor statuses, without changing the legacy
HRESULT. Added `WindowsAnchorCarriesNativeCauseWithoutChangingLegacyHResult`
and adapter fault-injection coverage. Host execution of the Infrastructure
project is required before marking this verified/fixed.
