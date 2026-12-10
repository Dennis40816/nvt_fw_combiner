# BUG-20261202-routes10-bank-mapping-proof: Canonical bank comparison maps only part of a complete postbuild source

Status: open
Severity: P1
Found: 2026-12-02, primary Codex, during nfc-routes10, at feature/1.3.0/ic-routes10@b1ce59c8eb6f695296a70df730056280c129529f.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.BankReplace.cs:103; src/NvtFwCombiner.Application/Capabilities/RuntimeReferenceCompilationProof.cs:263.
Observed: The NT51919, NT51929 and NT51932 single-bank-local composition proof rejects output-image [130048,130050). The comparison helper retains a two-byte mapping while ProductBankMapping expands its source binding to the complete 8080-byte NF source. Both compiler paths call NarrowRuleProcessorAuthority, which retains that mapping intersection. The proof admits mapping ranges only when they cover the complete source.
Expected: A canonical runtime-proof comparison must supply an admitted source/mapping contract on both sides. The proof must retain its exact planner-owned write authority.
Evidence: Host routes-rt17.txt at 8ddbfc37c has three BankRuntimeReferenceProof failures and equal IC/V2 neutral plans. IcRuleCompiler.Processors.cs:71 calls the same narrower as V2CompositionPlanCompiler.RuntimeReferenceReplace.Postbuild.cs:34; its lines 66-69 retain the mapping intersection. The postbuild catalog declares the NF block at 130048 with length 8080 for all three ICs. A fresh host invocation of the proof against the V2 composition is still required; no .NET command ran in this lane.
Owner: unassigned; host coordination required.
Resolution: Unresolved. Changing the mapping or the IC processor range changes the already admitted plan fingerprint. The lane forbids pin changes and proof weakening, so implementation stopped. Preserve the existing failing test and pin until the owner decides the canonical fixture/admission correction.
