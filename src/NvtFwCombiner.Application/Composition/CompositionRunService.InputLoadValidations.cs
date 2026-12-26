using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private static List<InputLoadValidationEvaluation> EvaluateInputLoad(
        CompiledComposition compiledComposition,
        IReadOnlyDictionary<string, byte[]> inputBytes,
        IEnumerable<CompiledInputArtifactInspectionResult> inspections)
    {
        Dictionary<string, InputLoadValidationEvaluationResult> inspected = inspections
            .SelectMany(static inspection => inspection.InputLoad)
            .ToDictionary(static evaluation => evaluation.RuleId, static evaluation => evaluation.Result, StringComparer.Ordinal);
        List<InputLoadValidationEvaluation> evaluations = [];
        foreach (CompiledValidationRequirement requirement in compiledComposition.V2Details.Provenance.ValidationRequirements.Where(
                     static requirement => requirement.Stage == CompiledValidationStage.InputLoad))
        {
            InputLoadValidationEvaluationResult? retained = inspected.GetValueOrDefault(requirement.RuleId);
            InputLoadValidationEvaluationResult evaluation = requirement switch
            {
                CompiledBankScopedValidation bank => EvaluateBankInputLoad(inputBytes, bank, retained),
                CompiledUniformInputRangeValidation uniform =>
                    retained ?? CompiledInputLoadValidationEvaluator.Evaluate(inputBytes, uniform),
                _ => new InputLoadValidationEvaluationResult(
                    new CompositionIssue(
                        requirement.IssueCode,
                        $"Input-load validation rule '{requirement.RuleId}' has no executable runtime evaluator.",
                        requirement.RuleId),
                    DiagnosticEvidence: null),
            };
            evaluations.Add(new InputLoadValidationEvaluation(
                ValidationRunSummary.Evaluated(requirement, evaluation.Issue),
                evaluation.Issue,
                evaluation.DiagnosticEvidence));
        }

        return evaluations;
    }

    private static List<InputLoadValidationEvaluation> CreateSkippedInputLoadValidations(
        CompiledComposition compiledComposition)
    {
        return
        [
            .. compiledComposition.V2Details.Provenance.ValidationRequirements
                .Where(static requirement => requirement.Stage == CompiledValidationStage.InputLoad)
                .Select(static requirement => new InputLoadValidationEvaluation(
                    ValidationRunSummary.Skipped(requirement),
                    Issue: null,
                    DiagnosticEvidence: null)),
        ];
    }
}
