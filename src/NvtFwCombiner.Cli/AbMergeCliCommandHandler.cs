using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

/// <summary>Focused CLI adapter for the owner-approved AB Merge pilot.</summary>
internal static partial class AbMergeCliCommandHandler
{
    private const int Success = 0;
    private const int CompositionFailed = 1;
    private const int UsageError = 64;
    private const int SoftwareError = 70;
    private const string IncludeAFlashCodeOption = "--include-a-flashcode";
    private const string LooseFilesOption = "--loose-files";

    private static readonly Dictionary<string, string> InputOptionsByAddressSpace =
        new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = "--dp-ab",
            [CompositionAddressSpaceIds.TpAInput] = "--tp-a",
            [CompositionAddressSpaceIds.TpBInput] = "--tp-b",
            [CompositionAddressSpaceIds.LdcInput] = "--ldc",
        };

    internal static async Task<int> RunAsync(
        CliCompositionServices services,
        ILocalFileStore localFiles,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        try
        {
            return await RunCoreAsync(services, localFiles, args, output, error, cancellationToken).ConfigureAwait(false);
        }
        catch (CompositionPreRunRefusalException refusal)
        {
            // The typed refusal covers naming preparation and execution; program errors propagate.
            await error.WriteLineAsync($"error: {refusal.Message}").ConfigureAwait(false);
            return CompositionFailed;
        }
    }

    private static async Task<int> RunCoreAsync(
        CliCompositionServices services,
        ILocalFileStore localFiles,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        if (args.Length == 0 || args[0] is "--help")
        {
            await WriteUsageAsync(output).ConfigureAwait(false);
            return args.Length == 0 ? UsageError : Success;
        }

        string action = args[0];
        if (action is not ("preview" or "build"))
        {
            await error.WriteLineAsync($"error: unknown ab-merge command '{action}'").ConfigureAwait(false);
            return UsageError;
        }

        string[] valueOptions = ["--profile", "--dp-ab", "--tp-a", "--tp-b", "--ldc", "--ab-topology", DpModeOption, "--output", "--report", CliBundleOptions.ParentOption, CliBundleOptions.NameOption];
        if (!CliOptionParser.TryParse(
                args[1..],
                valueOptions,
                [],
                [IncludeAFlashCodeOption, DummyAcknowledgementOption, LooseFilesOption],
                error,
                out ParsedCliOptions options))
        {
            return UsageError;
        }

        int modeExit = ParseDpMode(options, error, out AbMergeDpMode dpMode);
        if (modeExit != Success)
        {
            return modeExit;
        }

        if (!CliBundleOptions.TryValidateCombination(action, options.Values, error))
        {
            return UsageError;
        }

        bool includeAFlashCode = options.Flags.Contains(IncludeAFlashCodeOption);
        if (includeAFlashCode && action != "build")
        {
            await error.WriteLineAsync(
                    $"error: {IncludeAFlashCodeOption} is available only for build")
                .ConfigureAwait(false);
            return UsageError;
        }

        bool looseFiles = options.Flags.Contains(LooseFilesOption);
        if (looseFiles && (action != "build" || includeAFlashCode || CliBundleOptions.IsEnabled(options.Values) ||
            options.Values.ContainsKey(CliBundleOptions.NameOption)))
        {
            await error.WriteLineAsync(
                    $"error: {LooseFilesOption} is available only for build and cannot be combined with bundle options or {IncludeAFlashCodeOption}")
                .ConfigureAwait(false);
            return UsageError;
        }

        if (!options.Values.TryGetValue("--profile", out string? profileSelector))
        {
            await error.WriteLineAsync("error: --profile is required").ConfigureAwait(false);
            return UsageError;
        }

        if (!TryFindProfile(
                services.Capabilities,
                profileSelector,
                out CapabilityProfileSummary? profile))
        {
            await error.WriteLineAsync($"error: unknown AB Merge profile '{profileSelector}'").ConfigureAwait(false);
            return UsageError;
        }

        if (!profile.CompileSucceeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error,
                [.. profile.IssueCodes.Select(code => new CompositionIssue(
                    code,
                    $"AB Merge profile '{profile.ProfileId}' could not be compiled."))])
                .ConfigureAwait(false);
            return SoftwareError;
        }

        IReadOnlyDictionary<string, string> slotPaths = new Dictionary<string, string>();
        if (dpMode == AbMergeDpMode.Normal &&
            !TryCreateSlotPaths(profile.RequiredInputAddressSpaceIds, options, error, out slotPaths))
        {
            return UsageError;
        }

        IReadOnlyList<CapabilityTopologyChoice> topologyChoices =
            services.AbMergeAuthoring.GetTopologyChoices(profile.IcId);
        if (!TryCreateTopologySelection(
                topologyChoices,
                options,
                error,
                out _))
        {
            return UsageError;
        }

        if (dpMode == AbMergeDpMode.Dummy)
        {
            (int selectionExit, IReadOnlyDictionary<string, string> dummySlotPaths) =
                await CreateDummySlotPathsAsync(services.AbMergeAuthoring, profile.IcId, options, error).ConfigureAwait(false);
            if (selectionExit != Success)
            {
                return selectionExit;
            }

            slotPaths = dummySlotPaths;
        }

        IReadOnlyList<CompiledAuthoringSelectedInput> inputs;
        try
        {
            CompiledAuthoringSelectionSnapshot exactSelection =
                services.AbMergeAuthoring.GetAuthoringSnapshot(
                    profile.IcId,
                    options.Values.GetValueOrDefault("--ab-topology"),
                    [.. slotPaths.Keys],
                    new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                    new AuthoringRevision(1),
                    dpMode: dpMode);
            if (exactSelection.Issues.Count != 0)
            {
                await CliCompositionRunSupport.PrintIssuesAsync(
                        error,
                        exactSelection.Issues)
                    .ConfigureAwait(false);
                return SoftwareError;
            }

            ResolvedCapability? exact = exactSelection.Catalog.Routes.Single().ExactCapability;
            inputs = exact is not null
                ? await CliFixedWorkflowInputReader.ReadAsync(localFiles, exact.CompiledComposition, slotPaths, cancellationToken).ConfigureAwait(false)
                : await CliFixedWorkflowInputReader.ReadAsync(localFiles, exactSelection.InputBindings, slotPaths, cancellationToken).ConfigureAwait(false);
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
            return SoftwareError;
        }

        var session = new AuthoringSessionState(ExperienceIds.AbMerge);
        CompiledAuthoringSessionPreparation prepared =
            await services.AbMergeAuthoring.PrepareSessionAsync(
                session,
                profile.IcId,
                options.Values.GetValueOrDefault("--ab-topology"),
                inputs, dpMode, cancellationToken).ConfigureAwait(false);
        if (prepared.Succeeded &&
            StringComparer.OrdinalIgnoreCase.Equals(profileSelector.Trim(), profile.ProfileId) &&
            !StringComparer.Ordinal.Equals(profile.ProfileId,
                prepared.Snapshot!.ExactCapability!.CompiledComposition.V2Details.ProfileId))
        {
            await error.WriteLineAsync(
                $"error: requested profile '{profile.ProfileId}' does not match detected profile '{prepared.Snapshot.ExactCapability.CompiledComposition.V2Details.ProfileId}'. Use an IC selector for automatic format selection.")
                .ConfigureAwait(false);
            return CompositionFailed;
        }
        InputArtifactBinding[] bindings =
        [
            .. slotPaths.Select(pair => new InputArtifactBinding(pair.Key, pair.Key, pair.Value)),
        ];
        bool build = action == "build";
        if (!prepared.Succeeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, CreateAbMergePreparationIssues(prepared))
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        ActiveSessionSnapshot acceptedSession = prepared.Snapshot!;
        CompositionOutputBundleProposal? bundleProposal = build
            ? services.OutputNaming.ResolveAcceptedBundleProposal(acceptedSession) : null;
        bool bundleBuild = CliBundleOptions.IsEnabled(options.Values) ||
            (!looseFiles && bundleProposal?.DefaultBundleEnabled == true);
        bool hasExplicitOutput = options.Values.ContainsKey("--output");
        if (bundleBuild && hasExplicitOutput)
        {
            await error.WriteLineAsync($"error: --output requires {LooseFilesOption} for this delivery")
                .ConfigureAwait(false);
            return UsageError;
        }
        if (includeAFlashCode && !bundleBuild)
        {
            await error.WriteLineAsync($"error: {IncludeAFlashCodeOption} requires bundle delivery")
                .ConfigureAwait(false);
            return UsageError;
        }
        CliOutputTarget outputTarget = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"),
            profile.DefaultOutputFileName);
        string? reportPath = options.Values.GetValueOrDefault("--report");
        if (build && !hasExplicitOutput && !bundleBuild)
        {
            try
            {
                CompositionOutputPreparation preparation = await services.OutputNaming
                    .PrepareAutomaticOutputAsync(
                        prepared.Snapshot!,
                        cancellationToken)
                    .ConfigureAwait(false);
                string automaticOutputFileName = preparation.OutputName.FileName;
                outputTarget = new CliOutputTarget(outputTarget.OutputDirectory, automaticOutputFileName);
            }
            catch (InvalidOperationException)
            {
                // Preserve the normal failed composition result and its requested report. The
                // runner repeats the same admission before it can commit any output.
            }
        }

        if (build && !bundleBuild)
        {
            _ = CliCompositionRunSupport.EnsureOutputDoesNotAliasInputs(outputTarget, bindings);
        }

        CliCompositionRunSupport.EnsureReportDoesNotAliasProtectedPaths(
            reportPath,
            bindings,
            outputTarget,
            build && !bundleBuild);

        CapabilityActionReadinessSnapshot? readiness =
            await services.AbMergeAuthoring.GetActionReadinessAsync(
                    acceptedSession,
                    cancellationToken)
                .ConfigureAwait(false);
        CapabilityActionAvailability? selectedAction = build
            ? readiness?.Build
            : readiness?.Preview;
        if (selectedAction?.IsAvailable != true)
        {
            CapabilityActionBlocker? blocker = selectedAction?.PrimaryBlocker;
            await CliCompositionRunSupport.PrintIssuesAsync(
                    error,
                    [new CompositionIssue(
                        blocker?.Code ?? CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale,
                        blocker?.Message ??
                            "AB Merge action readiness is unavailable for the accepted publication.",
                        blocker?.SubjectId ?? ExperienceIds.AbMerge)])
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        if (!CliBundleOptions.TryCreateIntent(
                services.OutputNaming,
                acceptedSession,
                options.Values,
                error,
                out CompositionOutputBundleIntent? outputBundle,
                additionalDeliveryKind: includeAFlashCode
                    ? CompiledAdditionalDelivery.AbAFlashCodeKind
                    : null,
                preparedProposal: bundleBuild ? bundleProposal : null,
                defaultParentDirectory: outputTarget.OutputDirectory))
        {
            return UsageError;
        }

        CompositionRunResult result = await services.Execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(
                acceptedSession,
                slotPaths,
                build,
                outputPath: build && hasExplicitOutput && !bundleBuild ? outputTarget.FullPath : null,
                previewOutputFileName: !build && hasExplicitOutput
                    ? outputTarget.FileName
                    : null,
                automaticOutputDirectory: build && !hasExplicitOutput && !bundleBuild
                    ? outputTarget.OutputDirectory
                    : null,
                reportPath: build ? reportPath : null,
                actionReadiness: readiness,
                outputBundle: outputBundle),
            new CompositionRunProgressFeed(),
            cancellationToken)
            .ConfigureAwait(false);
        await CliCompositionRunSupport.WriteReportJsonAsync(
                result,
                string.IsNullOrWhiteSpace(reportPath) ? null : reportPath,
                path => CliCompositionRunSupport.EnsureReportDoesNotAliasProtectedPaths(
                    path,
                    bindings,
                    new CliOutputTarget(outputTarget.OutputDirectory, result.OutputFileName),
                    build && !bundleBuild),
                () => PrintResultAsync(result, profile.IcId, output, error),
                output,
                error,
                cancellationToken)
            .ConfigureAwait(false);
        return result.Succeeded ? Success : CompositionFailed;
    }

    private static IReadOnlyList<CompositionIssue> CreateAbMergePreparationIssues(
        CompiledAuthoringSessionPreparation prepared)
    {
        return prepared.Issues.Count != 0
            ? prepared.Issues
            : [new CompositionIssue(
                prepared.SessionIssue?.Code ?? AuthoringSessionIssueCodes.StaleInspection,
                prepared.SessionIssue?.Message ??
                    "AB Merge preparation did not produce one accepted session.")];
    }

    private static bool TryCreateSlotPaths(
        IReadOnlyList<string> requiredAddressSpaceIds,
        ParsedCliOptions options,
        TextWriter error,
        out IReadOnlyDictionary<string, string> slotPaths)
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        HashSet<string> requiredAddressSpaces = [.. requiredAddressSpaceIds];
        foreach (string addressSpaceId in requiredAddressSpaces.Order(StringComparer.Ordinal))
        {
            if (!InputOptionsByAddressSpace.TryGetValue(addressSpaceId, out string? optionName))
            {
                error.WriteLine($"error: AB Merge profile requires unsupported address space '{addressSpaceId}'");
                slotPaths = new Dictionary<string, string>();
                return false;
            }

            if (!options.Values.TryGetValue(optionName, out string? path))
            {
                error.WriteLine($"error: {optionName} is required for address space '{addressSpaceId}'");
                slotPaths = new Dictionary<string, string>();
                return false;
            }

            paths.Add(addressSpaceId, Path.GetFullPath(path));
        }

        foreach ((string addressSpaceId, string optionName) in InputOptionsByAddressSpace)
        {
            if (options.Values.ContainsKey(optionName) && !requiredAddressSpaces.Contains(addressSpaceId) &&
                addressSpaceId != CompositionAddressSpaceIds.LdcInput)
            {
                error.WriteLine($"error: {optionName} is not used by this profile");
                slotPaths = new Dictionary<string, string>();
                return false;
            }
        }

        if (options.Values.TryGetValue("--ldc", out string? ldcPath))
        {
            paths.Add(CompositionAddressSpaceIds.LdcInput, Path.GetFullPath(ldcPath));
        }

        slotPaths = paths;
        return true;
    }

    private static bool TryCreateTopologySelection(
        IReadOnlyList<CapabilityTopologyChoice> choices,
        ParsedCliOptions options,
        TextWriter error,
        out Domain.Firmware.TopologySelection? selection)
    {
        selection = null;
        bool hasOption = options.Values.TryGetValue("--ab-topology", out string? token);
        if (choices.Count == 0)
        {
            if (!hasOption)
            {
                return true;
            }

            error.WriteLine("error: --ab-topology is not used by this AB Merge profile");
            return false;
        }

        if (!hasOption)
        {
            error.WriteLine("error: --ab-topology is required; use single or cascade");
            return false;
        }

        CapabilityTopologyChoice? choice = choices.SingleOrDefault(candidate =>
            StringComparer.OrdinalIgnoreCase.Equals(candidate.Token, token!.Trim()));
        if (choice is null)
        {
            error.WriteLine("error: --ab-topology must be single or cascade");
            return false;
        }

        selection = choice.Selection;
        return true;
    }

    private static bool TryFindProfile(
        ICompositionCapabilityExperience capabilities,
        string selector,
        [NotNullWhen(true)] out CapabilityProfileSummary? profile)
    {
        string normalized = selector.Trim();
        profile = capabilities.GetAbMergeProfileSummaries()
            .FirstOrDefault(candidate =>
            string.Equals(candidate.ProfileId, normalized, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(candidate.IcId, normalized, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                CliCompositionRunSupport.GetIcNumber(candidate.IcId),
                normalized,
                StringComparison.OrdinalIgnoreCase));
        return profile is not null;
    }

    private static async Task PrintResultAsync(
        CompositionRunResult result,
        string icId,
        TextWriter output,
        TextWriter error)
    {
        await output.WriteLineAsync($"Status: {result.OutcomeStatus}").ConfigureAwait(false);
        await output.WriteLineAsync($"Profile: {result.ProfileId} ({icId})").ConfigureAwait(false);
        await output.WriteLineAsync("Experience: ab-merge").ConfigureAwait(false);
        await CliCompositionRunSupport.PrintOutputSummaryAsync(result, output).ConfigureAwait(false);
        await CliCompositionRunSupport.PrintCommittedOutputAsync(result, output).ConfigureAwait(false);

        if (result.Report.Issues.Count == 0)
        {
            return;
        }

        await error.WriteLineAsync("Issues:").ConfigureAwait(false);
        foreach (CompositionIssue issue in result.Report.Issues)
        {
            string operation = string.IsNullOrWhiteSpace(issue.OperationId)
                ? string.Empty
                : $" [{issue.OperationId}]";
            await error.WriteLineAsync($"  {issue.Code}{operation}: {issue.Message}").ConfigureAwait(false);
        }
    }
}
