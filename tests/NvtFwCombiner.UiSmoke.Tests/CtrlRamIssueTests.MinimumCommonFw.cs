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
        string detail = Assert.IsType<IssueCardViewModel>(slot.IssueCard).Summary;
        Assert.Contains(sentence, detail, StringComparison.Ordinal);
        Assert.DoesNotContain("below the minimum supported version", detail, StringComparison.Ordinal);
        Assert.Contains(host.Shell.Replace.Issues.Projection.Model!.Issues, item => item.Sentence == sentence);
    }

    /// <summary>A DP too short for the selected LDC data is named in both UI languages.</summary>
    [Theory]
    [InlineData(false, "The DP file is too short to hold the LDC data for NT51951, which ends at 0x5E000.")]
    [InlineData(true, "DP 檔案太短，放不下 NT51951 的 LDC 資料（LDC 資料結束於 0x5E000）。")]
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
