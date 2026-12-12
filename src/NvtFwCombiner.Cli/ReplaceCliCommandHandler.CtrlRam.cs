using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static async Task<int> RunCtrlRamReplaceAsync(
        CliCompositionServices services,
        ILocalFileStore localFiles,
        bool build,
        string icId,
        ParsedCliOptions options,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        if (!build && CtrlRamChoiceOptions.Any(option =>
                option != "--bank" && options.Values.ContainsKey(option)))
        {
            await error.WriteLineAsync("error: firmware-version options are available only for ctrlram-replace build")
                .ConfigureAwait(false);
            return UsageError;
        }

        if (!TryParseCtrlRamChoices(options, error, out CtrlRamCliChoices choices) ||
            !options.RequireOption("--ic-num", error, out string? icNumber) ||
            !options.RequireOption("--base", error, out string? basePath) ||
            !TryParseCtrlRamSlotArguments(options, error, out IReadOnlyList<CtrlRamSlotArgument>? ctrlRamArguments))
        {
            return UsageError;
        }

        if (!services.Capabilities.IsReplaceWorkflowAvailable(icId, ExperienceIds.CtrlRamReplace))
        {
            await error.WriteLineAsync(
                $"error: {CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported}: {icId} {ExperienceIds.CtrlRamReplace} Replace is Not available.")
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        var inputBytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        Dictionary<string, string>? slotPaths;
        try
        {
            string resolvedBasePath = Path.GetFullPath(basePath);
            byte[] acceptedBaseBytes = await CliFixedWorkflowInputReader.ReadSlotAsync(
                localFiles, CompositionSlotIds.ReplaceBase, resolvedBasePath, cancellationToken).ConfigureAwait(false);
            if (!TryCreateCtrlRamSlotPaths(services.CtrlRamAuthoring, icId, icNumber, resolvedBasePath,
                    acceptedBaseBytes, ctrlRamArguments, error, out slotPaths))
            {
                return UsageError;
            }

            inputBytes.Add(CompositionSlotIds.ReplaceBase, acceptedBaseBytes);
            foreach ((string slotId, string path) in slotPaths)
            {
                if (slotId != CompositionSlotIds.ReplaceBase)
                {
                    inputBytes.Add(slotId, await CliFixedWorkflowInputReader.ReadSlotAsync(
                        localFiles, slotId, path, cancellationToken).ConfigureAwait(false));
                }
            }
        }
        catch (CliFixedWorkflowInputReadException exception)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [exception.ToIssue()]).ConfigureAwait(false);
            return CompositionFailed;
        }

        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation prepared = services.CtrlRamAuthoring.PrepareSession(
            session, icId, icNumber, slotPaths, inputBytes);
        if (!prepared.Succeeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, prepared.Issues)
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        CtrlRamAuthoringTransitionResult selected = ApplyCtrlRamChoices(
            services.CtrlRamAuthoring, session, icId, icNumber, slotPaths, prepared.AcceptedSession!, choices);
        if (!selected.Succeeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, selected.Issues).ConfigureAwait(false);
            return CompositionFailed;
        }

        ActiveSessionSnapshot accepted = selected.Session!;
        CapabilityActionReadinessSnapshot? readiness = await services.CtrlRamAuthoring
            .GetActionReadinessAsync(icId, icNumber, slotPaths, accepted, cancellationToken).ConfigureAwait(false);
        if (!await CliCompositionRunSupport.CheckReadinessAsync(readiness, build, accepted.WorkflowId, error).ConfigureAwait(false))
        {
            return CompositionFailed;
        }

        string defaultName = services.OutputNaming.ResolveAcceptedOutput(accepted).OutputName.FileName;
        if (!CliBundleOptions.TryCreateIntent(services.OutputNaming, accepted, options.Values, error,
                out CompositionOutputBundleIntent? bundle))
        {
            return UsageError;
        }

        CliOutputTarget target = CliCompositionRunSupport.ResolveOutputTarget(options.Values.GetValueOrDefault("--output"), defaultName);
        InputArtifactBinding[] bindings = CliCompositionRunSupport.CheckFixedPaths(
            accepted, slotPaths, target, build && bundle is null, options.Values.GetValueOrDefault("--report"));
        return await CliCompositionRunSupport.ExecuteAsync(services, accepted, slotPaths, options, build,
            target, bundle, bindings, output, error, cancellationToken, readiness).ConfigureAwait(false);
    }
}
