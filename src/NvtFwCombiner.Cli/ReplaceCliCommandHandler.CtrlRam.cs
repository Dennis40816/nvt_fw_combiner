using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static async Task<int> RunCtrlRamReplaceAsync(
        CliCompositionServices services,
        ILocalFileStore localFiles,
        string action,
        string icId,
        ParsedCliOptions options,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        if (action == "preview" && CtrlRamChoiceOptions.Any(option =>
                option != "--bank" && options.Values.ContainsKey(option)))
        {
            await error.WriteLineAsync("error: firmware-version options are available only for ctrlram-replace build")
                .ConfigureAwait(false);
            return UsageError;
        }

        if (!TryParseCtrlRamChoices(options, error, out CtrlRamCliChoices choices))
        {
            return UsageError;
        }

        if (!RequireOption(options, "--ic-num", error, out string? icNumber) ||
            !RequireOption(options, "--base", error, out string? basePath))
        {
            return UsageError;
        }

        if (!TryParseCtrlRamSlotArguments(
                options,
                error,
                out IReadOnlyList<CtrlRamSlotArgument>? ctrlRamArguments))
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

        string resolvedBasePath = Path.GetFullPath(basePath);
        byte[] acceptedBaseBytes;
        try
        {
            acceptedBaseBytes = await CliFixedWorkflowInputReader.ReadBytesAsync(
                    localFiles,
                    resolvedBasePath,
                    CompiledInputArtifactInspectionService.MaximumContentReadBytes,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (LocalFileReadException exception)
        {
            string message = exception is LocalFileNotFoundException
                ? "Base firmware BIN path does not exist."
                : exception.Message;
            await CliCompositionRunSupport.PrintIssuesAsync(
                    error,
                    [new CompositionIssue(
                        CompositionPlanningIssueCodes.InputArtifactReadFailed,
                        message,
                        CompositionSlotIds.ReplaceBase)])
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        if (!TryCreateCtrlRamSlotPaths(
                services.CtrlRamAuthoring,
                icId,
                icNumber,
                resolvedBasePath,
                acceptedBaseBytes,
                ctrlRamArguments,
                error,
                out Dictionary<string, string>? slotPaths))
        {
            return UsageError;
        }

        IReadOnlyDictionary<string, byte[]> inputBytes;
        try
        {
            inputBytes = await CliFixedWorkflowInputReader.ReadSlotsAsync(
                localFiles, slotPaths, null, (CompositionSlotIds.ReplaceBase, acceptedBaseBytes), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (CliFixedWorkflowInputReadException exception)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(
                    error,
                    [new CompositionIssue(
                        CompositionPlanningIssueCodes.InputArtifactReadFailed,
                        exception.Message,
                        exception.AddressSpaceId)])
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        var session = new AuthoringSessionState(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation prepared =
            services.CtrlRamAuthoring.PrepareSession(
                session,
                icId,
                icNumber,
                slotPaths,
                inputBytes);
        if (!prepared.Succeeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, prepared.Issues)
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        ActiveSessionSnapshot acceptedSession = prepared.AcceptedSession!;
        CtrlRamAuthoringTransitionResult selected = ApplyCtrlRamChoices(
            services.CtrlRamAuthoring, session, icId, icNumber, slotPaths, acceptedSession, choices);
        if (!selected.Succeeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, selected.Issues).ConfigureAwait(false);
            return CompositionFailed;
        }

        acceptedSession = selected.Session!;
        CapabilityActionReadinessSnapshot? readiness =
            await services.CtrlRamAuthoring.GetActionReadinessAsync(
                    icId,
                    icNumber,
                    slotPaths,
                    acceptedSession,
                    cancellationToken)
                .ConfigureAwait(false);
        bool build = action == "build";
        if (CliCompositionRunSupport.ActionBlocker(readiness, build, ExperienceIds.CtrlRamReplace,
                "CtrlRAM action readiness is unavailable for the accepted publication.") is { } blocker)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [blocker]).ConfigureAwait(false);
            return CompositionFailed;
        }

        string defaultOutputFileName = services.OutputNaming
            .ResolveAcceptedOutput(acceptedSession)
            .OutputName.FileName;
        return !CliBundleOptions.TryCreateIntent(
                services.OutputNaming,
                acceptedSession,
                options.Values,
                error,
                out CompositionOutputBundleIntent? outputBundle)
            ? UsageError
            : await CompleteReplaceRunAsync(
                action,
                icId,
                ExperienceIds.CtrlRamReplace,
                options,
                slotPaths,
                defaultOutputFileName,
                outputBundle,
                services.Execution,
                acceptedSession,
                readiness,
                output,
                error,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
