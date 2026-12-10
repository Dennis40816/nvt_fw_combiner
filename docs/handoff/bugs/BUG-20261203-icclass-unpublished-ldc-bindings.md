# BUG-20261203-icclass-unpublished-ldc-bindings: Unpublished LDC groups poison Standard reference classification

Status: open
Severity: P1
Found: 2026-12-03, primary Codex agent (runtime model not exposed), during icclass diagnosis, at feature/1.3.0/ic-class@4d465e67e26a2f966029469ce076cb931302b099
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.MapBound.cs:104
Observed: NT51951 Standard 512k/1024k contracts inherit ldc-selection from the NT51928 contract. Publication includes ldc-input, but their published selection facts never select it. ResolveCurrentCompositionsCore tries both empty and complete semantic bindings; the latter cannot match the published IC selection and returns null at CompiledFirmwareArtifactClassifier.cs:608. The 256k route has no such binding. AB publication similarly includes ldc-input while V2 exposes only dp-ab-input.
Expected: V2-equivalent publication and classification, per IcRuleRouteComparisonTests.DynamicPublication.cs and the icclass task. Standard V2 declares no selection group; AB V2 declares dp-selection only.
Evidence: standard-merge.yaml:838 inherits groups; IcRuleBinder.Contracts.cs:28 retains unspecified parent fields; IcContractProjector.Dynamic.InputSelection.cs:70 compares selected members with declaration facts; IcBuiltInFirmwareSource.Runtime.MapCompilation.cs:116 returns the typed refusal. The host optd3 log reports four NT51951 public-host input.reference.unrecognized failures. The p13 TP inspection log reports inconsistent published input slots at CanonicalCapabilityCompiler.cs:343.
Owner: integration owner; existing IC publication/projection owners
Resolution: Pending. ClosedLdcStandardPublicationAcceptsTheOriginalInputs explicitly requires retaining ldc-selection, which conflicts with exact V2 bindings. No guard, expected value, profile, pin or difference allowance was changed. The local-only ClassificationDiagnosticReportsEveryStandardRoute test collects actual gate/refusal evidence; it has not been executed here.
