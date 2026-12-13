namespace NvtFwCombiner.Cli;

internal static partial class AbMergeCliCommandHandler
{
    private static async Task WriteUsageAsync(TextWriter output)
    {
        await output.WriteLineAsync("Usage:").ConfigureAwait(false);
        await CliApplication.WriteAbDummyOptionsUsageAsync(output).ConfigureAwait(false);
    }
}
