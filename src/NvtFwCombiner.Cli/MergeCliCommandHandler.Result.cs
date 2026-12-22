using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Cli;

internal static partial class MergeCliCommandHandler
{
    internal static async Task PrintResultAsync(CompositionRunResult result, TextWriter error, bool reportWritten)
    {
        if (result.Succeeded)
        {
            CompositionIssue[] warnings = [.. result.Report.Issues.Where(static issue => issue.Severity == CompositionIssueSeverity.Warning)];
            if (warnings.Length > 0)
            {
                await PrintReportIssuesAsync(warnings, error).ConfigureAwait(false);
            }
            return;
        }

        if (reportWritten)
        {
            if (result.Report.Issues.FirstOrDefault(static issue => issue.Code == "composition.script.output-length-changed") is { } lengthChange)
            {
                await PrintReportIssuesAsync([lengthChange], error).ConfigureAwait(false);
            }
            await error.WriteLineAsync("Customized Merge failed; inspect the JSON report for issues.").ConfigureAwait(false);
            return;
        }

        await PrintFailureAsync(result.Report.Issues, error).ConfigureAwait(false);
    }

    private static async Task PrintReportIssuesAsync(
        IReadOnlyList<CompositionIssue> issues,
        TextWriter error)
    {
        if (issues.Count == 0)
        {
            await error.WriteLineAsync("  - Unknown issue: no issue rows were recorded.").ConfigureAwait(false);
            return;
        }

        foreach (CompositionIssue issue in issues)
        {
            string source = string.IsNullOrWhiteSpace(issue.OperationId)
                ? ExperienceIds.GeneralMerge
                : issue.OperationId;
            string hint = issue.Code == "composition.script.output-length-changed"
                ? $" Use {AllowScriptLengthChangeOption} to confirm a length change for this invocation." : string.Empty;
            await error.WriteLineAsync($"  - {issue.Code} [{source}]: {issue.Message}{hint}").ConfigureAwait(false);
        }
    }

    private static async Task PrintFailureAsync(
        IReadOnlyList<CompositionIssue> issues,
        TextWriter error)
    {
        await error.WriteLineAsync(
            "Customized Merge failed; no JSON report was written. Issues:")
            .ConfigureAwait(false);
        await PrintReportIssuesAsync(issues, error).ConfigureAwait(false);
    }
}
