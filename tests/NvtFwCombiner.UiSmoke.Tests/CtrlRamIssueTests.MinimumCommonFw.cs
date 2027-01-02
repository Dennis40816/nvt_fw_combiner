using Avalonia.Headless.XUnit;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>A Base below the minimum Common FW is refused with the localized sentence on its card and in the list.</summary>
    [AvaloniaTheory]
    [InlineData(false, "TP FWConfig Common FW version must be at least 1.0.0.")]
    [InlineData(true, "TP FWConfig 的 Common FW 版本必須至少為 1.0.0。")]
    public async Task BelowMinimumCommonFwShowsLocalizedRefusal(bool chinese, string sentence)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51950";
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("base.bin", CreateUiAbTpImage(0x42, 0, 0, 9, 9, 0x1234)), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        FirmwareSlotViewModel slot = host.Shell.Replace.ReplaceBaseSlot;
        Assert.False(host.Shell.Replace.CanBuildReplace);
        Assert.Contains(slot.InputAuthoringIssues,
            issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported);
        IssueCardViewModel card = Assert.IsType<IssueCardViewModel>(slot.IssueCard);
        Assert.Equal(chinese ? "TP 的 Common FW 版本太舊。" : "The TP Common FW version is too old.", card.Summary);
        Assert.Equal(chinese
            ? $"base.bin · 需要 1.0.0 以上版本。{Environment.NewLine}請改選其他 {slot.Title} 檔案。"
            : $"base.bin · Version 1.0.0 or later is required.{Environment.NewLine}Select a different {slot.Title} file.", card.Action);
        Assert.DoesNotContain("below the minimum supported version", card.VisibleText, StringComparison.Ordinal);
        Assert.Contains(host.Shell.Replace.Issues.Projection.Model!.Issues, item => item.Sentence == sentence);
    }

    /// <summary>An unreadable Common FW version names the selected BIN without guessing the version.</summary>
    [Theory]
    [InlineData(false, "The TP Common FW version could not be read.", "Select a complete, compatible BIN.")]
    [InlineData(true, "無法讀取 TP 的 Common FW 版本。", "請選擇完整且相容的 BIN。")]
    public void UnreadableCommonFwNamesTheInput(bool chinese, string title, string action)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FirmwareSlotViewModel slot = new("merge-tp", "TP BIN", "Select BIN", FirmwareSlotKind.Tp) { FilePath = @"C:\data\tp.bin" };
        slot.ApplyExperienceText(text);
        FirmwareInspectionProjection.ApplyAuthoringIssues(slot, [new CompositionIssue(CompositionIssueCodes.CommonFwVersionRequired, "Raw")], text);

        Assert.Equal($"{title}{Environment.NewLine}tp.bin{Environment.NewLine}{action}", slot.SemanticStateText);
    }

    /// <summary>A DP too short for the selected LDC data is named in both UI languages.</summary>
    [Theory]
    [InlineData(false, "The DP file is too short to hold the LDC data.")]
    [InlineData(true, "DP 檔案太短，放不下 LDC 資料。")]
    public void DpTooShortForLdcShowsLocalizedRefusal(bool chinese, string sentence)
    {
        var issue = new CompositionIssue("STANDARD_LDC_DP_TOO_SHORT", "short", arguments: ["NT51951", "0x5E000"]);

        Assert.Equal(sentence, AuthoringIssueText.FindPublished(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English, issue));
    }

    /// <summary>An AB refusal keeps its bank in front of the localized sentence.</summary>
    [Fact]
    public void BelowMinimumCommonFwSentenceKeepsTheAbBank()
    {
        var issue = new CompositionIssue(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
            "b-bank: below minimum", arguments: ["profile.v2.compile.common-fw-version-below-minimum", "b-bank"]);

        Assert.Equal("b-bank: TP FWConfig Common FW version must be at least 1.0.0.",
            AuthoringIssueText.FindPublished(ShellLanguage.English, issue));
    }
}
