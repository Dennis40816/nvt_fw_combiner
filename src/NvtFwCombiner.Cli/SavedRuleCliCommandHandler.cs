using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class SavedRuleCliCommandHandler
{
    private const int Success = 0;
    private const int CompositionFailed = 1;
    private const int UsageError = 64;

    public static async Task<int> RunAsync(
        ISavedRuleAuthoring authoring,
        string[] args,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        if (args.Length == 0 || args[0] is "--help")
        {
            await CliApplication.WriteUsageAsync(output, "saved-rule").ConfigureAwait(false);
            return args.Length == 0 ? UsageError : Success;
        }

        string action = args[0];
        if (action is not ("validate" or "mappings"))
        {
            await error.WriteLineAsync($"error: unknown saved-rule command '{action}'").ConfigureAwait(false);
            return UsageError;
        }

        if (args.Length != 2)
        {
            await error.WriteLineAsync($"error: saved-rule {action} expects exactly one JSON file path").ConfigureAwait(false);
            return UsageError;
        }

        return await RunV2Async(authoring, action, args[1], output, error).ConfigureAwait(false);
    }

    private static async Task PrintMappingsAsync(
        GeneralMappingDraftState draft,
        TextWriter output)
    {
        await output.WriteLineAsync("Mapping rows:").ConfigureAwait(false);
        foreach (GeneralMappingDraftRow row in draft.Rows)
        {
            await output.WriteLineAsync(
                    $"  {row.MappingId}: {row.Source.Reference} {CliCompositionRunSupport.FormatRange(row.SourceRange)} -> {row.TargetAddressSpaceId} {CliCompositionRunSupport.FormatRange(row.TargetRange)}")
                .ConfigureAwait(false);
        }

        await output.WriteLineAsync("CLI mapping fragments:").ConfigureAwait(false);
        foreach (GeneralMappingDraftRow row in draft.Rows)
        {
            string fragment = row.OperationKind switch
            {
                ExplicitMappingOperationKind.CopyRange => string.Create(CultureInfo.InvariantCulture,
                    $"--mapping 0x{row.SourceRange.Start:X}+0x{row.TargetRange.Start:X}+0x{row.TargetRange.Length:X}=<{row.Source.Reference}>"),
                ExplicitMappingOperationKind.ReplaceRange => string.Create(CultureInfo.InvariantCulture,
                    $"--mapping 0x{row.TargetRange.Start:X}+0x{row.TargetRange.Length:X}=<{row.Source.Reference}>"),
                _ => throw new InvalidOperationException($"Unsupported General mapping operation kind '{row.OperationKind}'."),
            };
            await output.WriteLineAsync($"  {fragment}").ConfigureAwait(false);
        }
    }

    private static async Task PrintIssuesAsync(IReadOnlyList<SavedRuleValidationIssue> issues, TextWriter error)
    {
        await error.WriteLineAsync("Saved rule validation failed:").ConfigureAwait(false);
        foreach (SavedRuleValidationIssue issue in issues)
        {
            await error.WriteLineAsync($"  {issue.Code} at {issue.Path}: {issue.Message}").ConfigureAwait(false);
        }
    }
}
