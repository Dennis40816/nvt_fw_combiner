# BUG-20261129-a1-primary-finding-missing-after-validation: validation replaces the primary without publishing it

Status: fixed on `feature/1.3.0/ui-a1-seam`; merge pending
Severity: P1
Found: 2026-11-29, independent review; confirmed by Codex primary during lane `nfc-a1-seam2` at `feature/1.3.0/ui-a1-seam@c38e5a52db2cc4d0bec1fc7529bd50c36a372925`.
Where: `src/NvtFwCombiner.Application/InputInspection/CompiledInputArtifactInspectionService.cs`, `ApplyInputLoadValidation`.
Observed: an accepted source with an out-of-bounds declared validation range acquires a Warning or Blocking primary result after the initial summary publication. The evaluator intentionally has no evaluable range finding for that failure. The final input finding list can therefore omit the primary diagnostic.
Expected: each published non-Valid inspection has exactly one finding matching its primary result. Preserve other evaluated findings, and publish an unreadable range only when it is the primary result.
Evidence: static inspection of `ApplyInputLoadValidation`, `CompiledInputLoadValidationEvaluator.Evaluate`, and `CompiledInputArtifactInspectionFinding.MatchesSummary`. New `AcceptedSourcePublishesItsOutOfBoundsPrimaryFinding` Warning/Error cases and the Error case of `EnvelopeWarningRetainsItsSeverityWhenOutOfBoundsValidationRuns` fail on the recorded base by static reading. No tests were executed.
Owner: Codex primary, lane `nfc-a1-seam2`.
Resolution: the bank path and the input path share one idempotent summary publisher. It runs after validation changes the primary (`631f443cb`). A static audit of the shipped profiles found no reachable case. Host Application (1,883), Architecture (300), structure, Bootstrap (762) and UiSmoke (196, narrow filter) tests pass. An independent review accepted it with P3 notes.
