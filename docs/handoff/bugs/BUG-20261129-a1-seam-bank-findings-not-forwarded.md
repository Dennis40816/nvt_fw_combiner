# BUG-20261129-a1-seam-bank-findings-not-forwarded: bank inspection drops the complete finding list

Status: fixed on `feature/1.3.0/ui-a1-seam`; merge pending
Severity: P2
Found: 2026-11-29, Codex primary (model identity not exposed), while joining A1 and A2 at `feature/1.3.0/ui-a1-seam@74f2f48611a1826f6f3ab7c18a981e9a26f9a64c` with A1 `c85dc88751a637561bb04547c783484d4796d205` in the pending merge.
Where: `src/NvtFwCombiner.Application/InputInspection/CompiledReferenceBankInspection.cs`, `Inspect` and `ProjectFinding`.
Observed: the bank adapter projects the local primary result but leaves `Findings` untouched. A bank identity failure also changes only the primary result. A consumer of the A1 complete list therefore loses diagnostics previously exposed by the A2 primary-result adaptation.
Expected: the existing bank owner forwards evaluated findings using its existing operation and diagnostic projection, and publishes its own summary failures. Admission decisions, evaluation order and early stopping remain unchanged.
Evidence: static inspection of `CompiledReferenceBankInspection.ProjectFinding`, `VerifiedBankReferenceInputs.ProjectDiagnostic` / `ProjectIssue` / `ProjectOperationId`, and `CompositionIssueSnapshotTests.BankFindingKeepsInspectionAndNamingOperationIdentity`. No build or test was run in this lane.
Owner: Codex primary, lane `nfc-a1-seam`.
Resolution: the bank adapter forwards the evaluated findings and publishes its own refusal summary (`c38e5a52d`, `631f443cb`). Coverage includes both same-code bank ranges, and summaries with null or named operations. Host Application (1,883), Architecture (300), structure, Bootstrap (762) and UiSmoke (196, narrow filter) tests pass. An independent review accepted it with P3 notes.
