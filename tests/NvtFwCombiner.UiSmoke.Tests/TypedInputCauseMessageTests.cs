using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Required-BIN causes render consistently across input, Build and report surfaces.</summary>
public sealed class TypedInputCauseMessageTests
{
    /// <summary>The prerequisite code selects the required-BIN sentence independently of file-stamp presence.</summary>
    [Theory]
    [InlineData(false, false, "A required BIN cannot be read.")]
    [InlineData(true, false, "無法讀取必要的 BIN。")]
    [InlineData(false, true, "A required BIN cannot be read.")]
    [InlineData(true, true, "無法讀取必要的 BIN。")]
    public void RequiredBinSentenceIsSharedWithoutDuplicateAction(bool chinese, bool stamped, string expected)
    {
        const string code = InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable;
        AuthoringInputSlotStatus status = stamped
            ? StandardMergeFeedbackTests.Status(code, AuthoringSlotLifecycle.Error)
            : UnreadableStatus(code);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(status, chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input, "source", "Opaque input detail", CapabilityReadinessNextAction.CorrectInput);
        CapabilityActionAvailability availability = new([new RankedBlocker(0, blocker)]);

        IssueCardViewModel build = IssueCardViewModel.FromBuildAvailability(availability, [slot], text, false, string.Empty);
        IssueCardViewModel input = Assert.IsType<IssueCardViewModel>(slot.IssueCard);

        Assert.Equal(expected, slot.InputInspectionStatus);
        Assert.Equal(expected, input.Summary);
        Assert.Equal((chinese ? "需要此 BIN 的輸入為 TP BIN。" : "Required by TP BIN.") +
            Environment.NewLine + text.Get("InputIssuePrerequisiteUnavailableDetail"), input.Action);
        Assert.Equal(1, input.AutomationText.Split(expected, StringSplitOptions.None).Length - 1);
        Assert.Equal(expected, build.Summary);
        Assert.Equal(input.Action, build.Action);
        Assert.Equal(code, input.DiagnosticCode);
        Assert.Equal(code, build.DiagnosticCode);
        Assert.True(slot.BlocksBuild);
        Assert.True(input.IsError);
        Assert.True(build.IsError);
        Assert.False(availability.IsAvailable);
        Assert.Same(blocker, availability.PrimaryBlocker);
        Assert.Equal(AuthoringSlotLifecycle.Error, status.InspectionLifecycle);
    }

