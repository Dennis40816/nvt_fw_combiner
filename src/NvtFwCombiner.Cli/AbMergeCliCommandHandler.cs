using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

/// <summary>Focused CLI adapter for the owner-approved AB Merge pilot.</summary>
internal static partial class AbMergeCliCommandHandler
{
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
        (ParsedCliOptions? options, int exitCode) = await CliOptionParser.ParseCommandAsync(
            ExperienceIds.AbMerge, args, [.. InputOptionsByAddressSpace.Values, "--ab-topology", DpModeOption], [],
            [IncludeAFlashCodeOption, DummyAcknowledgementOption, LooseFilesOption], output, error).ConfigureAwait(false);
        if (options is null)
        {
            return exitCode;
        }

        int modeExit = ParseDpMode(options, error, out AbMergeDpMode dpMode);
        if (modeExit != Success)
        {
            return modeExit;
        }

        if (!CliBundleOptions.TryValidateCombination(args[0], options.Values, error))
        {
            return UsageError;
        }

        bool build = args[0] == "build";
        bool includeA = options.Flags.Contains(IncludeAFlashCodeOption);
        bool loose = options.Flags.Contains(LooseFilesOption);
        if (includeA && !build)
        {
            await error.WriteLineAsync($"error: {IncludeAFlashCodeOption} is available only for build").ConfigureAwait(false);
            return UsageError;
        }

        bool explicitBundle = CliBundleOptions.IsEnabled(options.Values);
        if (loose && (!build || explicitBundle))
        {
            await error.WriteLineAsync($"error: {LooseFilesOption} is available only for build and cannot be combined with bundle options")
                .ConfigureAwait(false);
            return UsageError;
        }

        if (!options.RequireOption("--profile", error, out string? selector))
        {
            return UsageError;
        }
        CapabilityProfileSummary? profile = FindProfile(services.Capabilities.GetAbMergeProfileSummaries(), selector);
        if (profile is null)
        {
            await error.WriteLineAsync($"error: unknown AB Merge profile '{selector}'").ConfigureAwait(false);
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

        var slotPaths = new Dictionary<string, string>(StringComparer.Ordinal);
        if (dpMode == AbMergeDpMode.Normal && !TryCreateSlotPaths(profile.RequiredInputAddressSpaceIds, options, error, slotPaths))
        {
            return UsageError;
        }

        string icId = profile.IcId;
        string? topology = options.Values.GetValueOrDefault("--ab-topology");
        if (!ValidateTopology(services.AbMergeAuthoring.GetTopologyChoices(icId), topology, error))
        {
            return UsageError;
        }

        CompiledAuthoringSelectionSnapshot GetSelection()
        {
            return services.AbMergeAuthoring.GetAuthoringSnapshot(
                icId, topology, [.. slotPaths.Keys], new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1), dpMode: dpMode);
        }

        if (dpMode == AbMergeDpMode.Dummy)
        {
            CompiledAuthoringSelectionSnapshot dummy = GetSelection();
            if (dummy.Issues.Count != 0)
            {
                await CliCompositionRunSupport.PrintIssuesAsync(error, dummy.Issues).ConfigureAwait(false);
                return SoftwareError;
            }
            if (!TryCreateSlotPaths(dummy.Slots.Where(static slot => slot.IsRequired).Select(static slot => slot.SlotId),
                    options, error, slotPaths))
            {
                return UsageError;
            }
        }

