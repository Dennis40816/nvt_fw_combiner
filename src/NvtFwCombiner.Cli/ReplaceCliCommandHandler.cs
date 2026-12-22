using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Cli.CliApplication;

namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private const int UsageError = CliApplication.UsageError;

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
        (ParsedCliOptions? options, int exitCode) = await CliOptionParser.ParseCommandAsync(
            ExperienceIds.CtrlRamReplace, args, ["--ic-num", "--base", .. CtrlRamChoiceOptions],
            ["--ctrlram"], [], output, error).ConfigureAwait(false);
        if (options is null)
        {
            return exitCode;
        }
        if (!options.RequireOption("--profile", error, out string? selector))
        {
            return UsageError;
        }

        string? icId = ResolveIc(services.Capabilities.GetIcIds(), selector);
        return icId is null
            ? await UnknownReplaceProfileAsync(ExperienceIds.CtrlRamReplace, selector, error).ConfigureAwait(false)
            : await RunCtrlRamReplaceAsync(services, localFiles, args[0] == "build", icId, options, output, error,
                cancellationToken).ConfigureAwait(false);
    }
}
