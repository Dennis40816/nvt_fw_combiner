using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Input cards render only localized guidance and facts already supplied by inspection.</summary>
public sealed class InputMessageFormatTests
{
    private static readonly long[] DpExpectedLengths = [4096];

    /// <summary>Only the prerequisite failure names the dependent input.</summary>
    [Theory]
    [InlineData(false, InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable, "InputIssuePrerequisiteUnavailable", "InputIssuePrerequisiteUnavailableDetail")]
    [InlineData(true, InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable, "InputIssuePrerequisiteUnavailable", "InputIssuePrerequisiteUnavailableDetail")]
    [InlineData(false, "input.binding.missing", "InputIssueMissing", "InputIssueMissingDetail")]
    [InlineData(true, "input.binding.missing", "InputIssueMissing", "InputIssueMissingDetail")]
    public void OnlyPrerequisiteErrorsNameTheDependentInput(bool chinese, string code, string headlineKey, string actionKey)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(
            StandardMergeFeedbackTests.Status(code, AuthoringSlotLifecycle.Error), chinese);
        IssueCardViewModel card = Assert.IsType<IssueCardViewModel>(slot.IssueCard);
        string[] lines = Lines(card.VisibleText);

        string[] expected = code == InputArtifactInspectionIssueCodes.CompilationPrerequisiteUnavailable
            ? [text.Get(headlineKey), chinese ? "需要此 BIN 的輸入為 TP BIN。" : "Required by TP BIN.", text.Get(actionKey)]
            : [text.Get(headlineKey), text.Get(actionKey)];
        Assert.Equal(expected, lines);
        Assert.Equal(code, card.DiagnosticCode);
        Assert.DoesNotContain(code, card.VisibleText, StringComparison.Ordinal);
        Assert.True(slot.BlocksBuild);
    }

    /// <summary>The IC count errors keep the selected file name between the headline and the next step.</summary>
    [Theory]
    [InlineData(false, InputArtifactInspectionIssueCodes.TpChipCountRequired, "InputIssueTpChipCountRequired")]
    [InlineData(true, InputArtifactInspectionIssueCodes.TpChipCountRequired, "InputIssueTpChipCountRequired")]
    [InlineData(false, InputArtifactInspectionIssueCodes.TpChipCountUnreadable, "InputIssueTpChipCountUnreadable")]
    [InlineData(true, InputArtifactInspectionIssueCodes.TpChipCountUnreadable, "InputIssueTpChipCountUnreadable")]
    public void ChipCountErrorsKeepTheirFactLine(bool chinese, string code, string headlineKey)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(
            StandardMergeFeedbackTests.Status(code, AuthoringSlotLifecycle.Error), chinese);
        string[] lines = Lines(Assert.IsType<IssueCardViewModel>(slot.IssueCard).VisibleText);

        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Get(headlineKey), lines[0]);
        Assert.Equal(slot.DisplayName, lines[1]);
        Assert.Equal(text.Get(headlineKey + "Detail"), lines[2]);
    }

    /// <summary>Partial evidence names the selected file without exposing its full path or inventing expectations.</summary>
    [Theory]
    [InlineData(false, "input.inspection.extension-not-accepted", "InputIssueExtensionRejected")]
    [InlineData(true, "input.inspection.extension-not-accepted", "InputIssueExtensionRejected")]
    [InlineData(false, "input.inspection.source-unreadable", "InputIssueUnreadable")]
    [InlineData(true, "input.inspection.source-unreadable", "InputIssueUnreadable")]
    [InlineData(false, "input.artifact.read-failed", "InputIssueUnreadable")]
    [InlineData(true, "input.artifact.read-failed", "InputIssueUnreadable")]
    [InlineData(false, CompositionIssueCodes.InputAddressSpaceLengthMismatch, "InputIssueSizeMismatch")]
    [InlineData(true, CompositionIssueCodes.InputAddressSpaceLengthMismatch, "InputIssueSizeMismatch")]
    [InlineData(false, "future-input-error", "InputIncompatible")]
    [InlineData(true, "future-input-error", "InputIncompatible")]
    public void PartialErrorsNameOnlySelectedFile(bool chinese, string code, string headlineKey)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(
            StandardMergeFeedbackTests.Status(code, AuthoringSlotLifecycle.Error), chinese);
        IssueCardViewModel card = Assert.IsType<IssueCardViewModel>(slot.IssueCard);
        string[] lines = Lines(card.VisibleText);

        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Format(headlineKey, slot.Title), lines[0]);
        Assert.Equal(slot.DisplayName, lines[1]);
        Assert.NotEmpty(lines[2]);
        Assert.DoesNotContain(slot.FilePath!, card.VisibleText, StringComparison.Ordinal);
        Assert.Equal(code, card.DiagnosticCode);
    }

    /// <summary>A changed input displays the inspected hash without claiming a current hash.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangedInputShowsInspectedHash(bool chinese)
    {
        const string code = "input.artifact.content-snapshot-mismatch";
        AuthoringInputSlotStatus status = StandardMergeFeedbackTests.Status(code, AuthoringSlotLifecycle.Error);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(status, chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string[] lines = Lines(slot.SemanticStateText);

        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Get("InputIssueChanged"), lines[0]);
        Assert.Equal(slot.DisplayName + " · " + text.Format("InputIssueInspectedHash", status.FileStamp!.Value.Sha256[..16] + "…"), lines[1]);
        Assert.Equal(text.Get("InputIssueChangedDetail"), lines[2]);
    }

    /// <summary>Each uniform-content code uses its supplied byte and source range below the headline.</summary>
    [Theory]
    [InlineData(false, "DP", 0)]
    [InlineData(true, "DP", 0)]
    [InlineData(false, "TP", 165)]
    [InlineData(true, "TP", 165)]
    [InlineData(false, "LDC", 255)]
    [InlineData(true, "LDC", 255)]
    public void UniformWarningsKeepByteAndRangeOnSecondLine(bool chinese, string role, int value)
    {
        string code = role + "_UNIFORM_CONTENT_WARNING";
        var evidence = new InputDiagnosticEvidence("source", null, null, new ByteRange(0, 2), (byte)value);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            code, AuthoringSlotLifecycle.Warning, evidence: evidence), chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string[] lines = Lines(slot.SemanticStateText);

        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Format("InputIssueUniformValue", role), lines[0]);
        Assert.Contains(slot.DisplayName, lines[1], StringComparison.Ordinal);
        Assert.Contains($"0x{value:X2}", lines[1], StringComparison.Ordinal);
        Assert.Equal($"{slot.DisplayName} · [0x0, 0x2) · " + (chinese ? $"全為 0x{value:X2}" : $"All bytes are 0x{value:X2}"), lines[1]);
        Assert.Equal(text.Get("InputIssueUniformValueDetail"), lines[2]);
        Assert.False(slot.BlocksBuild);
        Assert.Equal(code, slot.IssueCard!.DiagnosticCode);
        string detail = text.GetInputIssueHelp(code, "warning", evidence)!.Value.Detail;
        Assert.StartsWith(chinese ? $"位元組值：\u20600x{value:X2} · " : $"Byte\u00a0value:\u00a00x{value:X2} · ",
            detail, StringComparison.Ordinal);
    }

    /// <summary>Short-file facts survive the exact slot-to-Build projection without another inspection.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShortInputFactsAndActionSurviveBuildProjection(bool chinese)
    {
        var evidence = new InputDiagnosticEvidence("source", 2, 3, new ByteRange(0, 3), null);
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            "input.source-view.incomplete", AuthoringSlotLifecycle.Error, 2, 3, evidence), chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input, "source", "Raw Application detail", CapabilityReadinessNextAction.CorrectInput);
        CapabilityActionAvailability availability = new([new RankedBlocker(0, blocker)]);
        IssueCardViewModel build = IssueCardViewModel.FromBuildAvailability(availability, [slot], text, false, string.Empty);
        string[] lines = Lines(build.VisibleText);

        Assert.Equal(slot.IssueCard!.VisibleText, build.VisibleText);
        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Get("InputTooShortStatus"), lines[0]);
        Assert.Contains(slot.DisplayName, lines[1], StringComparison.Ordinal);
        Assert.Contains("2\u00a0" + text.Get("InputIssueBytesUnit"), lines[1], StringComparison.Ordinal);
        Assert.Contains("3\u00a0" + text.Get("InputIssueBytesUnit"), lines[1], StringComparison.Ordinal);
        Assert.EndsWith(chinese ? "需要範圍 [0x0, 0x3)" : "Required range [0x0, 0x3)", lines[1], StringComparison.Ordinal);
        Assert.Equal(text.Get("InputIssueTooShortDetail"), lines[2]);
        Assert.Equal("input.source-view.incomplete", build.DiagnosticCode);
        Assert.DoesNotContain(blocker.Message, build.VisibleText, StringComparison.Ordinal);
    }

    /// <summary>Warnings without optional byte or range evidence retain only the file name as a fact.</summary>
    [Theory]
    [InlineData(false, "TP_UNIFORM_CONTENT_WARNING", "InputIssueRepeatedData")]
    [InlineData(true, "TP_UNIFORM_CONTENT_WARNING", "InputIssueRepeatedData")]
    [InlineData(false, "future-warning", "InputCardWarning")]
    [InlineData(true, "future-warning", "InputCardWarning")]
    public void WarningFallbackDoesNotInventByteOrRange(bool chinese, string code, string headlineKey)
    {
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(
            StandardMergeFeedbackTests.Status(code, AuthoringSlotLifecycle.Warning), chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string[] lines = Lines(slot.SemanticStateText);

        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Format(headlineKey, headlineKey == "InputIssueRepeatedData" ? "TP" : slot.Title), lines[0]);
        Assert.Equal(slot.DisplayName, lines[1]);
        Assert.DoesNotContain("0x", slot.SemanticStateText, StringComparison.Ordinal);
        Assert.DoesNotContain(code, slot.SemanticStateText, StringComparison.Ordinal);
        Assert.Equal(code, slot.IssueCard!.DiagnosticCode);
        Assert.False(slot.BlocksBuild);
    }

    /// <summary>Inspection failure identifies the file and keeps the diagnostic on hover.</summary>
    [Theory]
    [InlineData(false, "Inspection did not finish.", "Select Retry.")]
    [InlineData(true, "檢查未完成。", "請按「重試」。")]
    public async Task InspectionFailureKeepsTypeOnHover(bool chinese, string headline, string action)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        WorkflowInspectionLifecycle lifecycle = new();
        _ = await lifecycle.StartAsync(text,
            static (_, _, _) => Task.FromResult(new WorkflowInspectionOperationResult(false, "IOException", FileNames: "base.bin")),
            TestContext.Current.CancellationToken);

        Assert.Equal(headline, lifecycle.Loading.Title);
        Assert.Equal([chinese ? "檔案：base.bin" : "File: base.bin", action], Lines(lifecycle.Loading.Detail));
        Assert.Equal("IOException", lifecycle.Loading.HiddenDetail);
        Assert.DoesNotContain("IOException", lifecycle.Loading.AccessibleStatus, StringComparison.Ordinal);
    }

    /// <summary>Saved settings guidance names the inactive draft and tells the user how to apply it.</summary>
    [Theory]
    [InlineData(false, "The saved Event Buffer Format configuration cannot be used.\nDisplayed draft: not active\nReview the draft and select Save and apply.")]
    [InlineData(true, "已儲存的事件緩衝區格式設定無法使用。\n畫面中的草稿：尚未生效\n請確認草稿後按「儲存並套用」。")]
    public void SavedConfigurationExplainsHowToApplyDraft(bool chinese, string expected)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

        Assert.Equal(expected, text.EventBufferFormatInvalidLabel);
    }

    /// <summary>The nonstandard DP warning displays actual and expected lengths only below its localized headline.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DpSizeWarningKeepsLengthsAndFileOnSecondLine(bool chinese)
    {
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            "DP_NONSTANDARD_SIZE_WARNING", AuthoringSlotLifecycle.Warning, actualLength: 4097,
            expectedOuterLengths: DpExpectedLengths), chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        string[] lines = Lines(slot.SemanticStateText);

        Assert.Equal(3, lines.Length);
        Assert.Equal(text.Get("DpSizeMismatch"), lines[0]);
        Assert.Equal(slot.DisplayName + " · " + text.Format("DpSizeActualAndExpected",
            4097L.ToString("N0", CultureInfo.CurrentCulture), 4096L.ToString("N0", CultureInfo.CurrentCulture)), lines[1]);
        Assert.Equal(text.Get("DpSizeWarningAction"), lines[2]);
        Assert.False(slot.BlocksBuild);
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", slot.IssueCard!.DiagnosticCode);
    }

    /// <summary>A blocked selection does not expose the producer's English reason.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockedSelectionUsesLocalizedReason(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        InputSelectionMemberReadiness member = new("source", true, ResolvedChildReadiness.Blocked,
            true, "Opaque Application English", null);
        string message = text.GetDpInputSelectionReadinessDetail(member);

        Assert.Equal(chinese ? "此輸入阻擋建置。\n請為此輸入改選其他 BIN。"
            : "This Input blocks Build.\nSelect another BIN for this Input.", message);
        Assert.Equal(message.Replace("\n", "\nselected.bin\n", StringComparison.Ordinal),
            text.GetDpInputSelectionReadinessDetail(member, "selected.bin"));
        Assert.Equal(2, Lines(message).Length);
        Assert.DoesNotContain(member.Reason!, message, StringComparison.Ordinal);
    }

    /// <summary>Unknown version information remains a warning and adds no invented version or range.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownVersionKeepsBuildAvailableAndOneNextStep(bool chinese)
    {
        FirmwareSlotViewModel slot = StandardMergeFeedbackTests.Slot(StandardMergeFeedbackTests.Status(
            InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, AuthoringSlotLifecycle.Warning), chinese);
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

        Assert.Equal(text.AbUnknownVersionWarning, slot.SemanticStateText);
        Assert.Equal(2, Lines(slot.SemanticStateText).Length);
        Assert.Empty(slot.IssueCard!.Action);
        Assert.Equal(InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, slot.IssueCard.DiagnosticCode);
        Assert.False(slot.BlocksBuild);
    }

    private static string[] Lines(string value)
    {
        return value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }
}