    /// <summary>Selected-file and unknown pre-content causes keep the existing selected-BIN sentence.</summary>
    [Theory]
    [InlineData(false, InputArtifactInspectionIssueCodes.SourceUnreadable, "The selected BIN could not be read.")]
    [InlineData(true, InputArtifactInspectionIssueCodes.SourceUnreadable, "無法讀取所選 BIN。")]
    [InlineData(false, "future-code", "The selected BIN could not be read.")]
    [InlineData(true, "future-code", "無法讀取所選 BIN。")]
    public void SelectedFileReadFailureRemainsUnchanged(bool chinese, string code, string expected)
    {
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(UnreadableStatus(code), chinese);
        IssueCardViewModel card = Assert.IsType<IssueCardViewModel>(slot.IssueCard);

        Assert.Equal(expected, slot.InputInspectionStatus);
        Assert.Equal(expected, card.Summary);
        Assert.Equal(code, card.DiagnosticCode);
        // The selected file is named below the headline; the output panel keeps its compact label.
        bool unreadable = code == InputArtifactInspectionIssueCodes.SourceUnreadable;
        Assert.EndsWith(ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English)
            .Get("InputIssueUnreadableDetail"), card.Action, StringComparison.Ordinal);
        Assert.Equal(card.VisibleText, slot.SemanticStateText);
        if (unreadable)
        {
            Assert.Equal(chinese ? $"無法讀取 {slot.Title}。" : $"{slot.Title} can't be read.", slot.OutputLayoutErrorText);
            Assert.Contains(slot.Title, slot.SemanticStateAutomationText, StringComparison.Ordinal);
            Assert.Contains(code, slot.SemanticStateAutomationText, StringComparison.Ordinal);
        }
        else
        {
            Assert.Equal(slot.SemanticStateText, slot.OutputLayoutErrorText);
        }
        Assert.True(slot.BlocksBuild);
        Assert.True(card.IsError);
    }

    /// <summary>The read-error code alone never promotes a warning to a blocking error.</summary>
    [Theory]
    [InlineData(false, "TP BIN has a warning.")]
    [InlineData(true, "TP BIN 有警告。")]
    public void NonErrorLifecycleKeepsExistingWarning(bool chinese, string expected)
    {
        AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status(
            InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable, AuthoringSlotLifecycle.Warning);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(status, chinese);
        IssueCardViewModel card = Assert.IsType<IssueCardViewModel>(slot.IssueCard);

        Assert.Equal(expected, slot.InputInspectionStatus);
        Assert.Equal(expected, card.Summary);
        Assert.Equal(slot.DisplayName + Environment.NewLine +
            (chinese ? "請確認這是預期的 BIN。" : "Check that this is the intended BIN."), card.Action);
        Assert.False(slot.BlocksBuild);
        Assert.False(card.IsError);
        Assert.Equal(AuthoringSlotLifecycle.Warning, status.InspectionLifecycle);
    }

    /// <summary>Live and reopened reports use the required-BIN sentence and preserve the original diagnostic.</summary>
    [Theory]
    [InlineData(false, "A required BIN cannot be read.")]
    [InlineData(true, "無法讀取必要的 BIN。")]
    public void RequiredBinReportSentencePreservesTechnicalDetail(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        const string code = InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable;
        CompositionIssue issue = new(code, "Opaque required BIN diagnostic: 123 bytes", "source");
        CompositionRunReport source = ReportInputFeedbackTests.Report([issue]);
        ReportReviewViewModel live = ReportReviewViewModel.FromReportCancellable(source, "live",
            null, null, language, TestContext.Current.CancellationToken);
        ReportReviewViewModel reopened = ReportReviewViewModel.FromJson(ReportInputFeedbackTests.Json(source),
            "saved.json", language: language, cancellationToken: TestContext.Current.CancellationToken);

        ReportReviewViewModel[] reviews = [live, reopened];
        foreach (ReportReviewViewModel review in reviews)
        {
            ReportLineViewModel row = Assert.Single(review.Issues);
            Assert.Equal(expected, row.IssueSummary);
            Assert.Equal(code, row.Title);
            Assert.EndsWith(issue.Message, row.CodeBlock, StringComparison.Ordinal);
            Assert.Equal(issue.OperationId, row.Meta);
            Assert.Equal(ShellTextResources.For(language).Get("InputIssuePrerequisiteUnavailableDetail"), row.Detail);
            Assert.Equal(row.Detail, review.NextStepDetail);
            Assert.Contains(expected, review.SummaryIssueDescriptions, StringComparison.Ordinal);
            Assert.Equal(1, review.BlockingIssueCount);
        }
    }

    /// <summary>Creates a typed pre-content failure without deriving its cause from message text.</summary>
    private static AuthoringInputSlotStatus UnreadableStatus(string code)
    {
        return new AuthoringInputSlotStatus(
            new CapabilityRouteIdentity("NT51929", ExperienceIds.StandardMerge, "none", "default"),
            new ResolutionToken("typed-input-message"), new AuthoringRevision(1), new string('a', 64), new string('b', 64),
            new InputSelectionMemberReadiness("source", true, ResolvedChildReadiness.Ready, true, null, null),
            "source", AuthoringSlotLifecycle.Error, null, null, selectedPathHint: "selected.bin",
            preContentIssue: (code, CompiledInputArtifactInspectionNextAction.SelectReadableInput));
    }
}
