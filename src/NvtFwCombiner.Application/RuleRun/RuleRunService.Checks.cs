// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunService
{
    internal static CheckedRunRule CheckBuiltIn(ExecutedRunRule executed, CompositionRunRequest request,
        CompositionRunService.BoundInputs inputs)
    {
        List<CompositionRunService.FinalOutputValidationEvaluation> validations = CompositionRunService.EvaluateFinalOutput(
            request.CompiledComposition, inputs.InputBytes, executed.Execution.OutputBytes);
        List<OutputDifferenceSummary> differences = CompositionRunService.CreateOutputDifferences(
            request, executed.Execution, inputs.InputBytes, executed.Execution.OutputBytes);
        CompositionIssue[] differenceIssues = [.. CompositionRunService.CreateOutputDifferenceIssues(differences)];
        CompositionIssue? failure = validations.FirstOrDefault(static item => item.BlocksPublication)?.Issue ?? differenceIssues.FirstOrDefault();
        return new CheckedRunRule(executed,
            [.. executed.Execution.Issues, .. request.AdvisoryIssues, .. inputs.AdvisoryIssues,
             .. validations.Where(static item => item.Issue is not null).Select(static item => item.Issue!), .. differenceIssues])
        {
            Blocker = Blocker(failure, executed),
            Validations = [.. inputs.InputLoadValidations.Select(static item => item.Summary), .. validations.Select(static item => item.Summary)],
            Differences = [.. differences],
        };
    }

    internal static CheckedRunRule CheckSaved(ExecutedRunRule executed, UserRuleCheckRequest request,
        ImmutableArray<CompositionIssue> notices)
    {
        UserRuleCheckResult checks = UserRuleCheckClassifier.Classify(request);
        CompositionIssue? failure = checks.CanProduceOutput ? null
            : ((CompositionIssueUserRuleDetail)checks.Failures[0].Detail).Issue;
        Dictionary<string, byte[]> inputs = executed.Compilation.Admission.Bound.Inputs.ToDictionary(
            static pair => pair.Key, static pair => pair.Value.Bytes.ToArray(), StringComparer.Ordinal);
        List<CompositionIssue> explicitChecks = [];
        foreach (CompiledValidationRequirement requirement in executed.Compilation.Validations)
        {
            if (requirement is not CompiledUniformInputRangeValidation uniform)
            {
                CompositionIssue unsupported = new("rule.saved.check-not-supported", "The explicit saved check has no evaluator.", requirement.RuleId);
                failure ??= unsupported;
                explicitChecks.Add(unsupported);
                continue;
            }
            CompositionIssue? issue = CompiledInputLoadValidationEvaluator.Evaluate(inputs, uniform).Issue;
            if (issue is not null)
            {
                explicitChecks.Add(issue);
                if (uniform.Severity == CompiledValidationSeverity.Error) { failure ??= issue; }
            }
        }
        return new CheckedRunRule(executed, [.. notices, .. executed.Execution.Issues, .. explicitChecks,
            .. checks.Issues.Select(static issue => ((CompositionIssueUserRuleDetail)issue.Detail).Issue)])
        {
            Blocker = Blocker(failure, executed),
            CheckEvidence = checks.Issues,
        };
    }

    private static RuleRunResult.Blocked? Blocker(CompositionIssue? issue, ExecutedRunRule executed)
    {
        return issue is null ? null : new RuleRunResult.Blocked(issue.Code,
            issue.OperationId ?? executed.Compilation.Admission.Bound.Rule.Id);
    }
}
