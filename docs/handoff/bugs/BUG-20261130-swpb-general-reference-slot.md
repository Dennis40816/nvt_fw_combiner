# BUG-20261130-swpb-general-reference-slot: Product slot identity is not an IC source slot

Status: locally corrected; host build and regression execution pending.
Severity: P1 migration evidence blocker; production source selection is unchanged.
Found: 2026-11-30, lane `nfc-swpb`, source inspection of the owner-reported output-bytes failure.
Where: `tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleOutputBytesTests.Compilation.cs`, `CompileRequest`.
Observed: The owner reported `nt51926-general-replace-dp-single-candidate@nt51926-general-replace-full-flash-256k: DanglingReference: reference`. The bridge forwarded the V2 contract slot `reference` as an IC plan input. The IC plan uses `reference-base`; its existing contract explicitly maps `reference` through `source-input: reference-base`. `IcRuleCompiler.Compilation.Initialize` rejects the forwarded slot because it is absent from `UsesInputs`.
Expected: Translate the product slot through the selected IC contract before invoking the one IC compiler. Keep the binding address space, input length, mappings, bytes and expected output unchanged.
Evidence: Source inspection of `IcRuleOutputBytesTests.Compilation.cs`, `IcRuleCompiler.cs`, `IcRuleBinder.Contracts.cs` and `profiles/ic-files/rules/general-replace.yaml`. This lane did not reproduce or execute the failure because the owner prohibited local dotnet execution.
Owner: `nfc-swpb` owns the test bridge; the IC declaration and compiler remain unchanged.
Resolution: `CompileRequest` now uses the declared contract binding's `SourceInput`, falling back to the unchanged slot only when no translation is declared. The existing output-bytes case is the regression; the host must run it. No expected bytes were changed.
