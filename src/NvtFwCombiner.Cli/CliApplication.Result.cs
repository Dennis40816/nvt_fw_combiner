namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    private static async Task PrintRunResultAsync(
        CompositionRunResult result,
        string icId,
        TextWriter output,
        TextWriter error)
    {
        await output.WriteLineAsync($"Status: {result.OutcomeStatus}").ConfigureAwait(false);
        await output.WriteLineAsync($"Profile: {result.ProfileId} ({icId})").ConfigureAwait(false);
        await CliCompositionRunSupport.PrintOutputSummaryAsync(result, output).ConfigureAwait(false);
        await CliCompositionRunSupport.PrintCommittedOutputAsync(result, output).ConfigureAwait(false);
        await CliCompositionRunSupport.PrintMutationsAsync(result.Report.Mutations, output).ConfigureAwait(false);

        if (result.Report.Issues.Count == 0)
        {
            return;
        }

        await error.WriteLineAsync("Issues:").ConfigureAwait(false);
        foreach (Domain.Composition.CompositionIssue issue in result.Report.Issues)
        {
            await error.WriteLineAsync(
                    string.IsNullOrWhiteSpace(issue.OperationId)
                        ? $"  {issue.Code}: {issue.Message}"
                        : $"  {issue.Code} [{issue.OperationId}]: {issue.Message}")
                .ConfigureAwait(false);
        }
    }

    private static async Task<int> UnknownCommandAsync(string command, TextWriter error)
    {
        await error.WriteLineAsync($"error: unknown command '{command}'").ConfigureAwait(false);
        return UsageError;
    }
}
