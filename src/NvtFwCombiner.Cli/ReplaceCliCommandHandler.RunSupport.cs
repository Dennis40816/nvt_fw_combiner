using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static bool TryResolveIc(
        ICompositionCapabilityExperience capabilities,
        string selector,
        [NotNullWhen(true)] out string? icId)
    {
        string normalized = selector.Trim();
        icId = capabilities.GetIcIds().FirstOrDefault(candidate =>
            string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(CliCompositionRunSupport.GetIcNumber(candidate), normalized, StringComparison.OrdinalIgnoreCase));
        return icId is not null;
    }

    private static InputArtifactBinding[] CreateBindings(IReadOnlyDictionary<string, string> slotPaths)
    {
        return [
            .. slotPaths
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new InputArtifactBinding(
                    pair.Key == CompositionSlotIds.ReplaceBase ? CompositionAddressSpaceIds.ReferenceBase : pair.Key,
                    pair.Key,
                    pair.Value)),
        ];
    }

    private static async Task<int> CompleteReplaceRunAsync(
        string action,
        string icId,
        string workflowId,
        ParsedCliOptions options,
        IReadOnlyDictionary<string, string> protectedInputPaths,
        string defaultOutputFileName,
        CompositionOutputBundleIntent? outputBundle,
        ICompositionExecution execution,
        ActiveSessionSnapshot acceptedSession,
        CapabilityActionReadinessSnapshot? readiness,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        InputArtifactBinding[] bindings = CreateBindings(protectedInputPaths);
        CliOutputTarget outputTarget = CliCompositionRunSupport.ResolveOutputTarget(
            options.Values.GetValueOrDefault("--output"),
            defaultOutputFileName);
        bool build = action == "build";
        bool bundleBuild = outputBundle is not null;
        bool hasExplicitOutput = options.Values.ContainsKey("--output");
        if (build && !bundleBuild)
        {
            _ = CliCompositionRunSupport.EnsureOutputDoesNotAliasInputs(outputTarget, bindings);
        }

        CliCompositionRunSupport.EnsureReportDoesNotAliasProtectedPaths(
            options.Values.GetValueOrDefault("--report"),
            bindings,
            outputTarget,
            build && !bundleBuild);

        string? outputPath = build && !bundleBuild && hasExplicitOutput
            ? outputTarget.FullPath
            : null;
        string? automaticOutputDirectory = build && !bundleBuild && !hasExplicitOutput
            ? outputTarget.OutputDirectory
            : null;
        CompositionRunResult result;
        try
        {
            result = await execution.ExecuteAsync(
                    new AcceptedCompositionExecutionRequest(acceptedSession, build, outputPath,
                        automaticOutputDirectory: automaticOutputDirectory, actionReadiness: readiness, outputBundle: outputBundle),
                    new CompositionRunProgressFeed(),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (CompositionPreRunRefusalException refusal)
        {
            await CliCompositionRunSupport.PrintIssuesAsync(error, refusal.Issues).ConfigureAwait(false);
            return CompositionFailed;
        }

        string? reportPath = options.Values.GetValueOrDefault("--report");
        await CliCompositionRunSupport.WriteReportJsonAsync(
                result,
                reportPath,
                path => ProtectedPathGuard.EnsureDoesNotAlias(
                    Path.GetFullPath(path),
                    "Report path",
                    ProtectedPathGuard.CreateProtectedPaths(bindings, outputPath),
                    nameof(reportPath)),
                () => PrintCompositionRunResultAsync(result, icId, workflowId, output, error),
                output,
                error,
                cancellationToken)
            .ConfigureAwait(false);
        return result.Succeeded ? Success : CompositionFailed;
    }

}
