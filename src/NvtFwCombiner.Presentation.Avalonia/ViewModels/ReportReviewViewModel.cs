using NvtFwCombiner.Domain.Composition;
using CoreReportPagedListViewModel = Nvt.Core.Avalonia.ReportList.ReportPagedListViewModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Readable UI projection of a CLI/application run report JSON file.</summary>
internal sealed partial class ReportReviewViewModel
{
    private readonly bool? outputCommitted;
    private readonly OutputDifferenceProjection _outputDifferenceProjection;

    public CapabilityRunSummary? Capability { get; }
    public string VerificationStatusLabel { get; }
    public string VerificationSummary { get; }

    internal ReportReviewViewModel(
        bool isEmpty,
        string sourceName,
        long? reportJsonUtf8ByteCount,
        string profileId,
        string icId,
        string modeId,
        string experienceId,
        string compositionKind,
        string runId,
        string startedAtUtc,
        string title,
        string subtitle,
        string status,
        string output,
        string outputFileName,
        long outputSize,
        bool? outputCommitted,
        string outputSha256,
        string outputArtifactPath,
        CompositionRunInspectionSnapshot? inspectionSnapshot,
        IReadOnlyList<ReportLineViewModel> inputs,
        IReadOnlyList<ReportLineViewModel> operations,
        IReadOnlyList<ReportLineViewModel> mutations,
        OutputDifferenceProjection outputDifferences,
        IReadOnlyList<ReportLineViewModel> issues,
        ShellLanguage language = ShellLanguage.English,
        bool isOutcomeUnknown = false, CapabilityRunSummary? capability = null)
    {
        var text = ShellTextResources.For(language);
        Capability = capability;
        (VerificationStatusLabel, VerificationSummary) = VerificationText.ForReport(language, capability);
        IsEmpty = isEmpty;
        IsOutcomeUnknown = isOutcomeUnknown;
        SourceName = sourceName;
        ReportJsonUtf8ByteCount = reportJsonUtf8ByteCount;
        ProfileId = profileId;
        IcId = icId;
        ModeId = modeId;
        ExperienceId = experienceId;
        CompositionKind = compositionKind;
        RunId = runId;
        StartedAtUtc = startedAtUtc;
        Title = title;
        Subtitle = subtitle;
        RawStatus = status;
        Status = text.GetReportActionStatus(hasLoadedReport: true, status);
        Output = output;
        OutputFileName = outputFileName;
        OutputSize = outputSize;
        this.outputCommitted = isOutcomeUnknown ? null : outputCommitted;
        IsOutputNotGenerated = !isOutcomeUnknown && outputCommitted == false && outputSize <= 0 &&
            issues.Any(IsBlocking);
        OutputSizeLabel = CreateOutputSizeLabel(outputSize, IsOutputNotGenerated, language);
        OutputCommitmentLabel = CreateOutputCommitmentLabel(this.outputCommitted, IsOutputNotGenerated, language);
        OutputSha256 = outputSha256;
        OutputHashLabel = IsOutputNotGenerated || string.IsNullOrWhiteSpace(outputSha256)
            ? text.Get("ReportNoOutputHash")
            : Shorten(outputSha256, 16);
        OutputArtifactPath = isOutcomeUnknown || string.IsNullOrWhiteSpace(outputArtifactPath) ? string.Empty : outputArtifactPath;
        InspectionSnapshot = inspectionSnapshot;
        Inputs = inputs;
        Operations = operations;
        StepOperations = [.. operations.Where(operation => !operation.HasCodeBlock && !operation.HasRuntimeCommands)];
        PostbuildInvocations = CreatePostbuildInvocations(operations, language);
        Mutations = mutations;
        _outputDifferenceProjection = outputDifferences;
        HexDiff = ReportHexDiffViewModel.Create(
            inspectionSnapshot, outputDifferences.HexDiffSource, runId,
            outputSize, outputSha256, language);
        OutputDifferences = outputDifferences.Rows;
        OutputDifferenceGroups = outputDifferences.Groups;
        Issues = issues;
        SummaryIssueDescriptions = CreateIssueSummary(issues, language);
        PrimaryIssue = issues.FirstOrDefault(IsBlocking) ?? ReportLineViewModel.Empty;
        InputGroups = CreateInputGroups(inputs, language);
        OperationFlow = CreateOperationFlow(inputs, operations, outputFileName, status, language);
        OutcomeTitle = HasPrimaryIssue ? PrimaryIssue.IssueDescription
            : HasWarnings ? Issues.First(IsWarning).IssueDescription : CreateOutcomeTitle(status, issues, language);
        OutcomeDetail = CreateOutcomeDetail(IsOutputNotGenerated ? string.Empty : output, issues, compositionKind, outputDifferences, language);
        OutcomeMeta = CreateOutcomeMeta(issues, language);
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
            : CreateCleanNextStepDetail(outputDifferences, operations, language);
        ByteDifferenceTitle = CreateByteDifferenceTitle(compositionKind, outputDifferences, language);
        ByteDifferenceDetail = CreateByteDifferenceDetail(compositionKind, outputDifferences, language);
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
        if (isOutcomeUnknown)
        {
            OutcomeTitle = text.Get("ReportOutcomeUnknown");
            OutcomeDetail = text.Format("ReportIncompleteOutcome", sourceName);
            OutcomeMeta = text.Get("ReportIncompleteData");
            OutcomeIcon = "?";
            OutcomeAccessibilityLabel = text.Get("ReportOutcomeUnknown");
            NextStepTitle = text.Get("ReportInspectRaw");
            NextStepDetail = text.Get("ReportRawHint");
            ByteDifferenceTitle = text.Get("UnknownLabel");
            ByteDifferenceDetail = OutcomeDetail;
            ByteDifferenceMeta = OutcomeMeta;
        }
    }

    public static ReportReviewViewModel Empty { get; } = new(
        true,
        string.Empty,
        null,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        ShellTextResources.Neutral.Get("ReportEmptyTitle"),
        ShellTextResources.Neutral.Get("ReportEmptyDetail"),
        ShellTextResources.Neutral.Get("ReportIdle"),
        string.Empty,
        string.Empty,
        0,
        null,
        string.Empty,
        string.Empty,
        null,
        [],
        [],
        [],
        OutputDifferenceProjection.Empty,
        []);

    internal long? ReportJsonUtf8ByteCount { get; }
}
