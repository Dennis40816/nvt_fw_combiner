using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private const string AFlashCodeDeliveryFailed = $"delivery.{CompiledAdditionalDelivery.AbAFlashCodeKind}.failed";

    internal bool IsPartialDelivery => PrimaryIssue.Title == AFlashCodeDeliveryFailed;
    internal string OutcomeMessage => string.Join("\n", OutcomeTitle, OutcomeDetail, NextStepDetail);

    internal static (int? Count, bool? Blocking, bool? Warnings) ReadHistoryIssueFacts(
        System.Text.Json.JsonElement root, ShellLanguage language, CancellationToken cancellationToken)
    {
        if (CompositionRunReportJson.AssessReadCompleteness(root, cancellationToken) == CompositionRunReportJson.ReadCompleteness.Unknown)
        {
            return (null, null, null);
        }
        List<ReportLineViewModel> issues = ReportReadModel.Map(
            ParseIssues(root, cancellationToken), issue => CreateIssueLine(issue, language), cancellationToken);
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
            return language == ShellLanguage.ChineseTraditional ? $"{severity}：{description}" : $"{severity}: {description}";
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

    private string CreateOutcomeDetail(OutputDifferenceProjection outputDifferences, ShellTextResources text)
    {
        if (_failure is not null || IsPartialDelivery)
        {
            return PrimaryIssue.Detail.Split('\n')[0].TrimEnd();
        }
        ReportLineViewModel? primary = Issues.FirstOrDefault(IsBlocking) ?? Issues.FirstOrDefault(IsWarning);
        if (primary is null)
        {
            return CreateCleanOutcomeDetail(CompositionKind, outputDifferences, text.Language);
        }
        string context = text.Format("ReportContextFacts", IcId);
        string facts = primary.Title switch
        {
            CompositionPlanningIssueCodes.UiRunFailed => text.Get("ReportNoOutput"),
            CompositionIssueCodes.InputAddressSpaceLengthMismatch or CompositionIssueCodes.InputAddressSpaceTruncated =>
                text.FormatReportInputFacts(primary.DiagnosticEvidence, primary.InputFileName,
                    primary.Title == CompositionIssueCodes.InputAddressSpaceTruncated),
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown or
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported =>
                _report?.Inputs.FirstOrDefault(input => input.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase)?.FileName is { } name
                    ? text.Format("MergeIssueFileFacts", "Base", name) + " · " + context : context,
            CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported or CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput => context,
            _ => string.Empty,
        };
        if (facts.Length > 0)
        {
            return facts;
        }
        string location = primary.InputFileName ?? SourceName;
        if (primary.DiagnosticEvidence?.SourceRange is { } range)
        {
            location = $"{location} · [0x{range.Start:X}, 0x{range.EndExclusive:X})";
        }
        return !HasPrimaryIssue ? text.FormatInvariant("ReportReviewWarningHint", WarningCount, location)
            : IsOutputNotGenerated || string.IsNullOrWhiteSpace(Output) ? text.Format("ReportNoOutputHint", location)
            : text.FormatInvariant("ReportReviewIssuesHint", BlockingIssueCount, location);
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

    private static string? CreateNextStepTitle(string code, ShellTextResources text)
    {
        return code switch
        {
            AFlashCodeDeliveryFailed => text.Get("ReportPartialDelivery"),
            CompositionIssueCodes.InputAddressSpaceLengthMismatch => text.Get("ReportFixInputSize"),
            CompositionIssueCodes.InputAddressSpaceTruncated => text.Get("ReportTruncatedTitle"),
            CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported => text.Get("ReportCheckIcAndRoles"),
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown or
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported => text.Get("ReportCheckBase"),
            CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput => text.Get("ReportSelectCtrlRam"),
            _ => null,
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
                : text.FormatInvariant("ReportOutputBytes", outputSize);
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

    private static string CreateIssueAction(string code, string severity, ShellTextResources text)
    {
        return code switch
        {
            AFlashCodeDeliveryFailed => text.Get("ReportPartialDeliveryHint"),
            CompositionIssueCodes.InputAddressSpaceLengthMismatch => text.Get("ReportFixInputSizeHint"),
            CompositionIssueCodes.InputAddressSpaceTruncated => text.Get("ReportTruncatedHint"),
            CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported => text.Get("ReportCheckIcAndRolesHint"),
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown or
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported => text.Get("ReportCheckBaseHint"),
            CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput => text.Get("ReportSelectCtrlRamHint"),
            _ => InputIssueAdvice.SuggestedAction(text.Language, code, severity)?.Split('\n')[^1]
                ?? text.Get("ReportFixIssueHint"),
        };
    }
}
