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

        SavedRuleInspection inspection = authoring.InspectSavedRule(args[1]);
        if (inspection.V2 is { } v2)
        {
            return await RunV2Async(v2, action, output, error).ConfigureAwait(false);
        }

        if (inspection.V3 is not { } rule)
        {
            await PrintIssuesAsync(inspection.Issues, error).ConfigureAwait(false);
            return CompositionFailed;
        }

        GeneralMergeOutputInitializer initializer = rule.Layout.OutputInitializer;
        await output.WriteLineAsync($"Name: {rule.Name}").ConfigureAwait(false);
        await output.WriteLineAsync($"IC: {rule.Ic}").ConfigureAwait(false);
        await output.WriteLineAsync($"Mode: {ExperienceIds.GeneralMerge}").ConfigureAwait(false);
        await output.WriteLineAsync($"Output size: {AuthoringByteRangeCodec.FormatHex(initializer.Capacity, 5)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Fill: {AuthoringByteRangeCodec.FormatHex(initializer.FillByte, 2)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Slots: {string.Join(", ", rule.Slots)}").ConfigureAwait(false);
        await output.WriteLineAsync($"Copies: {rule.Layout.Mappings.Rows.Count}").ConfigureAwait(false);
        await output.WriteLineAsync($"Scripts: {rule.Scripts.Length}").ConfigureAwait(false);
        if (!rule.Scripts.IsEmpty)
        {
            await output.WriteLineAsync("Script entries are preserved. NFC does not run them yet.").ConfigureAwait(false);
        }

        if (action == "mappings")
        {
            await PrintMappingsAsync(rule.Layout.Mappings, output).ConfigureAwait(false);
        }

        return Success;
    }

    private static async Task PrintMappingsAsync(
        GeneralMappingDraftState draft,
        TextWriter output)
    {
        await output.WriteLineAsync("Mapping rows:").ConfigureAwait(false);
        foreach (GeneralMappingDraftRow row in draft.Rows)
        {
            await output.WriteLineAsync(
                    $"  {row.MappingId}: {row.SourceReference} {AuthoringByteRangeCodec.FormatRange(row.SourceRange)} -> {CompositionAddressSpaceIds.OutputImage} {AuthoringByteRangeCodec.FormatRange(row.TargetRange)}")
                .ConfigureAwait(false);
        }

        await output.WriteLineAsync("CLI mapping fragments:").ConfigureAwait(false);
        foreach (GeneralMappingDraftRow row in draft.Rows)
        {
            string fragment = string.Create(CultureInfo.InvariantCulture,
                $"--mapping 0x{row.SourceRange.Start:X}+0x{row.TargetRange.Start:X}+0x{row.TargetRange.Length:X}=<{row.SourceReference}>");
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
