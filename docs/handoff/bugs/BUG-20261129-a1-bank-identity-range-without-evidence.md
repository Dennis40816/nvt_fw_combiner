# BUG-20261129-a1-bank-identity-range-without-evidence: evidence-free identity ranges bypass bank projection

Status: fixed on `feature/1.3.0/ui-a1-seam`; merge pending
Severity: P2
Found: 2026-11-29, independent review; confirmed by Codex primary during lane `nfc-a1-seam2` at `feature/1.3.0/ui-a1-seam@c38e5a52db2cc4d0bec1fc7529bd50c36a372925`.
Where: `src/NvtFwCombiner.Application/InputInspection/CompiledReferenceBankInspection.cs`, `ProjectFindings`.
Observed: the fallback from projected diagnostic evidence to `finding.Identity.SourceRange` preserves bank-local coordinates without applying the reference-space projection guard. Local CtrlRAM inspection can publish an ignored trailing range without diagnostic evidence. Current admitted ReferenceImage policy requires exact capacity, so that real trailing-range producer is a different address space; the matching-reference fallback is a defensive typed-projection case.
Expected: identity-only ranges obey the same checked projection and reference-space condition as diagnostic ranges. Ranges in other address spaces retain their coordinates.
Evidence: `InspectDeclaredPrefix`, `CompiledInputArtifactInspectionFinding.FromSummary`, `CompositionInputSlotDefinition.ValidateArtifactPolicy`, and `VerifiedBankReferenceInputs.ProjectDiagnostic`. New `LocalCtrlRamInspectionPublishesTrailingRangeWithoutEvidence` protects the real producer. The reference-space case of `BankTrailingFindingWithoutEvidenceUsesItsAddressSpaceGuard` uses synthetic typed results to expose the missing fallback guard; it fails on the recorded base by static reading. No accepted reference route or firmware parity is claimed.
Owner: Codex primary, lane `nfc-a1-seam2`.
Resolution: `VerifiedBankReferenceInputs.ProjectSourceRange` owns the range translation, and the identity fallback reuses it (`631f443cb`). Both matching and differing address spaces have coverage. Host Application (1,883), Architecture (300), structure, Bootstrap (762) and UiSmoke (196, narrow filter) tests pass. An independent review accepted it with P3 notes.
