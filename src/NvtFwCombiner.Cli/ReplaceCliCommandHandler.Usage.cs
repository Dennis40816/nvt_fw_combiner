namespace NvtFwCombiner.Cli;

internal static partial class ReplaceCliCommandHandler
{
    private static async Task WriteUsageAsync(TextWriter output)
    {
        await output.WriteLineAsync("Usage:").ConfigureAwait(false);
        await output.WriteLineAsync("  nvt_fw_combiner ctrlram-replace preview --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--bank <a|b|both>] [--report <path>]").ConfigureAwait(false);
        await output.WriteLineAsync("  nvt_fw_combiner ctrlram-replace build --profile <ic> --ic-num <value> --base <path> --ctrlram <slot-id=path> [--ctrlram <slot-id=path> ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--bank <a|b|both>] [firmware-version options] [--report <path>]").ConfigureAwait(false);
        await CliApplication.WriteCtrlRamChoiceOptionsUsageAsync(output).ConfigureAwait(false);
    }
}
