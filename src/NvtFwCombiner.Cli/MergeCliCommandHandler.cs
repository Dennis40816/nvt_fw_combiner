using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    internal const string AllowGlobalScriptsOption = "--allow-global-scripts";
    internal const string AllowScriptLengthChangeOption = "--allow-script-length-change";
    internal const string SkipGlobalScriptOption = "--skip-global-script";

    internal static async Task<int> RunAsync(
        CliCompositionServices services,
        IUserScriptRunPreparation scriptPreparation,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        (ParsedCliOptions? options, int exitCode) = await CliOptionParser.ParseCommandAsync(
            ExperienceIds.GeneralMerge, args, ["--size", "--fill"],
            args.FirstOrDefault() == "build" ? ["--mapping", SkipGlobalScriptOption] : ["--mapping"],
            args.FirstOrDefault() == "build" ? [AllowGlobalScriptsOption, AllowScriptLengthChangeOption] : [],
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
            await error.WriteLineAsync($"error: Customized Merge profile '{profileSelector}' is not available").ConfigureAwait(false);
            return UsageError;
        }

        return !TryCreateGeneralMergeDraft(services.GeneralAuthoring, options, error, out GeneralMergeDraftState? draft)
            ? UsageError
            : await ExecuteDraftAsync(services, scriptPreparation, icId, draft, options, args[0] == "build", rulePath: null,
                ruleSkips: [], output, error, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<int> ExecuteDraftAsync(
        CliCompositionServices services, IUserScriptRunPreparation scriptPreparation, string icId,
        GeneralMergeDraftState draft,
        ParsedCliOptions options, bool build, string? rulePath, ImmutableArray<UserScriptIdentity> ruleSkips,
        TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        UserScriptRunPreparationRequest? scripts = null;
        if (build)
        {
            if (!TryReadSkippedScripts(options, error, out List<UserScriptIdentity> skipped))
            {
                return UsageError;
            }
            UserScriptRunPreparationRequest request = new(skippedScripts: skipped, ruleSkips: ruleSkips);
            UserScriptRunPreparationResult preparation = await scriptPreparation.PrepareRunAsync(
                request, cancellationToken).ConfigureAwait(false);
            // The catalog reports a cancellation as unavailable.
            cancellationToken.ThrowIfCancellationRequested();
            if (preparation is UserScriptRunPreparationResult.Refused refused)
            {
                await CliCompositionRunSupport.PrintIssuesAsync(error, [new CompositionIssue(
                    CompositionRunIssueCodes.ScriptPreparationRequired, $"Global script preparation failed: {refused.Failure}.")])
                    .ConfigureAwait(false);
                return CompositionFailed;
            }
            UserScriptRunPreparation scriptPlan = preparation.Prepared!;
            if (await ReportUnmatchedSkipAsync(skipped, scriptPlan.Globals, error).ConfigureAwait(false))
            {
                return UsageError;
            }
            if (scriptPlan.FirstChangedScript is { } changed)
            {
                await error.WriteLineAsync(
                    $"error: The rule skips global script '{changed.Name}', but its content here has changed (SHA-256 {changed.Sha256}). " +
                    "Open the rule in the app, choose the script in Build settings and save the rule.").ConfigureAwait(false);
                return CompositionFailed;
            }
            if (preparation is UserScriptRunPreparationResult.ConfirmationRequired confirmation)
            {
                if (!options.Flags.Contains(AllowGlobalScriptsOption))
                {
                    await CliCompositionRunSupport.PrintIssuesAsync(error,
                        [.. confirmation.Confirmation.Confirmations.Select(item => new CompositionIssue(item.Code,
                            $"Global script '{item.Subject}' (SHA-256 {item.Sha256}) requires {AllowGlobalScriptsOption} for this invocation."))])
                        .ConfigureAwait(false);
                    return CompositionFailed;
                }
                scripts = new(confirmation.Preparation.Revision, confirmation.Confirmation.Confirmations.Select(static item => item.Sha256!),
                    request.SkippedScripts);
            }
            else if (preparation is UserScriptRunPreparationResult.Ready ready && !scriptPlan.Globals.IsEmpty)
            {
                scripts = new(ready.Preparation.Revision, skippedScripts: request.SkippedScripts);
            }
        }
        CliOutputTarget outputTarget = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"), GeneralMergeAuthoringUseCase.GetDefaultOutputFileName(icId));
        List<ProtectedPathGuard.ProtectedPath> protectedPaths =
        [
            .. draft.Mappings.Rows.Select(mapping => new ProtectedPathGuard.ProtectedPath(
                Path.GetFullPath(mapping.SourceReference),
                $"input mapping '{mapping.MappingId}'")),
        ];
        if (rulePath is not null)
        {
            protectedPaths.Add(new(ProtectedPathGuard.CombineFullPath(".", rulePath), "input Saved Rule"));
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
                    draft,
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
            options, build, outputTarget, bundle, bindings: null,
            output, error, cancellationToken, scripts: scripts).ConfigureAwait(false);
    }
}
