using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    internal static async Task PrintRunResultAsync(
        AcceptedCompositionExecutionRequest request, CompositionRunResult result, TextWriter output, TextWriter error,
        bool reportRequested)
    {
        string workflow = request.AcceptedSession.WorkflowId;
        await output.WriteLineAsync($"Status: {result.OutcomeStatus}").ConfigureAwait(false);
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

        // A loose Normal AB pair also has a manifest. Its optional A is committed separately.
        CompositionOutputBundleDeliverySummary? manifest = result.Report.BundleDelivery;
        if (manifest?.Artifacts is [{ Role: "output" }, { Role: "intermediate" } intermediate])
        {
            string path = Path.Combine(manifest.ResolvedDirectory, intermediate.DeliveredFileName);
            await output.WriteLineAsync($"  intermediate: {path} ({intermediate.Sha256})").ConfigureAwait(false);
        }
        else if (manifest is not null)
        {
            await CliBundleOptions.PrintReceiptAsync(manifest, output).ConfigureAwait(false);
            return;
        }

        if (request.Destination is RunDestination.Loose { AdditionalDelivery: not null })
        {
            foreach (CompositionDeliveryArtifact artifact in result.DeliveryArtifacts)
            {
                await output.WriteLineAsync($"  additional-delivery: {artifact.OutputPath} ({artifact.Sha256})")
                    .ConfigureAwait(false);
            }
        }
    }

    private static async Task<int> UnknownCommandAsync(string command, TextWriter error)
    {
        await error.WriteLineAsync($"error: unknown command '{command}'").ConfigureAwait(false);
        return UsageError;
    }
}
