using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    internal static async Task<int> RunAsync(
        CliCompositionServices services,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        (ParsedCliOptions? options, int exitCode) = await CliOptionParser.ParseCommandAsync(
            ExperienceIds.GeneralMerge, args, ["--size", "--fill", "--rule"], ["--mapping", "--slot"], [],
            output, error).ConfigureAwait(false);
        if (options is null)
        {
            return exitCode;
        }
        if (!options.RequireOption("--profile", error, out string? profileSelector, allowBlank: false))
        {
            return UsageError;
        }

        string? icId = ResolveIc(services.Capabilities.GetIcIds(), profileSelector);
        if (icId is null)
        {
            await error.WriteLineAsync($"error: General Merge profile '{profileSelector}' is not available").ConfigureAwait(false);
            return UsageError;
        }

        if (options.Values.ContainsKey("--rule"))
        {
            foreach (string option in new[] { "--size", "--fill" })
            {
                if (options.Values.ContainsKey(option))
                {
                    await error.WriteLineAsync($"error: {option} cannot override a saved-rule initializer").ConfigureAwait(false);
                    return UsageError;
                }
            }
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

        bool build = args[0] == "build";
        CliOutputTarget outputTarget = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"), GeneralMergeAuthoringUseCase.GetDefaultOutputFileName(icId));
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

        bool outputIdentityVerified = build && !CliBundleOptions.IsEnabled(options.Values) &&
            CliCompositionRunSupport.EnsureOutputDoesNotAlias(
                outputTarget,
                protectedPaths,
                "--output");

        if (options.Values.TryGetValue("--report", out string? reportPath))
        {
            ProtectedPathGuard.EnsureDoesNotAlias(
                reportPath,
                "Report path",
                outputIdentityVerified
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
            await PrintFailureAsync(prepared.Issues, error).ConfigureAwait(false);
            return CompositionFailed;
        }

        return !CliBundleOptions.TryCreateIntent(services.OutputNaming, prepared.AcceptedSession!, options.Values, error,
                out CompositionOutputBundleIntent? bundle)
            ? UsageError
            : await CliCompositionRunSupport.ExecuteAsync(services, prepared.AcceptedSession!,
            new Dictionary<string, string>(StringComparer.Ordinal), options, build, outputTarget, bundle, bindings: null,
            output, error, cancellationToken).ConfigureAwait(false);
    }
}
