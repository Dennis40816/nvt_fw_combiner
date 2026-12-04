using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private const int Success = 0;
    private const int CompositionFailed = 1;
    private const int UsageError = 64;

    internal static async Task<int> RunAsync(
        CliCompositionServices services,
        ILocalFileStore localFiles,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(localFiles);
        if (args.Length == 0 || args[0] is "--help")
        {
            await WriteUsageAsync(output).ConfigureAwait(false);
            return args.Length == 0 ? UsageError : Success;
        }

        string action = args[0];
        if (action is not ("preview" or "build"))
        {
            await error.WriteLineAsync($"error: unknown {ExperienceIds.CtrlRamReplace} command '{action}'").ConfigureAwait(false);
            return UsageError;
        }

        List<string> valueOptions =
        [
            "--profile",
            "--ic-num",
            "--base",
            "--output",
            "--report",
            "--ctrlram",
            CliBundleOptions.ParentOption,
            CliBundleOptions.NameOption,
            .. CtrlRamChoiceOptions,
        ];
        if (!CliOptionParser.TryParse(
                args[1..],
                valueOptions,
                ["--ctrlram"],
                [],
                error,
                out ParsedCliOptions options))
        {
            return UsageError;
        }

        string? profileSelector = await CliCompositionRunSupport.GetProfileSelectorAsync(
                action, options.Values, error)
            .ConfigureAwait(false);
        if (profileSelector is null)
        {
            return UsageError;
        }

        if (!TryResolveIc(services.Capabilities, profileSelector, out string? icId))
        {
            return await UnknownReplaceProfileAsync(ExperienceIds.CtrlRamReplace, profileSelector, error)
                .ConfigureAwait(false);
        }

        int exitCode = await RunCtrlRamReplaceAsync(
                services,
                localFiles,
                action,
                icId,
                options,
                output,
                error,
                cancellationToken)
            .ConfigureAwait(false);
        return exitCode;
    }
}
