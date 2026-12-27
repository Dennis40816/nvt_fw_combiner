using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Approved input messages preserve typed terminal health and diagnostic details.</summary>
public sealed class ApprovedInputMessageTests
{
    /// <summary>Each applied inspection branch renders its exact bilingual sentence without changing health.</summary>
    [Theory]
    [InlineData(false, "firmware-config.chip-count-required", AuthoringSlotLifecycle.Error, false, "The TP firmware IC count is zero.")]
    [InlineData(true, "firmware-config.chip-count-required", AuthoringSlotLifecycle.Error, false, "TP 韌體的 IC 數量為零。")]
    [InlineData(false, "firmware-config.chip-count-unreadable", AuthoringSlotLifecycle.Error, false, "The TP firmware IC count could not be read.")]
    [InlineData(true, "firmware-config.chip-count-unreadable", AuthoringSlotLifecycle.Error, false, "無法讀取 TP 韌體的 IC 數量。")]
    [InlineData(false, "input.inspection.extension-not-accepted", AuthoringSlotLifecycle.Error, true, "This file extension is not accepted.")]
    [InlineData(true, "input.inspection.extension-not-accepted", AuthoringSlotLifecycle.Error, true, "不接受此副檔名。")]
    [InlineData(false, "input.inspection.source-unreadable", AuthoringSlotLifecycle.Error, true, "The selected BIN could not be read.")]
    [InlineData(true, "input.inspection.source-unreadable", AuthoringSlotLifecycle.Error, true, "無法讀取所選 BIN。")]
    [InlineData(false, "OTHER_ERROR", AuthoringSlotLifecycle.Error, false, "TP BIN failed inspection.")]
    [InlineData(true, "OTHER_ERROR", AuthoringSlotLifecycle.Error, false, "TP BIN 未通過檢查。")]
    [InlineData(false, "OTHER_WARNING", AuthoringSlotLifecycle.Warning, false, "TP BIN has a warning.")]
    [InlineData(true, "OTHER_WARNING", AuthoringSlotLifecycle.Warning, false, "TP BIN 有警告。")]
    public void InspectionSentencePreservesHealth(bool chinese, string code,
        AuthoringSlotLifecycle lifecycle, bool unreadable, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        AuthoringInputSlotStatus status = Status(code, lifecycle, unreadable);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(status, language == ShellLanguage.ChineseTraditional);

        Assert.Equal(expected, slot.InputInspectionStatus);
        Assert.Equal(expected, slot.IssueCard!.Summary);
        Assert.Equal(code, slot.IssueCard.DiagnosticCode);
        Assert.Equal(lifecycle, slot.InputIssueStatus!.InspectionLifecycle);
        Assert.Equal(lifecycle == AuthoringSlotLifecycle.Error, slot.BlocksBuild);
        Assert.Equal(lifecycle == AuthoringSlotLifecycle.Error, slot.IssueCard.IsError);
    }

