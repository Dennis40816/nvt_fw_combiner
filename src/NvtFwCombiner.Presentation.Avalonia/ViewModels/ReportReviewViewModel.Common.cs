using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static int CountBlockingIssues(IReadOnlyList<ReportLineViewModel> issues)
    {
        return issues.Count(IsBlocking);
    }

    private static int CountWarnings(IReadOnlyList<ReportLineViewModel> issues)
    {
        return issues.Count(IsWarning);
    }

    private static bool IsWarning(ReportLineViewModel issue)
    {
        return string.Equals(issue.Severity, CompositionIssueSeverity.Warning, StringComparison.OrdinalIgnoreCase) ||
            (string.IsNullOrWhiteSpace(issue.Severity) &&
                string.Equals(issue.Title, CompositionIssueCodes.InputAddressSpaceTruncated, StringComparison.Ordinal));
    }

    private static bool IsBlocking(ReportLineViewModel issue)
    {
        return !IsWarning(issue) && !string.Equals(issue.Severity, CompositionIssueSeverity.Info, StringComparison.OrdinalIgnoreCase);
    }

    internal static string Shorten(string text, int keep)
    {
        return text.Length <= keep ? text : $"{text[..keep]}...";
    }
}
