// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.RuleRun;

internal sealed partial class RuleRunApplicationStages
{
    internal static RuleRunResult.Failed ProjectExecutionFailure(CompositionExecutionResult execution, string subject)
    {
        CompositionIssue? issue = execution.Issues.FirstOrDefault(static item =>
            item.Severity == CompositionIssueSeverity.Error && item.ExclusiveMergeOverlap is not null)
            ?? execution.Issues.FirstOrDefault(static item => item.Severity == CompositionIssueSeverity.Error)
            ?? (execution.Issues.Count > 0 ? execution.Issues[0] : null);
        return new RuleRunResult.Failed(issue?.Code ?? "rule.execute.failed", issue?.OperationId ?? subject)
        {
            ExclusiveMergeOverlap = issue?.ExclusiveMergeOverlap,
        };
    }
}
