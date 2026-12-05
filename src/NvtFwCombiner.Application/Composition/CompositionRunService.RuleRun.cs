// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    internal CompositionRuleRunBridge ForRuleRun()
    {
        return new(ReadInputsAsync, ExecutePlanAsync, EvaluateFinalOutput, CreateOutputDifferences, CreateOutputDifferenceIssues,
            (request, named, inputs, started, completed) => CompositionRunReport.CreateReport(request, named.Checked.Executed.Execution,
                inputs.InputSummaries, named.Checked.Differences, started, completed, false,
                outputFileName: named.FileName, outputNaming: named.Resolution?.Summary, validations: named.Checked.Validations,
                additionalIssues: [.. named.Checked.Issues.Where(issue => !named.Checked.Executed.Execution.Issues.Contains(issue))],
                executedCommandsByOperationId: named.Checked.Executed.Commands.ToDictionary(StringComparer.Ordinal),
                inputDiagnosticIssues: inputs.InputDiagnosticIssues, executedPlan: named.Checked.Executed.Compilation.Plan));
    }
}
