using System.Globalization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    internal static (int? Count, bool? Blocking, bool? Warnings) ReadHistoryIssueFacts(
        System.Text.Json.JsonElement root, ShellLanguage language, CancellationToken cancellationToken)
    {
        if (CompositionRunReportJson.AssessReadCompleteness(root, cancellationToken) == CompositionRunReportJson.ReadCompleteness.Unknown)
        {
            return (null, null, null);
        }
        List<ReportLineViewModel> issues = ParseIssues(root, language, cancellationToken);
        return (issues.Count, CountBlockingIssues(issues) > 0, CountWarnings(issues) > 0);
    }

    private static string CreateIssueSummary(IReadOnlyList<ReportLineViewModel> issues, ShellLanguage language)
    {
        const int summaryLimit = 5;
        var text = ShellTextResources.For(language);
        IEnumerable<string> lines = issues.Take(summaryLimit).Select(issue =>
        {
            string severity = string.Equals(issue.Severity, "info", StringComparison.OrdinalIgnoreCase)
                ? text.Get("InfoLabel")
                : IsWarning(issue) ? text.Get("WarningLabel") : text.Get("ErrorLabel");
            string description = issue.IssueSummary.Length > 0 ? issue.IssueSummary
                : issue.Title == "DP_NONSTANDARD_SIZE_WARNING" ? Shorten(issue.Detail, 160)
                : text.GetInputIssueHelp(issue.Title, issue.Severity)?.Title ?? Shorten(issue.Detail, 160);
            return $"{severity}: {description}";
        });
        return string.Join(Environment.NewLine, issues.Count > summaryLimit
            ? lines.Append(text.FormatInvariant("ReportMoreIssues", issues.Count - summaryLimit))
            : lines);
    }

    internal static string CreateStatus(IReadOnlyList<ReportLineViewModel> issues, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        int blockingIssueCount = CountBlockingIssues(issues);
        int warningCount = CountWarnings(issues);
        return blockingIssueCount == 0
            ? warningCount == 0
                ? text.Get("ReportStatusSucceeded")
                : text.FormatInvariant("ReportStatusWarnings", warningCount)
            : warningCount == 0
            ? text.FormatInvariant("ReportStatusBlocked", blockingIssueCount)
            : text.FormatInvariant("ReportStatusBlockedWithWarnings", blockingIssueCount, warningCount);
    }

    private static string FormatWarningMeta(int warningCount, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return warningCount == 0
            ? text.Get("ReportNoBlocker")
            : text.FormatInvariant("WarningCount", warningCount);
    }

    private static string CreateOutcomeTitle(
        string status,
        IReadOnlyList<ReportLineViewModel> issues,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        int blockingIssueCount = CountBlockingIssues(issues);
        int warningCount = CountWarnings(issues);
        return status == "report-json"
            ? text.Get("ReportLoadError")
            : blockingIssueCount == 0
            ? status
            : string.Equals(status, "Load failed", StringComparison.Ordinal)
            ? text.ReportLoadFailedStatus
            : warningCount == 0
                ? text.Get("NeedsAttentionLabel")
                : text.Get("ReportNeedsAttentionWithWarnings");
    }

    private string CreateOutcomeDetail(
        string output,
        IReadOnlyList<ReportLineViewModel> issues,
        string compositionKind,
        OutputDifferenceProjection outputDifferences,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        int blockingIssueCount = CountBlockingIssues(issues);
        int warningCount = CountWarnings(issues);
        return issues.Count > 0 && issues[0].Title is "report-json" or "report-load"
            ? issues[0].IssueSummary + "\n" + issues[0].Detail
            : blockingIssueCount == 0
            ? warningCount == 0
                ? CreateCleanOutcomeDetail(compositionKind, outputDifferences, language)
                : text.FormatInvariant("ReportReviewWarningHint", warningCount, SourceName)
            : string.IsNullOrWhiteSpace(output)
            ? text.Format("ReportNoOutputHint", SourceName)
            : text.FormatInvariant("ReportReviewIssuesHint", blockingIssueCount, SourceName);
    }

    private static string CreateCleanOutcomeDetail(
        string compositionKind,
        OutputDifferenceProjection outputDifferences,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return outputDifferences.Count > 0 && !outputDifferences.HasReviewRequired
            ? text.Get("ReportCleanExpected")
            : IsReplaceComposition(compositionKind)
                ? text.Get("ReportCleanUnchanged")
                : text.Get("ReportCleanNoReference");
    }

    private static string CreateOutcomeMeta(IReadOnlyList<ReportLineViewModel> issues, ShellLanguage language)
    {
        ReportLineViewModel? firstBlockingIssue = issues.FirstOrDefault(IsBlocking);
        return firstBlockingIssue?.Meta ?? FormatWarningMeta(CountWarnings(issues), language);
    }

    private static string CreateNextStepTitle(ReportLineViewModel issue, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return issue.Title switch
        {
            "report-json" => text.Get("ReportLoadError"),
            "report-load" => text.Get("ReportLoadFailedStatus"),
            CompositionIssueCodes.InputAddressSpaceLengthMismatch => text.Get("ReportFixInputSize"),
            CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported => text.Get("ReportCheckIcAndRoles"),
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown or
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported => text.Get("ReportCheckBase"),
            CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput => text.Get("ReportSelectCtrlRam"),
            _ => text.Get("ReportStartWithIssue"),
        };
    }

    private static string CreateCleanNextStepTitle(
        OutputDifferenceProjection outputDifferences,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return outputDifferences.Count > 0
            ? text.Get("ReportInspectExpected")
            : text.Get("ReportReviewOperations");
    }

    private static string CreateCleanNextStepDetail(
        OutputDifferenceProjection outputDifferences,
        IReadOnlyList<ReportLineViewModel> operations,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return outputDifferences.Count > 0
            ? text.FormatInvariant("ReportInspectExpectedHint", outputDifferences.Count)
            : text.FormatInvariant("ReportReviewOperationsHint", operations.Count);
    }

    private static string CreateOutputSizeLabel(
        long outputSize,
        bool isOutputNotGenerated,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return isOutputNotGenerated
            ? text.Get("ReportNotCreated")
            : outputSize <= 0
                ? text.Get("ReportNoSize")
                : string.Create(CultureInfo.InvariantCulture, $"{outputSize} bytes");
    }

    private static string CreateOutputCommitmentLabel(
        bool? committed,
        bool isOutputNotGenerated,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return isOutputNotGenerated
            ? text.Get("ReportNoOutput")
            : committed == true
                ? text.Get("ReportCommitted")
                : committed == false
                    ? text.Get("ReportPreviewOnly")
                    : text.Get("ReportOutputStateUnknown");
    }

    private string CreateIssueAction(ReportLineViewModel issue, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return issue.Title switch
        {
            "report-json" or "report-load" => issue.Detail,
            CompositionIssueCodes.InputAddressSpaceLengthMismatch => text.FormatReportInputFacts(issue.DiagnosticEvidence, truncated: false) + text.Get("ReportFixInputSizeHint"),
            CompositionIssueCodes.InputAddressSpaceTruncated => text.FormatReportInputFacts(issue.DiagnosticEvidence, truncated: true) + text.Get("ReportTruncatedHint"),
            CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported => text.Format("ReportCheckIcAndRolesHint", IcId, ProfileId, ModeId),
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown or
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported => text.Format("ReportCheckBaseHint", IcId, ProfileId),
            CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput => text.Format("ReportSelectCtrlRamHint", IcId, ProfileId),
            _ => issue.Title == "DP_NONSTANDARD_SIZE_WARNING" ? issue.Detail
                : InputIssueAdvice.SuggestedAction(language, issue.Title, issue.Severity)
                ?? text.Format("ReportFixIssueHint", issue.Meta),
        };
    }
}
