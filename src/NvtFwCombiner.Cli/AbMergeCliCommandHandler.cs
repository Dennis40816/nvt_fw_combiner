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
        (ParsedCliOptions? options, int exitCode) = await CliOptionParser.ParseCommandAsync(
            ExperienceIds.AbMerge, args, [.. InputOptionsByAddressSpace.Values, "--ab-topology", DpModeOption, "--fill"], [],
            [IncludeAFlashCodeOption, DummyAcknowledgementOption, LooseFilesOption], output, error).ConfigureAwait(false);
        if (options is null)
        {
            return exitCode;
        }

        if (!TryParseDpMode(options, error, out AbMergeDpMode dpMode) ||
            !CliBundleOptions.TryValidateCombination(args[0], options.Values, error))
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

        if (!options.TryResolveOutputFillByte(error, out byte outputFillByte))
        {
            return UsageError;
        }
        if (dpMode == AbMergeDpMode.Dummy && !options.Flags.Contains(DummyAcknowledgementOption))
        {
            await error.WriteLineAsync(
                $"error: {DummyAcknowledgementOption} is required to confirm that 0x{outputFillByte:X2} replaces every non-TP output")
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

        // LDC is optional, so ask the profile whether it has that input before selecting it.
        if (options.Values.ContainsKey("--ldc") && !services.AbMergeAuthoring.GetAuthoringSnapshot(
                icId, topology, [], new Dictionary<string, FileStamp>(StringComparer.Ordinal),
                new AuthoringRevision(1), dpMode: dpMode)
            .Slots.Any(static slot => slot.SlotId == CompositionAddressSpaceIds.LdcInput))
        {
            await error.WriteLineAsync("error: --ldc is not used by this profile").ConfigureAwait(false);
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
            inputs = await CliFixedWorkflowInputReader.ReadAsync(
                localFiles, selection, slotPaths, null, cancellationToken).ConfigureAwait(false);
        }
        catch (CliFixedWorkflowInputReadException exception)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [exception.ToIssue()]).ConfigureAwait(false);
            return SoftwareError;
        }

        IReadOnlyList<string> choices = services.Capabilities.GetSelectorPublication().AbMergeIcIds;
        foreach (CompiledAuthoringSelectedInput input in inputs.DistinctBy(
            static selected => selected.SelectedPathHint, StringComparer.Ordinal))
        {
            (string? hintedIc, FirmwareIcHintSource source) = FirmwareInspectionSnapshot.DetectIcHint(
                input.SelectedPathHint, input.Bytes.GetValueOrDefault().Span);
            if (FirmwareInspectionSnapshot.IsIcMismatch(hintedIc, source, icId, choices, services.Capabilities))
            {
                string origin = source == FirmwareIcHintSource.PrintableHeader ? "BIN header" : "File name";
                await error.WriteLineAsync(
                    $"{origin} suggests {hintedIc}.{error.NewLine}" +
                    $"{Path.GetFileName(input.SelectedPathHint)} was selected for {icId}.{error.NewLine}" +
                    "Check the input and --profile before using the output.").ConfigureAwait(false);
            }
        }

        CompiledAuthoringSessionPreparation prepared = await services.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge) { OutputFillByte = outputFillByte }, icId, topology, inputs, dpMode, cancellationToken).ConfigureAwait(false);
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

        (CompositionOutputBundleProposal? proposal, CompositionRefusal? refusal) =
            build ? services.OutputNaming.ResolveAcceptedBundleProposal(accepted) : (null, null);
        if (refusal is not null)
        {
            await error.WriteLineAsync($"error: {refusal.Message}").ConfigureAwait(false);
            return CompositionFailed;
        }

        bool bundleBuild = explicitBundle || (!loose && proposal?.DefaultBundleEnabled == true);
        if (bundleBuild && options.Values.ContainsKey("--output"))
        {
            await error.WriteLineAsync($"error: --output requires {LooseFilesOption} for this delivery").ConfigureAwait(false);
            return UsageError;
        }

        if (includeA && proposal?.AbAFlashCode?.UnavailableReason is { } unavailable)
        {
            await error.WriteLineAsync($"error: {unavailable.Code}: {unavailable.Message}").ConfigureAwait(false);
            return UsageError;
        }

        if (includeA && !bundleBuild && !loose)
        {
            await error.WriteLineAsync($"error: {IncludeAFlashCodeOption} requires bundle or loose-file delivery").ConfigureAwait(false);
            return UsageError;
        }

        string? additionalDeliveryKind = includeA ? CompiledAdditionalDelivery.AbAFlashCodeKind : null;
        string? additionalName = includeA && loose ? proposal!.AbAFlashCode!.Delivery!.SuggestedFileName : null;

        CliOutputTarget target = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"), profile.DefaultOutputFileName);
        if (build && !bundleBuild && !options.Values.ContainsKey("--output"))
        {
            target = target with { FileName = proposal!.OutputPreparation.OutputName.FileName };
        }
        InputArtifactBinding[] bindings = CliCompositionRunSupport.CheckFixedPaths(
            accepted, slotPaths, target, build && !bundleBuild, options.Values.GetValueOrDefault("--report"));
        if (dpMode == AbMergeDpMode.Dummy && outputFillByte != GeneralMergeOutputInitializer.DefaultFillByte)
        {
            await error.WriteLineAsync(
                $"Dummy DP uses a custom fill outside the TP regions.{error.NewLine}" +
                $"--fill 0x{outputFillByte:X2}{error.NewLine}" +
                "Check the fill before using the output.").ConfigureAwait(false);
        }
        CapabilityActionReadinessSnapshot? readiness = await services.AbMergeAuthoring
            .GetActionReadinessAsync(accepted, cancellationToken).ConfigureAwait(false);
        if (CliCompositionRunSupport.ActionBlocker(readiness, build, ExperienceIds.AbMerge,
                "AB Merge action readiness is unavailable for the accepted publication.") is { } blocker)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [blocker]).ConfigureAwait(false);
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
        return await CliCompositionRunSupport.ExecuteAsync(services, accepted, options, build,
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

    private static bool ValidateTopology(
        IReadOnlyList<CapabilityTopologyChoice> choices, string? token, TextWriter error)
    {
        return (choices.Count, token) switch
        {
            (0, null) => true,
            (0, _) =>
                CliOptionParser.Fail(error, "--ab-topology is not used by this AB Merge profile"),
            (_, null) =>
                CliOptionParser.Fail(error, "--ab-topology is required; use single or cascade"),
            (_, string value) when choices.Any(choice =>
                StringComparer.OrdinalIgnoreCase.Equals(choice.Token, value.Trim())) => true,
            _ => CliOptionParser.Fail(error, "--ab-topology must be single or cascade"),
        };
    }
}
