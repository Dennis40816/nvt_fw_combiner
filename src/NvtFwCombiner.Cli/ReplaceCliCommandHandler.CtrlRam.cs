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

        if (ParseCtrlRamChoices(options, error) is not { } choices ||
            !options.RequireOption("--ic-num", error, out string? icNumber) ||
            !options.RequireOption("--base", error, out string? basePath) ||
            ParseCtrlRamSlotArguments(options, error) is not { } ctrlRamArguments)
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

        IReadOnlyDictionary<string, byte[]> inputBytes;
        Dictionary<string, string>? slotPaths;
        try
        {
            string resolvedBasePath = Path.GetFullPath(basePath);
            byte[] acceptedBaseBytes = await CliFixedWorkflowInputReader.ReadSlotAsync(
                localFiles, CompositionSlotIds.ReplaceBase, resolvedBasePath, cancellationToken).ConfigureAwait(false);
            slotPaths = CreateCtrlRamSlotPaths(services.CtrlRamAuthoring, icId, icNumber,
                resolvedBasePath, acceptedBaseBytes, ctrlRamArguments, error);
            if (slotPaths is null)
            {
                return UsageError;
            }

            inputBytes = await CliFixedWorkflowInputReader.ReadSlotsAsync(
                localFiles, slotPaths, null, (CompositionSlotIds.ReplaceBase, acceptedBaseBytes), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (CliFixedWorkflowInputReadException exception)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [exception.ToIssue()]).ConfigureAwait(false);
            return CompositionFailed;
        }

        CapabilitySelectorPublication publication = services.Capabilities.GetSelectorPublication();
        await CliCompositionRunSupport.WarnForIcMismatchesAsync(
            services.Capabilities, icId,
            [.. publication.IcIds.Where(id => publication.IsWorkflowAuthorable(id, ExperienceIds.CtrlRamReplace))],
            inputBytes.Select(pair => new CompiledAuthoringSelectedInput(pair.Key, slotPaths[pair.Key], pair.Value)),
            error).ConfigureAwait(false);

        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation prepared = services.CtrlRamAuthoring.PrepareSession(
            session, icId, icNumber, slotPaths, inputBytes);
        if (!prepared.Succeeded)
        {
            // Only the base in slotPaths means discovery failed, so do not ask for the selected files again.
            IReadOnlyList<CompositionIssue> issues = slotPaths.Count == 1 && ctrlRamArguments.Count > 0
                ? [.. prepared.Issues.Where(static issue =>
                    issue.Code != CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput)]
                : prepared.Issues;
            await CliCompositionRunSupport.PrintIssuesAsync(error, issues.Count > 0 ? issues : prepared.Issues)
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
        if (CliCompositionRunSupport.ActionBlocker(readiness, build, ExperienceIds.CtrlRamReplace,
                "DP/CtrlRAM Replace action readiness is unavailable for the accepted publication.") is { } blocker)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [blocker]).ConfigureAwait(false);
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
        return await CliCompositionRunSupport.ExecuteAsync(services, accepted, options, build,
            target, bundle, bindings, output, error, cancellationToken, readiness).ConfigureAwait(false);
    }
}
