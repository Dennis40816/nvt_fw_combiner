using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    internal static async Task PrintRunResultAsync(
        AcceptedCompositionExecutionRequest request, CompositionRunResult result, TextWriter output, TextWriter error,
        bool reportRequested)
    {
        string workflow = request.AcceptedSession.WorkflowId;
        string status = result.IsPartiallyDelivered ? "Build partially delivered" : result.OutcomeStatus;
        await output.WriteLineAsync($"Status: {status}").ConfigureAwait(false);
        await output.WriteLineAsync($"Profile: {result.ProfileId} ({request.IcId})").ConfigureAwait(false);
        if (workflow != ExperienceIds.StandardMerge)
        {
            await output.WriteLineAsync($"Experience: {workflow}").ConfigureAwait(false);
        }

        await CliCompositionRunSupport.PrintOutputSummaryAsync(result, output).ConfigureAwait(false);
        if (workflow == ExperienceIds.GeneralMerge)
        {
            await MergeCliCommandHandler.PrintResultAsync(result, error, reportRequested).ConfigureAwait(false);
        }
        else
        {
            if (workflow != ExperienceIds.AbMerge)
            {
                await CliCompositionRunSupport.PrintMutationsAsync(result.Report.Mutations, output).ConfigureAwait(false);
            }
            if (result.Report.Issues.Count > 0)
            {
                await CliCompositionRunSupport.PrintIssuesAsync(error, result.Report.Issues).ConfigureAwait(false);
            }
        }

        // The destination says whether a folder was delivered. A loose Normal AB pair also has a manifest.
        if (request.Destination is RunDestination.Bundle && result.Report.BundleDelivery is { } manifest)
        {
            await CliBundleOptions.PrintReceiptAsync(manifest, output).ConfigureAwait(false);
            return;
        }

        foreach (CompositionDeliveryArtifact file in result.DeliveryArtifacts)
        {
            await output.WriteLineAsync($"  {file.Role}: {file.OutputPath} ({file.Sha256})").ConfigureAwait(false);
        }
    }

    private static async Task<int> UnknownCommandAsync(string command, TextWriter error)
    {
        await error.WriteLineAsync($"error: unknown command '{command}'").ConfigureAwait(false);
        return UsageError;
    }
}