        CompiledAuthoringSelectionSnapshot selection = GetSelection();
        if (selection.Issues.Count != 0)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, selection.Issues).ConfigureAwait(false);
            return SoftwareError;
        }

        IReadOnlyList<CompiledAuthoringSelectedInput> inputs;
        try
        {
            ResolvedCapability? exact = selection.Catalog.Routes.Single().ExactCapability;
            inputs = exact is not null
                ? await CliFixedWorkflowInputReader.ReadAsync(localFiles, exact.CompiledComposition, slotPaths, cancellationToken).ConfigureAwait(false)
                : await CliFixedWorkflowInputReader.ReadAsync(localFiles, selection.InputBindings, slotPaths, cancellationToken).ConfigureAwait(false);
        }
        catch (CliFixedWorkflowInputReadException exception)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [exception.ToIssue()]).ConfigureAwait(false);
            return SoftwareError;
        }

        CompiledAuthoringSessionPreparation prepared = await services.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), icId, topology, inputs, dpMode, cancellationToken).ConfigureAwait(false);
        if (!prepared.Succeeded)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, prepared.Issues.Count != 0 ? prepared.Issues :
                [new CompositionIssue(prepared.SessionIssue?.Code ?? AuthoringSessionIssueCodes.StaleInspection,
                    prepared.SessionIssue?.Message ?? "AB Merge preparation did not produce one accepted session.")])
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        ActiveSessionSnapshot accepted = prepared.Snapshot!;
        string detected = accepted.ExactCapability!.CompiledComposition.V2Details.ProfileId;
        if (StringComparer.OrdinalIgnoreCase.Equals(selector.Trim(), profile.ProfileId) && profile.ProfileId != detected)
        {
            await error.WriteLineAsync(
                $"error: requested profile '{profile.ProfileId}' does not match detected profile '{detected}'. Use an IC selector for automatic format selection.")
                .ConfigureAwait(false);
            return CompositionFailed;
        }

        CompositionOutputBundleProposal? proposal = build ? services.OutputNaming.ResolveAcceptedBundleProposal(accepted) : null;
        bool bundleBuild = explicitBundle || (!loose && proposal?.DefaultBundleEnabled == true);
        if (bundleBuild && options.Values.ContainsKey("--output"))
        {
            await error.WriteLineAsync($"error: --output requires {LooseFilesOption} for this delivery").ConfigureAwait(false);
            return UsageError;
        }

        if (includeA && !bundleBuild && !loose)
        {
            await error.WriteLineAsync($"error: {IncludeAFlashCodeOption} requires bundle delivery").ConfigureAwait(false);
            return UsageError;
        }

        string? additionalDeliveryKind = includeA ? CompiledAdditionalDelivery.AbAFlashCodeKind : null;
        string? additionalName = null;
        if (additionalDeliveryKind is not null && loose)
        {
            try
            {
                additionalName = CompositionExecutionBundleDelivery.ResolveAdditionalDelivery(
                    proposal!.OutputPreparation.AdditionalDeliveries, additionalDeliveryKind)!.SuggestedFileName;
            }
            catch (ArgumentException exception) when (exception.ParamName == nameof(additionalDeliveryKind))
            {
                await error.WriteLineAsync($"error: bundle.additional-delivery-unavailable: {IncludeAFlashCodeOption} is not declared by the selected profile")
                    .ConfigureAwait(false);
                return UsageError;
            }
        }

        CliOutputTarget target = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"), profile.DefaultOutputFileName);
        if (build && !bundleBuild && !options.Values.ContainsKey("--output"))
        {
            target = target with { FileName = proposal!.OutputPreparation.OutputName.FileName };
        }
        InputArtifactBinding[] bindings = CliCompositionRunSupport.CheckFixedPaths(
            accepted, slotPaths, target, build && !bundleBuild, options.Values.GetValueOrDefault("--report"));
        CapabilityActionReadinessSnapshot? readiness = await services.AbMergeAuthoring
            .GetActionReadinessAsync(accepted, cancellationToken).ConfigureAwait(false);
        if (!await CliCompositionRunSupport.CheckReadinessAsync(readiness, build, accepted.WorkflowId, error).ConfigureAwait(false))
        {
            return CompositionFailed;
        }

        if (!CliBundleOptions.TryCreateIntent(services.OutputNaming, accepted, options.Values, error,
                out CompositionOutputBundleIntent? bundle,
                additionalDeliveryKind: bundleBuild ? additionalDeliveryKind : null,
                preparedProposal: bundleBuild ? proposal : null, defaultParentDirectory: target.OutputDirectory))
        {
            return UsageError;
        }

        string? additionalPath = additionalName is null ? null : ProtectedPathGuard.CombineFullPath(target.OutputDirectory, additionalName);
        return await CliCompositionRunSupport.ExecuteAsync(services, accepted, slotPaths, options, build,
            target, bundle, bindings, output, error, cancellationToken, readiness, additionalPath).ConfigureAwait(false);
    }

    private static bool TryCreateSlotPaths(
        IEnumerable<string> requiredAddressSpaceIds,
        ParsedCliOptions options,
        TextWriter error,
        Dictionary<string, string> paths)
    {
        HashSet<string> requiredAddressSpaces = [.. requiredAddressSpaceIds];
        if (options.Values.ContainsKey("--ldc"))
        {
            _ = requiredAddressSpaces.Add(CompositionAddressSpaceIds.LdcInput);
        }
        foreach (string addressSpaceId in requiredAddressSpaces.Order(StringComparer.Ordinal))
        {
            if (!InputOptionsByAddressSpace.TryGetValue(addressSpaceId, out string? optionName))
            {
                error.WriteLine($"error: AB Merge profile requires unsupported address space '{addressSpaceId}'");
                return false;
            }

            if (!options.Values.TryGetValue(optionName, out string? path))
            {
                error.WriteLine($"error: {optionName} is required for address space '{addressSpaceId}'");
                return false;
            }

            paths.Add(addressSpaceId, Path.GetFullPath(path));
        }

        foreach ((string addressSpaceId, string optionName) in InputOptionsByAddressSpace)
        {
            if (options.Values.ContainsKey(optionName) && !requiredAddressSpaces.Contains(addressSpaceId))
            {
                error.WriteLine($"error: {optionName} is not used by this profile");
                return false;
            }
        }

        return true;
    }

    private static bool ValidateTopology(IReadOnlyList<CapabilityTopologyChoice> choices, string? token, TextWriter error)
    {
        if (choices.Count == 0)
        {
            if (token is null)
            {
                return true;
            }
            error.WriteLine("error: --ab-topology is not used by this AB Merge profile");
            return false;
        }
        if (token is null)
        {
            error.WriteLine("error: --ab-topology is required; use single or cascade");
            return false;
        }
        if (!choices.Any(choice => StringComparer.OrdinalIgnoreCase.Equals(choice.Token, token.Trim())))
        {
            error.WriteLine("error: --ab-topology must be single or cascade");
            return false;
        }
        return true;
    }
}