    /// <summary>Short-file summary and action share one approved sentence while lengths stay in the detail.</summary>
    [Theory]
    [InlineData(false, "The selected BIN is too short.")]
    [InlineData(true, "所選 BIN 太短。")]
    public void ShortInputKeepsNumericDetailAndOneSentence(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            "input.source-view.incomplete", AuthoringSlotLifecycle.Error, 262143, 262144),
            language == ShellLanguage.ChineseTraditional);
        IssueCardViewModel card = Assert.IsType<IssueCardViewModel>(slot.IssueCard);

        Assert.Equal(expected, card.Summary);
        Assert.Equal(1, card.AutomationText.Split(expected, StringSplitOptions.None).Length - 1);
        Assert.Contains("≥\u00a0262,144\u00a0" + (chinese ? "位元組" : "bytes"), card.Action, StringComparison.Ordinal);
        Assert.True(slot.BlocksBuild);
        Assert.True(card.IsError);
    }

    /// <summary>Typed report evidence retains all lengths and ranges under the approved short-file title.</summary>
    [Theory]
    [InlineData(false, "The selected BIN is too short.")]
    [InlineData(true, "所選 BIN 太短。")]
    public void ShortReportHelpKeepsTypedFacts(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ShellTextResources text = ShellTextResources.For(language);
        var evidence = new InputDiagnosticEvidence("source", 1, 2, new ByteRange(0, 2), null);
        (string title, string detail) = text.GetInputIssueHelp("input.source-view.incomplete", "error", evidence)!.Value;

        Assert.Equal(expected, title);
        Assert.DoesNotContain(expected, detail, StringComparison.Ordinal);
        Assert.Contains("[0x0, 0x2)", detail, StringComparison.Ordinal);
        Assert.Contains("1\u00a0" + text.Get("InputIssueBytesUnit"), detail, StringComparison.Ordinal);
        Assert.Contains("2\u00a0" + text.Get("InputIssueBytesUnit"), detail, StringComparison.Ordinal);
    }

    /// <summary>
    /// Item 26: the size row names the typed Base length in bytes and hex, and the shortfall or the route's closed
    /// set of allowed lengths when the evidence has one. The report review of the run shows the same line.
    /// </summary>
    [Theory]
    [InlineData(false, 0x37001L, null, null, "Actual:\u00a0225,281\u00a0bytes (0x37001)")]
    [InlineData(true, 0x37001L, null, null, "實際：\u2060225,281\u00a0位元組 (0x37001)")]
    [InlineData(false, 0x36000L, 0x37000L, null, "Actual:\u00a0221,184\u00a0bytes (0x36000) · Required:\u00a0≥\u00a0225,280\u00a0bytes (0x37000) · Missing:\u00a04,096\u00a0bytes (0x1000)")]
    [InlineData(true, 0x36000L, 0x37000L, null, "實際：\u2060221,184\u00a0位元組 (0x36000) · 需要：\u2060≥\u00a0225,280\u00a0位元組 (0x37000) · 缺少：\u20604,096\u00a0位元組 (0x1000)")]
    [InlineData(false, 0x37001L, null, new[] { 0x37000L, 0x40000L },
        "Actual:\u00a0225,281\u00a0bytes (0x37001) · Allowed:\u00a0225,280\u00a0bytes (0x37000) / 262,144\u00a0bytes (0x40000)")]
    [InlineData(true, 0x37001L, null, new[] { 0x37000L, 0x40000L },
        "實際：\u2060225,281\u00a0位元組 (0x37001) · 允許：\u2060225,280\u00a0位元組 (0x37000) / 262,144\u00a0位元組 (0x40000)")]
    public void BaseLengthRowNamesTypedLengths(bool chinese, long actual, long? required, long[]? allowed, string facts)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ShellTextResources text = ShellTextResources.For(language);
        const string space = CompositionAddressSpaceIds.ReferenceBase;
        CompositionIssue issue = new(CompositionIssueCodes.InputAddressSpaceLengthMismatch, "Opaque Base refusal", CompositionSlotIds.ReplaceBase);
        InputDiagnosticEvidence evidence = new(space, actual, required, required is { } end ? new ByteRange(0, end) : null, null, allowed);
        IssueListItem row = MergeIssueText.Format("base", CompiledInputArtifactInspectionFinding.FromIssue(issue, CompositionSlotIds.ReplaceBase, space,
            evidence), text, static _ => null);
        string sentence = text.GetInputIssueHelp(issue.Code, issue.Severity)!.Value.Detail;

        Assert.Equal(chinese ? "輸入檔大小不符。" : "The Input size does not match.", row.Sentence);
        Assert.Equal(new[] { facts, sentence }, row.DetailLines[1].Split(Environment.NewLine));
        // A row without evidence keeps the sentence alone.
        Assert.DoesNotContain(Environment.NewLine, sentence, StringComparison.Ordinal);
        CompositionRunReport report = ReportInputFeedbackTests.Report([issue], [new(0, CompositionSlotIds.ReplaceBase, evidence)]);
        ReportReviewViewModel review = ReportReviewViewModel.FromReportCancellable(report, "live", null, null, language,
            TestContext.Current.CancellationToken);
        string hint = chinese ? "請選擇大小符合要求的 BIN，再重試建置。" : "Select a BIN that matches the required size and retry Build.";
        Assert.Equal(new[] { facts, hint }, Assert.Single(review.Issues).Detail.Split(Environment.NewLine));
        Assert.Equal(hint, review.NextStepDetail);
        // The short-input row (item 20) keeps its approved decimal-only facts line.
        Assert.Contains(chinese ? "實際：\u20604,096\u00a0位元組 · 需要：\u2060≥\u00a024,576\u00a0位元組 · 缺少：\u206020,480\u00a0位元組"
            : "Actual:\u00a04,096\u00a0bytes · Required:\u00a0≥\u00a024,576\u00a0bytes · Missing:\u00a020,480\u00a0bytes",
            text.GetInputIssueHelp("input.source-view.incomplete", "error", new("dp-input", 4096, 24576, null, null))!.Value.Detail
                .Split(Environment.NewLine));
    }

    /// <summary>Live and reopened reports keep short-file facts out of the headline.</summary>
    [Theory]
    [InlineData(false, "tp-input", "TP BIN")]
    [InlineData(true, "tp-input", "TP BIN")]
    [InlineData(false, "dp-input", "DP BIN")]
    [InlineData(true, "dp-input", "DP BIN")]
    public void ShortReportSummaryKeepsFactsBelowHeadline(bool chinese, string inputId, string inputName)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        const string code = "input.source-view.incomplete";
        CompositionIssue issue = new(code, "Opaque short diagnostic", "source");
        InputDiagnosticSummary diagnostic = new(0, inputId, new(inputId, 1, 2, new ByteRange(0, 2), null));
        CompositionRunReport source = ReportInputFeedbackTests.Report([issue], [diagnostic]);
        ReportReviewViewModel live = ReportReviewViewModel.FromReportCancellable(source, "live",
            null, null, language, TestContext.Current.CancellationToken);
        ReportReviewViewModel reopened = ReportReviewViewModel.FromJson(ReportInputFeedbackTests.Json(source),
            "saved.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        string sentence = chinese ? "所選 BIN 太短。"
            : "The selected BIN is too short.";
        string expectedTitle = sentence;

        foreach (ReportReviewViewModel review in new[] { live, reopened })
        {
            ReportLineViewModel row = Assert.Single(review.Issues);
            Assert.Equal(expectedTitle, row.IssueSummary);
            Assert.Equal((chinese ? "錯誤：" : "Error: ") + expectedTitle, review.SummaryIssueDescriptions);
            Assert.Equal(code, row.Title);
            Assert.EndsWith(issue.Message, row.CodeBlock, StringComparison.Ordinal);
            Assert.Equal(issue.OperationId, row.Meta);
            Assert.Equal(1, review.BlockingIssueCount);
        }

        CompositionRunReport withoutEvidence = ReportInputFeedbackTests.Report([issue]);
        ReportReviewViewModel legacy = ReportReviewViewModel.FromJson(ReportInputFeedbackTests.Json(withoutEvidence),
            "legacy.json", language: language, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(chinese ? "所選 BIN 太短。" : "The selected BIN is too short.", Assert.Single(legacy.Issues).IssueSummary);
        Assert.DoesNotContain(inputName, legacy.SummaryIssueDescriptions, StringComparison.Ordinal);
    }

    /// <summary>Matching input cards retain the file name and the next step in either language and as the primary blocker.</summary>
    [Theory]
    [InlineData(false, "synthetic-input.bin", "Select a BIN with a valid IC count.")]
    [InlineData(true, "synthetic-input.bin", "請選擇 IC 數量有效的 BIN。")]
    public void ChipCountInputDetailSurvivesBuildProjection(bool chinese, string expectedFacts, string expectedAction)
    {
        string expectedDetail = expectedFacts + Environment.NewLine + expectedAction;
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            InputArtifactInspectionIssueCodes.TpChipCountRequired, AuthoringSlotLifecycle.Error), chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input, "source", "Opaque input detail", CapabilityReadinessNextAction.CorrectInput);
        CapabilityActionAvailability availability = new([new RankedBlocker(0, blocker)]);

        IssueCardViewModel input = Assert.IsType<IssueCardViewModel>(slot.IssueCard);
        IssueCardViewModel build = IssueCardViewModel.FromBuildAvailability(availability, [slot], text, false, string.Empty);

        Assert.Equal(expectedDetail, input.Action);
        Assert.Equal(input.Summary, build.Summary);
        Assert.Equal(expectedDetail, build.Action);
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountRequired, build.DiagnosticCode);
        Assert.True(slot.BlocksBuild);
        Assert.False(availability.IsAvailable);
    }

    /// <summary>Generic input errors retain the approved action and the existing blocking impact.</summary>
    [Theory]
    [InlineData(false, "Select another compatible BIN.")]
    [InlineData(true, "請改選相容的 BIN。")]
    public void GenericInputErrorKeepsBlockingAction(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            "OTHER_ERROR", AuthoringSlotLifecycle.Error), language == ShellLanguage.ChineseTraditional);

        Assert.EndsWith(expected, slot.IssueCard!.Action, StringComparison.Ordinal);
        Assert.True(slot.IssueCard.IsError);
        Assert.True(slot.BlocksBuild);
    }

    /// <summary>Stale-file guidance appears once and preserves the producer's blocking state.</summary>
    [Theory]
    [InlineData(false, "The file changed during inspection.\nSelect it again before Build.", "")]
    [InlineData(true, "檔案在檢查期間已變更。\n請重新選取後再建置。", "")]
    public void StaleInputKeepsBlockingSentence(bool chinese, string expected, string action)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var slot = new FirmwareSlotViewModel("source", "TP", "Select BIN", FirmwareSlotKind.Tp);
        ShellTextResources text = ShellTextResources.For(language);
        slot.ApplyExperienceText(text);
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, text.FirmwareInspectionStaleFileStatus);

        Assert.Equal(expected, slot.SemanticStateDetail);
        Assert.Equal(expected, slot.IssueCard!.Summary);
        Assert.Equal(action, slot.IssueCard.Action);
        Assert.True(slot.BlocksBuild);
        Assert.Equal(FirmwareInputInspectionSeverity.Blocking, slot.InputInspectionSeverity);
    }

    /// <summary>The approved CtrlRAM explanation preserves EOF and ignored-tail guidance.</summary>
    [Theory]
    [InlineData(false, "Use a complete base BIN; short files stop at their end and extra bytes are ignored.")]
    [InlineData(true, "請使用完整的基底 BIN；較短的檔案讀到結尾為止，超出的位元組會忽略。")]
    public void CtrlRamExplanationUsesApprovedSentence(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        Assert.Equal(expected, ShellTextResources.For(language).CtrlRamInputFilesDetail);
    }

    /// <summary>DiffNFMerge guidance uses only its declared prerequisite and keeps mapping facts.</summary>
    [Theory]
    [InlineData(false, "This CtrlRAM input requires DiffNFMerge output; select a BIN already generated by DiffNFMerge.")]
    [InlineData(true, "此 CtrlRAM 輸入需要 DiffNFMerge 輸出，請選擇已由 DiffNFMerge 產生的 BIN。")]
    public void DiffNfMergeGuidancePreservesTypedFacts(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var facts = new CtrlRamInputDescriptionFacts("NF_Ctrlram.bin",
            [new("NF", ReplaceRegionGroup.Master, 512, 0x1000, "NF")], true, "NF",
            [new("nf", ReplaceRegionGroup.Master, 0x1000, 512)]);
        ShellTextResources text = ShellTextResources.For(language);

        Assert.Equal(expected, text.GetCtrlRamGuidanceNote(facts));
        var ordinary = new CtrlRamInputDescriptionFacts(facts.SourceFileName, facts.Sections, false,
            facts.TitleStem, facts.InputGuidanceTargets);
        Assert.Empty(text.GetCtrlRamGuidanceNote(ordinary));
        Assert.Contains("NF_Ctrlram.bin", text.FormatCtrlRamTechnicalDescription(facts), StringComparison.Ordinal);
        Assert.Contains("0x1000", text.FormatCtrlRamTechnicalDescription(facts), StringComparison.Ordinal);
        Assert.Contains("512", text.GetCtrlRamGuidanceFacts(facts)[0].Value, StringComparison.Ordinal);
    }

    /// <summary>General mapping inspection messages preserve the typed issue and file-selection availability.</summary>
    [Theory]
    [InlineData(false, "authoring.general.selected-file-inspection-failed", "This file could not be read.\nFile: source.bin\nCheck read access and select the file again.")]
    [InlineData(true, "authoring.general.selected-file-inspection-failed", "無法讀取此檔案。\n檔案：source.bin\n請確認讀取權限後重新選取。")]
    [InlineData(false, "authoring.general.selected-file-snapshot-required", "This file has not been inspected.\nFile: source.bin\nSelect the file again.")]
    [InlineData(true, "authoring.general.selected-file-snapshot-required", "此檔案尚未檢查。\n檔案：source.bin\n請重新選取檔案。")]
    [InlineData(false, GeneralAuthoringIssueCodes.FileSizeExceeded, "A selected file is larger than allowed.\nFile: source.bin\nSelect a smaller file.")]
    [InlineData(true, GeneralAuthoringIssueCodes.FileSizeExceeded, "所選檔案超過允許的大小。\n檔案：source.bin\n請改選較小的檔案。")]
    public void GeneralInspectionSentencePreservesIssue(bool chinese, string code, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        GeneralMergeMappingViewModel row = new("mapping", 1, ShellTextResources.For(language)) { FilePath = @"C:\data\source.bin" };
        var issue = new GeneralSelectedFileInspectionIssue(code, "Original diagnostic", "mapping");
        row.ApplyFileInspection(null, issue);

        Assert.Equal(expected, row.InspectionIssueMessage);
        Assert.Same(issue, row.InspectionIssue);
        Assert.True(row.HasInspectionIssue);
        Assert.Null(row.AcceptedFileStamp);
        Assert.True(row.CanSelectFile);
    }

    /// <summary>Unknown General codes retain their original diagnostic verbatim.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownGeneralInspectionPreservesOriginal(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var issue = new GeneralSelectedFileInspectionIssue("future-code", "Opaque diagnostic 0x1234", "mapping");
        Assert.Equal(issue.Message, ShellTextResources.For(language).GetGeneralSelectedFileInspectionIssue(issue, "source.bin"));
    }

    /// <summary>Creates typed terminal input facts, including a pre-content read failure.</summary>
    private static AuthoringInputSlotStatus Status(string code, AuthoringSlotLifecycle lifecycle, bool unreadable)
    {
        return unreadable ? new AuthoringInputSlotStatus(
            new CapabilityRouteIdentity("NT51929", ExperienceIds.StandardMerge, "none", "default"),
            new ResolutionToken("approved-messages"), new AuthoringRevision(1), new string('a', 64), new string('b', 64),
            new InputSelectionMemberReadiness("source", true, ResolvedChildReadiness.Ready, true, null, null),
            "source", AuthoringSlotLifecycle.Error, null, null, selectedPathHint: "selected.bin",
            preContentIssue: (code, CompiledInputArtifactInspectionNextAction.SelectReadableInput))
            : StandardMergeFeedbackTests.Status(code, lifecycle);
    }
}
