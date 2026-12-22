# BUG-20261210-ab-tpfw-declaration-refusal-scope: invalid TPFW naming refuses all AB authoring

Status: decided
Severity: P3
Found: 2026-12-10, Codex (GPT-6), while reproducing Claude Opus PR-B2 negative-declaration findings at feature/1.3.0/ab-tpfw-intermediate@64e0335dd8143e559d45e17b24b228338a20b330.
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.MapBound.cs:184; src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.Naming.cs:9.
Observed: A missing, duplicated or altered TPFW declaration returns MissingFact/Ab.TpFirmwareNaming. ReadAbAuthoringDefinition converts it to MissingFact/Dynamic.AbAuthoring.TpFirmwareNaming and returns no AB authoring definition. Both Normal and Dummy authoring depend on that definition, so refusal is not restricted to TPFW delivery; the primary naming projection itself still succeeds.
Expected: The PR-B2 brief asks PC-NFC to decide whether invalid TPFW naming should refuse only TPFW delivery or continue refusing all AB modes. No behavior change is authorized until that decision is accepted.
Evidence: AbMergeRuntimeAdmissionTests.InvalidTpFirmwareDeclarationCurrentlyRefusesAbAuthoring in commit 64e0335dd8143e559d45e17b24b228338a20b330 exercises all three mutations, checks the exact typed projector/publication refusals, and confirms primary naming still projects. AbMergeAuthoringExperience.Format.cs GetAbDeclarations requires TryGetAbAuthoringDefinition for either mode.
Owner: PC-NFC, feature/1.3.0/ab-tpfw-intermediate.
Resolution: Decided by PC-NFC on 2026-12-10, after the PR-B2 delta review: keep the fail-closed refusal of both Normal and Dummy. A bad TPFW declaration can only come from a defective bundled IC rule, and the per-IC tests catch that before release. Refusing only TPFW delivery would add a Dummy-only availability state that needs its own owner decision. No code change. The owner sees this decision in the PR-B2 approval.
