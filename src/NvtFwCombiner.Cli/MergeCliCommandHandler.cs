using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    private const int Success = 0;
    private const int CompositionFailed = 1;
    private const int UsageError = 64;
    internal static async Task<int> RunAsync(
        CliCompositionServices services,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (args.Length == 0 || args[0] is "--help")
        {
            await WriteUsageAsync(output).ConfigureAwait(false);
            return args.Length == 0 ? UsageError : Success;
        }

        string action = args[0];
        if (action is not ("preview" or "build"))
        {
            await error.WriteLineAsync($"error: unknown general-merge command '{action}'").ConfigureAwait(false);
            return UsageError;
        }

        string[] valueOptions = action == "build"
            ? ["--profile", "--size", "--fill", "--mapping", "--rule", "--slot", "--output", "--report", CliBundleOptions.ParentOption, CliBundleOptions.NameOption]
            : ["--profile", "--size", "--fill", "--mapping", "--rule", "--slot", "--report", CliBundleOptions.ParentOption, CliBundleOptions.NameOption];
        if (!CliOptionParser.TryParse(
                args[1..],
                valueOptions,
                ["--mapping", "--slot"],
                [],
                error,
                out ParsedCliOptions options,
                allowUnrecognizedOptionValues: true))
        {
            return UsageError;
        }

        if (!CliBundleOptions.TryValidateCombination(action, options.Values, error))
        {
            return UsageError;
        }

        if (!RequireOption(options, "--profile", error, out string? profileSelector))
        {
            return UsageError;
        }

        if (!TryResolveIc(
                services.Capabilities,
                profileSelector,
                out string? icId))
        {
            await error.WriteLineAsync($"error: General Merge profile '{profileSelector}' is not available").ConfigureAwait(false);
            return UsageError;
        }

        bool usesSavedRule = options.Values.ContainsKey("--rule");
        if (usesSavedRule && options.Values.ContainsKey("--size"))
        {
            await error.WriteLineAsync(
                "error: --size cannot override a saved-rule initializer")
                .ConfigureAwait(false);
            return UsageError;
        }

        if (usesSavedRule && options.Values.ContainsKey("--fill"))
        {
            await error.WriteLineAsync(
                "error: --fill cannot override a saved-rule initializer")
                .ConfigureAwait(false);
            return UsageError;
        }

        if (!TryCreateGeneralMergeDraft(
                options,
                services.SavedRuleAuthoring,
                icId,
                error,
                out GeneralMergeDraftState? draft,
                out GeneralSavedRuleResourcePolicy? savedRulePolicy))
        {
            return UsageError;
        }
        if (savedRulePolicy is not null)
        {
            draft = new GeneralMergeDraftState(
                draft!.OutputInitializer,
                draft.Mappings.WithSavedRuleResourcePolicy(savedRulePolicy));
        }

        bool bundleBuild = CliBundleOptions.IsEnabled(options.Values);
        bool hasExplicitOutput = options.Values.ContainsKey("--output");
        CliOutputTarget outputTarget = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"),
            GeneralMergeAuthoringUseCase.GetDefaultOutputFileName(icId));
        string? outputPath = action == "build" && hasExplicitOutput
            ? outputTarget.FullPath
            : null;
        List<ProtectedPathGuard.ProtectedPath> protectedPaths =
        [
            .. draft.Mappings.Rows.Select(mapping => new ProtectedPathGuard.ProtectedPath(
                Path.GetFullPath(mapping.Source.Reference),
                $"input mapping '{mapping.MappingId}'")),
        ];
        if (options.Values.TryGetValue("--rule", out string? savedRulePath))
        {
            protectedPaths.Add(new ProtectedPathGuard.ProtectedPath(
                Path.GetFullPath(savedRulePath),
                "saved-rule input"));
        }

        if (action == "build" && !bundleBuild)
        {
            ProtectedPathGuard.EnsureDoesNotAlias(
                outputTarget.FullPath,
                "Output path",
                protectedPaths,
                "--output");
        }

        if (options.Values.TryGetValue("--report", out string? reportPath))
        {
            ProtectedPathGuard.EnsureDoesNotAlias(
                reportPath,
                "Report path",
                action == "build" && !bundleBuild
                    ? [.. protectedPaths, new ProtectedPathGuard.ProtectedPath(outputTarget.FullPath, "built firmware output")]
                    : protectedPaths,
                "--report");
        }

        var session = new AuthoringSessionState(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared =
            await services.GeneralAuthoring.PrepareMergeSessionAsync(
                    session,
                    icId,
                    draft!,
                    cancellationToken)
                .ConfigureAwait(false);
        if (!prepared.Succeeded)
        {
            await PrintPreparationIssuesAsync(prepared.Issues, error).ConfigureAwait(false);
            return CompositionFailed;
        }

        if (!CliBundleOptions.TryCreateIntent(
                services.OutputNaming,
                prepared.AcceptedSession!,
                options.Values,
                error,
                out CompositionOutputBundleIntent? outputBundle))
        {
            return UsageError;
        }

        CompositionRunResult result;
        try
        {
            result = await services.Execution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(
                    prepared.AcceptedSession!,
                    new Dictionary<string, string>(StringComparer.Ordinal),
                    action == "build",
                    outputPath: bundleBuild ? null : outputPath,
                    automaticOutputDirectory:
                        action == "build" && !hasExplicitOutput && !bundleBuild
                            ? outputTarget.OutputDirectory
                            : null,
                    reportPath: action == "build"
                        ? options.Values.GetValueOrDefault("--report")
                        : null,
                    outputBundle: outputBundle),
                new CompositionRunProgressFeed(),
                cancellationToken).ConfigureAwait(false);
        }
        catch (CompositionPreRunRefusalException refusal)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, refusal.Issues).ConfigureAwait(false);
            return CompositionFailed;
        }
        bool reportWritten = options.Values.TryGetValue("--report", out string? requestedReportPath);
        await CliCompositionRunSupport.WriteReportJsonAsync(
                result,
                requestedReportPath,
                ensureReportPathAllowed: null,
                () => PrintResultAsync(result, icId, output, error, reportWritten),
                output,
                error,
                cancellationToken)
            .ConfigureAwait(false);
        return result.Succeeded ? Success : CompositionFailed;
    }
}
