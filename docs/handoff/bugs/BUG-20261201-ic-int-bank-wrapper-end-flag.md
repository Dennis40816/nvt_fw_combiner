# BUG-20261201-ic-int-bank-wrapper-end-flag: Bank-order fixture passes an explicitly unresolved end flag

Status: fixing
Severity: P2
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: tests/NvtFwCombiner.Application.Tests/Capabilities/IcBankContextRefusalTests.cs
Observed: IcBankDefinitionsNormalizeSelectedBankOrder throws during Wrap before reaching the bank-order comparison.
Expected: The synthetic wrapper must preserve unspecified declarations while explicit unresolved resolutions remain refused.
Evidence: The a450b0195 parent changed the guard to reject Succeeded=false; the wrapper retained an explicit Unresolved value. Both relevant blobs are unchanged in the merge. IcRuntimeReferenceContextTests.IcEndFlagRefusesUnresolvedAndOutOfRange requires the refusal.
Owner: IC integration host
Resolution: The local wrapper omits only its unspecified synthetic value. Expected values and the Domain guard are unchanged. Host behavioral verification is pending.
