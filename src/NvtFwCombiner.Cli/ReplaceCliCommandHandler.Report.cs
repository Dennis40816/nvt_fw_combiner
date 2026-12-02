using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static async Task PrintCompositionRunResultAsync(
        CompositionRunResult result,
        string icId,
        string experienceId,
        TextWriter output,
        TextWriter error)
    {
        await output.WriteLineAsync($"Status: {result.OutcomeStatus}").ConfigureAwait(false);
        await output.WriteLineAsync($"Profile: {result.ProfileId} ({icId})").ConfigureAwait(false);
        await output.WriteLineAsync($"Experience: {experienceId}").ConfigureAwait(false);
        bool isDiagnosticPlanOnly = StringComparer.Ordinal.Equals(
            result.OutcomeStatus,
            "DiagnosticPlanOnly");
        if (isDiagnosticPlanOnly)
        {
            await output.WriteLineAsync("Output: not produced").ConfigureAwait(false);
        }
        else
        {
            await CliCompositionRunSupport.PrintOutputSummaryAsync(result, output).ConfigureAwait(false);
        }

        await CliCompositionRunSupport.PrintCommittedOutputAsync(result, output).ConfigureAwait(false);

        if (result.Report.DiagnosticPreview is { } diagnostic)
        {
            await output.WriteLineAsync(diagnostic.Message).ConfigureAwait(false);
        }

        await CliCompositionRunSupport.PrintMutationsAsync(result.Report.Mutations, output).ConfigureAwait(false);

        if (result.Report.Issues.Count > 0)
        {
            await error.WriteLineAsync("Issues:").ConfigureAwait(false);
            foreach (CompositionIssue issue in result.Report.Issues)
            {
                await error.WriteLineAsync(
                        string.IsNullOrWhiteSpace(issue.OperationId)
                            ? $"  {issue.Code}: {issue.Message}"
                            : $"  {issue.Code} [{issue.OperationId}]: {issue.Message}")
                    .ConfigureAwait(false);
            }
        }
    }
}
