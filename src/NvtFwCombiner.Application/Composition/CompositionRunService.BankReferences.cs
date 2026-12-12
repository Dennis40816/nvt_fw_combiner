using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    internal static bool IsPrivateBankReference(CompiledComposition compilation, string addressSpaceId)
    {
        return compilation.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: { } context } &&
            context.Banks.Any(bank => bank.Reference.ArtifactId == addressSpaceId);
    }

    private static void AddBankReferenceInputs(CompiledComposition compilation, Dictionary<string, byte[]> inputs, List<CompositionIssue> issues)
    {
        VerifiedBankReferenceInputs.Add(compilation, inputs, issues);
    }

    private static Dictionary<string, byte[]> BankValidationInputs(IReadOnlyDictionary<string, byte[]> inputs, CompiledReferenceBank bank)
    {
        var local = inputs.ToDictionary(static entry => entry.Key, static entry => entry.Value, StringComparer.Ordinal);
        local[bank.LocalComposition.Plan.OutputInitialization.ReferenceSpaceId!] = inputs[bank.Reference.ArtifactId];
        return local;
    }

    private static InputLoadValidationEvaluationResult EvaluateBankInputLoad(IReadOnlyDictionary<string, byte[]> inputs,
        CompiledBankScopedValidation requirement)
    {
        InputLoadValidationEvaluationResult result = requirement.Local is CompiledUniformInputRangeValidation uniform
            ? CompiledInputLoadValidationEvaluator.Evaluate(BankValidationInputs(inputs, requirement.Bank), uniform)
            : new InputLoadValidationEvaluationResult(new CompositionIssue(requirement.IssueCode,
                "Unsupported bank input-load validation.", requirement.RuleId), DiagnosticEvidence: null);
        return new InputLoadValidationEvaluationResult(VerifiedBankReferenceInputs.ProjectIssue(requirement.Bank, result.Issue),
            VerifiedBankReferenceInputs.ProjectDiagnostic(requirement.Bank, result.DiagnosticEvidence,
                inputs[requirement.Bank.LocalComposition.Plan.OutputInitialization.ReferenceSpaceId!].LongLength));
    }
}
