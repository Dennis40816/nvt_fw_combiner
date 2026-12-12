using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

public static partial class CliApplication
{
    private static readonly Dictionary<string, string> InputOptionsByAddressSpace =
        new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpInput] = "--dp",
            [CompositionAddressSpaceIds.TpInput] = "--tp",
            [CompositionAddressSpaceIds.LdcInput] = "--ldc",
        };

    internal static async Task<int> RunStandardMergeAsync(
        CliCompositionServices services,
        ILocalFileStore localFiles,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        (ParsedCliOptions? options, int exitCode) = await CliOptionParser.ParseCommandAsync(
            ExperienceIds.StandardMerge, args, InputOptionsByAddressSpace.Values, [], [], output, error).ConfigureAwait(false);
        if (options is null)
        {
            return exitCode;
        }
        if (!options.RequireOption("--profile", error, out string? selector))
        {
            return UsageError;
        }

        CapabilityProfileSummary? profile = FindProfile(services.Capabilities.GetStandardMergeProfileSummaries(), selector);
        if (profile is null)
        {
            await error.WriteLineAsync($"error: unknown standard merge profile '{selector}'").ConfigureAwait(false);
            return UsageError;
        }

        string icId = profile.IcId;
        var revision = new AuthoringRevision(1);
        var stamps = new Dictionary<string, FileStamp>(StringComparer.Ordinal);
        if (!profile.CompileSucceeded && !profile.DeclarationReady)
        {
            CompiledAuthoringSelectionSnapshot unavailable = services.StandardMergeAuthoring.GetAuthoringSnapshot(
                icId, [], stamps, revision);
            await CliCompositionRunSupport.PrintIssuesAsync(error, unavailable.Issues).ConfigureAwait(false);
            return SoftwareError;
        }

        IReadOnlyList<string> available = services.StandardMergeAuthoring.GetInputAddressSpaces(icId);
        foreach ((string space, string option) in InputOptionsByAddressSpace)
        {
            if (options.Values.ContainsKey(option) && !available.Contains(space, StringComparer.Ordinal))
            {
                await error.WriteLineAsync($"error: {option} is not used by this profile").ConfigureAwait(false);
                return UsageError;
            }
        }

        var slotPaths = InputOptionsByAddressSpace
            .Where(pair => options.Values.ContainsKey(pair.Value))
            .ToDictionary(static pair => pair.Key, pair => Path.GetFullPath(options.Values[pair.Value]), StringComparer.Ordinal);
        if (!slotPaths.ContainsKey(CompositionAddressSpaceIds.DpInput))
        {
            return MissingInput(CompositionAddressSpaceIds.DpInput, error);
        }

        var inputs = new List<CompiledAuthoringSelectedInput>();
        try
        {
            string[] slots = [.. slotPaths.Keys];
            CompiledAuthoringSelectionSnapshot selection = services.StandardMergeAuthoring.GetAuthoringSnapshot(
                icId, slots, stamps, revision);
            ResolvedCapability? capability = selection.Catalog.Routes.SingleOrDefault()?.ExactCapability;
            Dictionary<string, string> remaining = slotPaths;
            if (capability is null)
            {
                remaining = new Dictionary<string, string>(slotPaths, StringComparer.Ordinal);
                string prerequisite = services.StandardMergeAuthoring.GetCapturedSelectionSlotId(icId);
                if (!remaining.Remove(prerequisite, out string? path))
                {
                    return MissingInput(prerequisite, error);
                }

                byte[] bytes = await CliFixedWorkflowInputReader.ReadSlotAsync(
                    localFiles, prerequisite, path, cancellationToken).ConfigureAwait(false);
                selection = profile.DeclarationReady && !profile.CompileSucceeded
                    ? services.StandardMergeAuthoring.ResolveCapturedDpSelection(icId, bytes, slots, revision)
                    : services.StandardMergeAuthoring.GetAuthoringSnapshot(icId, slots,
                        new Dictionary<string, FileStamp>(StringComparer.Ordinal) { [prerequisite] = FileStamp.FromBytes(bytes) },
                        revision);

                capability = selection.Catalog.Routes.SingleOrDefault()?.ExactCapability;
                if (capability is null)
                {
                    await CliCompositionRunSupport.PrintIssuesAsync(error, selection.Issues).ConfigureAwait(false);
                    return SoftwareError;
                }

                long limit = CompiledInputArtifactInspectionService.ResolveMaximumContentReadBytes(
                    capability.CompiledComposition, prerequisite);
                if (bytes.LongLength > limit)
                {
                    throw new CliFixedWorkflowInputReadException(prerequisite,
                        new LocalFileTooLargeException($"File length {bytes.LongLength} exceeds the {limit}-byte limit."));
                }
                inputs.Add(new(prerequisite, path, bytes));
            }

            inputs.AddRange(await CliFixedWorkflowInputReader.ReadAsync(
                localFiles, capability.CompiledComposition, remaining, cancellationToken).ConfigureAwait(false));
        }
        catch (CliFixedWorkflowInputReadException exception)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, [exception.ToIssue(icId)]).ConfigureAwait(false);
            return SoftwareError;
        }

        CompiledAuthoringSessionPreparation prepared = services.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), icId, inputs);
        CompiledComposition? composition = prepared.Snapshot?.ExactCapability?.CompiledComposition;
        string? missing = composition?.Plan.RequiredInputAddressSpaceIds.FirstOrDefault(id => !slotPaths.ContainsKey(id));
        if (missing is not null)
        {
            return MissingInput(missing, error);
        }
        if (!prepared.Succeeded || composition is null)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, CreateStandardMergePreparationIssues(prepared))
                .ConfigureAwait(false);
            return SoftwareError;
        }

        bool build = args[0] == "build";
        ActiveSessionSnapshot accepted = prepared.Snapshot!;
        if (!CliBundleOptions.TryCreateIntent(services.OutputNaming, accepted, options.Values, error,
                out CompositionOutputBundleIntent? bundle))
        {
            return UsageError;
        }

        CliOutputTarget target = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"), composition.V2Details.OutputNamingRequirement.FileNameTemplate);
        if (build && bundle is null && !options.Values.ContainsKey("--output"))
        {
            try
            {
                CompositionOutputPreparation preparation = await services.OutputNaming
                    .PrepareAutomaticOutputAsync(accepted, cancellationToken).ConfigureAwait(false);
                target = target with { FileName = preparation.OutputName.FileName };
            }
            catch (InvalidOperationException)
            {
                // Execution repeats admission and reports the typed failure without committing.
            }
        }

        InputArtifactBinding[] bindings = CliCompositionRunSupport.CheckFixedPaths(
            accepted, slotPaths, target, build && bundle is null, options.Values.GetValueOrDefault("--report"));
        return await CliCompositionRunSupport.ExecuteAsync(services, accepted, slotPaths, options, build,
            target, bundle, bindings, output, error, cancellationToken).ConfigureAwait(false);
    }

    private static int MissingInput(string space, TextWriter error)
    {
        string option = InputOptionsByAddressSpace.GetValueOrDefault(space, space);
        error.WriteLine($"error: {option} is required for address space '{space}'");
        return UsageError;
    }

    private static IReadOnlyList<CompositionIssue> CreateStandardMergePreparationIssues(
        CompiledAuthoringSessionPreparation prepared)
    {
        InputSelectionMemberReadiness[] readiness =
        [
            .. prepared.Selection.Slots.Where(static member => member.IssueCode is not null),
        ];
        return readiness.Length != 0
            ?
            [
                .. readiness.Select(static member => new CompositionIssue(
                    member.IssueCode!,
                    member.Reason ?? "Standard Merge selection is not ready.")),
            ]
            : prepared.Issues.Count != 0
                ? prepared.Issues
                : [new CompositionIssue(
                    prepared.SessionIssue?.Code ?? AuthoringSessionIssueCodes.StaleInspection,
                    prepared.SessionIssue?.Message ??
                        "Standard Merge preparation did not produce one accepted session.")];
    }
}
