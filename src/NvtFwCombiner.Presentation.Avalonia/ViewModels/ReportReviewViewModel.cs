using NvtFwCombiner.Domain.Composition;
using CoreReportPagedListViewModel = Nvt.Core.Avalonia.ReportList.ReportPagedListViewModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized review of a live or saved run report.</summary>
internal sealed partial class ReportReviewViewModel
{
    private readonly ReportReadModel? _report;
    private readonly (string Code, string Message)? _failure;
    private readonly bool? outputCommitted;
    private readonly OutputDifferenceProjection _outputDifferenceProjection;

    public CapabilityRunSummary? Capability { get; }
    public string VerificationStatusLabel { get; }
    public string VerificationSummary { get; }

    private ReportReviewViewModel(
        ReportReadModel? report,
        string sourceName,
        ShellLanguage language,
        long? reportJsonUtf8ByteCount = null,
        string? outputArtifactPath = null,
        CompositionRunInspectionSnapshot? inspectionSnapshot = null,
        (string Code, string Message)? failure = null,
        bool isEmpty = false,
        CancellationToken cancellationToken = default)
    {
        var text = ShellTextResources.For(language);
        _report = report;
        _failure = failure;
        Capability = report?.Capability;
        (VerificationStatusLabel, VerificationSummary) = VerificationText.ForReport(language, Capability);
        IsEmpty = isEmpty;
        SourceName = sourceName;
        ReportJsonUtf8ByteCount = reportJsonUtf8ByteCount;
        ProfileId = report?.ProfileId ?? string.Empty;
        IcId = report?.IcId ?? string.Empty;
        ModeId = report?.ModeId ?? string.Empty;
        ExperienceId = report?.ExperienceId ?? string.Empty;
        CompositionKind = report?.CompositionKind ?? string.Empty;
        RunId = report?.RunId ?? string.Empty;
        StartedAtUtc = report?.StartedAtUtc ?? string.Empty;
        Inputs = ReportReadModel.Map(report?.Inputs ?? [], CreateInputLine, cancellationToken);
        Mutations = ReportReadModel.Map(report?.Mutations ?? [], CreateMutationLine, cancellationToken);
        if (isEmpty)
        {
            Issues = [];
            Title = text.Get("ReportEmptyTitle");
            Subtitle = text.Get("ReportEmptyDetail");
            RawStatus = text.Get("ReportIdle");
        }
        else if (failure is { } error)
        {
            bool loadFailed = error.Code == "report-load";
            Title = text.Get(loadFailed ? "ReportLoadFailedStatus" : "ReportLoadError");
            Subtitle = sourceName;
            RawStatus = loadFailed ? "Load failed" : "report-json";
            Issues = [new ReportLineViewModel(
                error.Code, text.Format(loadFailed ? "ReportLoadHint" : "ReportReadHint", sourceName),
                error.Code, codeBlock: error.Message, codeBlockLabel: text.Get("ReportOriginalDiagnostic"),
                issueSummary: Title)];
        }
        else
        {
            // Unreadable nested rows leave only the original JSON and its source.
            IsOutcomeUnknown = report?.IsOutcomeUnknown ?? true;
            Issues = ReportReadModel.Map(report?.Issues ?? [], issue => CreateIssueLine(issue, language), cancellationToken);
            Title = IsOutcomeUnknown ? text.Get("ReportIncomplete") : $"{ProfileId} ({IcId})";
            Subtitle = IsOutcomeUnknown ? sourceName
                : $"{CompositionKind} / {ExperienceId} / {Shorten(RunId, 18)} / {ReportHistoryEntryViewModel.FormatRunDate(StartedAtUtc)}";
            RawStatus = IsOutcomeUnknown ? text.Get("UnknownLabel") : CreateStatus(Issues, language);
        }

        Status = text.GetReportActionStatus(hasLoadedReport: true, RawStatus);
        ReportOutputRead? output = report?.Output;
        Output = report is null ? string.Empty : FormatOutput(output);
        OutputFileName = output?.FileName ?? string.Empty;
        OutputSize = output?.Size ?? 0;
        outputCommitted = IsOutcomeUnknown ? null : output?.Committed;
        IsOutputNotGenerated = outputCommitted == false && OutputSize <= 0 && Issues.Any(IsBlocking);
        OutputSizeLabel = CreateOutputSizeLabel(OutputSize, IsOutputNotGenerated, language);
        OutputCommitmentLabel = CreateOutputCommitmentLabel(outputCommitted, IsOutputNotGenerated, language);
        OutputSha256 = output?.Sha256 ?? string.Empty;
        OutputHashLabel = IsOutputNotGenerated || string.IsNullOrWhiteSpace(OutputSha256)
            ? text.Get("ReportNoOutputHash")
            : Shorten(OutputSha256, 16);
        OutputArtifactPath = IsOutcomeUnknown || string.IsNullOrWhiteSpace(outputArtifactPath) ? string.Empty : outputArtifactPath;
        InspectionSnapshot = inspectionSnapshot;
        (Operations, StepOperations, OperationFlow, PostbuildInvocations) =
            CreateOperationRows(report?.Operations ?? [], text, cancellationToken);
        OutputDifferenceProjection outputDifferences = CreateOutputDifferenceProjection(
            report?.Differences ?? ReportDifferencesRead.Empty,
            inspectionSnapshot?.OutputSpaceId ?? "reported-output", OutputSize, language, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        _outputDifferenceProjection = outputDifferences;
        HexDiff = ReportHexDiffViewModel.Create(
            inspectionSnapshot, outputDifferences.HexDiffSource, RunId, OutputSize, OutputSha256, language);
        OutputDifferences = outputDifferences.Rows;
        OutputDifferenceGroups = outputDifferences.Groups;
        SummaryIssueDescriptions = CreateIssueSummary(Issues, language);
        PrimaryIssue = Issues.FirstOrDefault(IsBlocking) ?? ReportLineViewModel.Empty;
        InputGroups = CreateInputGroups(Inputs, language);
        OutcomeTitle = HasPrimaryIssue ? PrimaryIssue.IssueDescription
            : HasWarnings ? Issues.First(IsWarning).IssueDescription : CreateOutcomeTitle(RawStatus, Issues, language);
        OutcomeDetail = CreateOutcomeDetail(IsOutputNotGenerated ? string.Empty : Output, Issues, CompositionKind, outputDifferences, language);
        OutcomeMeta = CreateOutcomeMeta(Issues, language);
        OutcomeIcon = HasPrimaryIssue || HasWarnings ? "!" : "✓";
        OutcomeAccessibilityLabel = HasPrimaryIssue
            ? text.Get("ReportHasIssues")
            : HasWarnings
                ? text.Get("ReportSucceededWithWarnings")
                : text.Get("ReportSucceeded");
        NextStepTitle = HasPrimaryIssue
            ? CreateNextStepTitle(PrimaryIssue, language)
            : HasWarnings
                ? Issues.First(IsWarning).Title == CompositionIssueCodes.InputAddressSpaceTruncated
                    ? text.Get("ReportTruncatedTitle") : text.Get("ReportReviewWarning")
                : CreateCleanNextStepTitle(outputDifferences, language);
        NextStepDetail = HasPrimaryIssue
            ? CreateIssueAction(PrimaryIssue, language)
            : HasWarnings
            ? Issues.First(IsWarning).Title == CompositionIssueCodes.InputAddressSpaceTruncated
                ? CreateIssueAction(Issues.First(IsWarning), language) : text.Get("ReportFirstWarningAction")
            : CreateCleanNextStepDetail(outputDifferences, Operations, language);
        ByteDifferenceTitle = CreateByteDifferenceTitle(CompositionKind, outputDifferences, language);
        ByteDifferenceDetail = CreateByteDifferenceDetail(CompositionKind, outputDifferences, language);
        ByteDifferenceMeta = CreateByteDifferenceMeta(outputDifferences, language);
        OutputDifferenceSummaryRows = outputDifferences.SummaryRows;
        Nvt.Core.Avalonia.ReportList.ReportListLabels reportListLabels = text.CreateReportListLabels();
        OutputDifferenceSummaryPage = CoreReportPagedListViewModel.Create(OutputDifferenceSummaryRows, 8, reportListLabels);
        OutputDifferenceGroupPage = CoreReportPagedListViewModel.Create(OutputDifferenceGroups, 8, reportListLabels);
        MutationPage = CoreReportPagedListViewModel.Create(Mutations, 40, reportListLabels);
        OperationFlowPage = CoreReportPagedListViewModel.Create(OperationFlow, 24, reportListLabels);
        StepOperationPage = CoreReportPagedListViewModel.Create(StepOperations, 24, reportListLabels);
        PostbuildInvocationPage = CoreReportPagedListViewModel.Create(PostbuildInvocations, 24, reportListLabels);
        IssuePage = CoreReportPagedListViewModel.Create(Issues, 40, reportListLabels);
        if (IsOutcomeUnknown)
        {
            OutcomeTitle = text.Get("ReportOutcomeUnknown");
            OutcomeDetail = text.Format("ReportIncompleteOutcome", sourceName);
            OutcomeMeta = text.Get("ReportIncompleteData");
            OutcomeIcon = "?";
            OutcomeAccessibilityLabel = text.Get("ReportOutcomeUnknown");
            NextStepTitle = text.Get("ReportInspectRaw");
            NextStepDetail = text.Get("ReportRawHint");
            ByteDifferenceTitle = text.Get("UnknownLabel");
            ByteDifferenceDetail = string.Empty;
            ByteDifferenceMeta = OutcomeMeta;
        }
    }

    public static ReportReviewViewModel Empty { get; } = new(null, string.Empty, ShellLanguage.English, isEmpty: true);

    internal long? ReportJsonUtf8ByteCount { get; }
}
