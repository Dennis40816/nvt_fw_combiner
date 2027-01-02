// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>DP and TP slots show the footer they carry, and the Build with the footer switched off equals the complete Golden.</summary>
    [Fact]
    public async Task MergeSlotsShowInputFootersAndBuildThePayload()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("ui-merge-input-footer");
        JsonElement goldenCase = golden.CaseByIc("51951", "51951-dp-512k");
        JsonElement inputs = goldenCase.GetProperty("inputs");
        byte[] dp = File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("dp-input")));
        byte[] tp = File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("tp-input")));
        MainWindowViewModel viewModel = await SelectMergeInputsAsync(workspace, "NT51951",
            ChecksumFooter.AppendTo(dp), ChecksumFooter.AppendTo(tp));

        foreach (string slotId in new[] { Domain.Composition.CompositionSlotIds.MergeDp, Domain.Composition.CompositionSlotIds.MergeTp })
        {
            FirmwareSlotViewModel slot = viewModel.Merge.MergeSlots.Single(slot => slot.SlotId == slotId);
            Assert.Equal(["0x0 checksum32", "2026-12-11", "15:30:00"], slot.FirmwareFacts
                .Where(static fact => fact.Label.StartsWith("INX Footer", StringComparison.Ordinal))
                .Take(3).Select(static fact => fact.Value));
        }

        IEnumerable<FirmwareSlotFactViewModel> facts = viewModel.Merge.MergeSlots.SelectMany(static slot => slot.FirmwareFacts);
        Assert.Contains(facts, static fact => fact.Label == "DP Version" && fact.Value == "D05-00");
        Assert.Contains(facts, static fact => fact.Label == "Event Buffer Version" && fact.Value == "Common (0x84)");
        Assert.True(viewModel.Merge.CanBuildMerge);
        string outputPath = workspace.PathFor("merge.bin");
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(viewModel.OutputDelivery.VendorOptions.ShowsBaseFooter);
        viewModel.OutputDelivery.VendorOptions.RecalculateFooter = false;
        await viewModel.ConfirmLooseBuildAsync(outputPath);
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        GoldenAssert.AssertEqualsGolden(golden.ReadExpectedOutput(goldenCase), File.ReadAllBytes(outputPath));
    }

    /// <summary>A DP selected first with a footer keeps choosing the map by payload length when TP is added.</summary>
    [Theory]
    [InlineData(0x40000)]
    [InlineData(0x80000)]
    [InlineData(0x100000)]
    public async Task DpFooterKeepsTheMergeBuildableWhenTpFollows(int dpLength)
    {
        using var workspace = TempWorkspace.Create("ui-merge-footer-capacity");
        byte[] dp = new byte[dpLength];
        byte[] tp = new byte[0x3F000];
        tp[0x3A000 + FirmwareConfigLayout.FirmwareVersionOffset] = 0x56;
        tp[0x3A000 + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xA9;
        tp[0x3A000 + FirmwareConfigLayout.ChipNumberOffset] = 1;
        "\0NVT"u8.CopyTo(tp.AsSpan(0x3A000 + 0xFFC));

        MainWindowViewModel viewModel = await SelectMergeInputsAsync(workspace, "NT51928BT", ChecksumFooter.AppendTo(dp), tp);

        Assert.True(viewModel.Merge.CanBuildMerge);
        Assert.All(viewModel.Merge.MergeSlots.Where(static slot => slot.HasFile),
            static slot => Assert.False(slot.CurrentInspectionProjection?.InputSlotStatus?.BlocksBuild));
    }

    /// <summary>A footer value that does not match its payload blocks the slot and the Build, and Issues names the footer.</summary>
    [Fact]
    public async Task WrongInputFooterValueBlocksTheMergeBuild()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("ui-merge-wrong-footer");
        JsonElement inputs = golden.CaseByIc("51951", "51951-dp-512k").GetProperty("inputs");
        byte[] dp = ChecksumFooter.AppendTo(File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("dp-input"))));
        dp[^8] ^= 1;

        MainWindowViewModel viewModel = await SelectMergeInputsAsync(workspace, "NT51951", dp,
            File.ReadAllBytes(golden.ManifestPath(inputs.GetProperty("tp-input"))));

        Assert.False(viewModel.Merge.CanBuildMerge);
        FirmwareSlotViewModel dpSlot = viewModel.Merge.MergeSlots.Single(static slot => slot.SlotId == Domain.Composition.CompositionSlotIds.MergeDp);
        Assert.True(dpSlot.CurrentInspectionProjection?.InputSlotStatus?.BlocksBuild);
        Assert.Equal("The INX Footer value does not match the file.", dpSlot.InputInspectionStatus);
        IssueListItem issue = Assert.Single(viewModel.Merge.Issues.Projection.Model!.Issues);
        Assert.Equal(dpSlot.InputInspectionStatus, issue.Sentence);
        Assert.Equal("INX Footer (last 16 bytes): differs from the calculated value",
            issue.Message?.ValueSentence);
        Assert.Equal("Select a BIN with a correct INX Footer, or one without an INX Footer.", issue.Message?.Action);
        Assert.StartsWith("dp.bin", issue.Message?.LocationText, StringComparison.Ordinal);
        // No shipped profile can reach this refusal, so only its wording is checked.
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional })
        {
            _ = Assert.NotNull(ShellTextResources.For(language).GetInputIssueHelp("input.vendor-footer.calculation-failed", "error"));
        }
    }

    /// <summary>A wrong footer on the CtrlRAM Replace Base keeps a reason and a remedy in Issues.</summary>
    [Fact]
    public async Task WrongBaseFooterValueKeepsReasonAndRemedyInReplaceIssues()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("ui-replace-wrong-footer");
        byte[] flash = ChecksumFooter.AppendTo(golden.ReadExpectedOutput(golden.CaseByIc("51951", "51951-dp-512k")));
        flash[^8] ^= 1;

        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51951";
        await viewModel.WorkflowSession.SetSlotFileAsync(
            Domain.Composition.CompositionSlotIds.ReplaceBase, workspace.Write("base.bin", flash), TestContext.Current.CancellationToken);

        IssueListItem issue = Assert.Single(viewModel.Replace.Issues.Projection.Model!.Issues);
        Assert.Equal("The INX Footer value does not match the file.", issue.Sentence);
        Assert.Equal("INX Footer (last 16 bytes): differs from the calculated value",
            issue.Message?.ValueSentence);
        Assert.Equal("Select a BIN with a correct INX Footer, or one without an INX Footer.", issue.Message?.Action);
    }

    private static async Task<MainWindowViewModel> SelectMergeInputsAsync(
        TempWorkspace workspace, string icId, byte[] dp, byte[] tp)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = icId;
        await viewModel.WorkflowSession.SetSlotFileAsync(
            Domain.Composition.CompositionSlotIds.MergeDp, workspace.Write("dp.bin", dp), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            Domain.Composition.CompositionSlotIds.MergeTp, workspace.Write("tp.bin", tp), TestContext.Current.CancellationToken);
        return viewModel;
    }
}
