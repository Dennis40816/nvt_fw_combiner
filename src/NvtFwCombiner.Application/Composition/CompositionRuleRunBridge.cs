// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal delegate ValueTask<CompositionExecutionResult> ExecuteRulePlan(
    CompositionRunRequest request, BoundInputs inputs,
    IDictionary<string, IReadOnlyList<ExternalProcessInvocation>> commands,
    CompositionRunProgressPublisher progress, CancellationToken token, CompositionPlan? plan, DateTimeOffset? startedAtLocal = null);

internal sealed record CompositionRuleRunBridge(
    Func<CompositionRunRequest, CancellationToken, ValueTask<BoundInputs>> ReadInputs,
    ExecuteRulePlan Execute,
    Func<CompiledComposition, IReadOnlyDictionary<string, byte[]>, ReadOnlyMemory<byte>, List<CompositionRunService.FinalOutputValidationEvaluation>> EvaluateFinal,
    Func<CompositionRunRequest, CompositionExecutionResult, IReadOnlyDictionary<string, byte[]>, ReadOnlyMemory<byte>, List<OutputDifferenceSummary>> Differences,
    Func<IEnumerable<OutputDifferenceSummary>, IEnumerable<CompositionIssue>> DifferenceIssues,
    Func<CompositionRunRequest, NamedRunRule, BoundInputs, DateTimeOffset, DateTimeOffset, CompositionRunReport> Report)
{
    internal CheckedRunRule Check(ExecutedRunRule executed, CompositionRunRequest request, BoundInputs inputs)
    {
        List<CompositionRunService.FinalOutputValidationEvaluation> validations = EvaluateFinal(request.CompiledComposition, inputs.InputBytes, executed.Execution.OutputBytes);
        List<OutputDifferenceSummary> differences = Differences(request, executed.Execution, inputs.InputBytes, executed.Execution.OutputBytes);
        CompositionIssue[] differenceIssues = [.. DifferenceIssues(differences)];
        CompositionIssue? failure = validations.FirstOrDefault(static item => item.BlocksPublication)?.Issue ?? differenceIssues.FirstOrDefault();
        return new CheckedRunRule(executed,
            [.. executed.Execution.Issues, .. request.AdvisoryIssues, .. inputs.AdvisoryIssues,
             .. validations.Where(static item => item.Issue is not null).Select(static item => item.Issue!), .. differenceIssues])
        {
            Blocker = failure is null ? null : new RuleRunResult.Blocked(failure.Code, failure.OperationId ?? executed.Compilation.Admission.Bound.Rule.Id),
            Validations = [.. inputs.InputLoadValidations.Select(static item => item.Summary), .. validations.Select(static item => item.Summary)],
            Differences = [.. differences],
        };
    }
}
