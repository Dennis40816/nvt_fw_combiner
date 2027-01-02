using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Surviving Replace workflows and Standard DP perspective smoke coverage.</summary>
public sealed partial class ReplaceSurfaceCompatibilityTests
{
    /// <summary>Verifies NT51950 CtrlRAM Replace does not draw a max-length range before the base BIN is selected.</summary>
    [Fact]
    public void Nt51950CtrlRamCoverageWaitsForSelectedBaseLength()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.WorkflowSession.SelectedIc = "NT51950";
        OpenReplace(viewModel, Domain.Composition.ExperienceIds.CtrlRamReplace);

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Replace.OutputLayout.Current.Panel);
        Assert.Null(panel.Layout);
        Assert.Empty(panel.Nodes);
        Assert.Equal("Waiting for Base BIN", viewModel.Replace.OutputLayout.Current.RangeLabel);
        Assert.Equal("Waiting for Base BIN", panel.Notice!.Title);
        Assert.Contains("Base BIN", panel.Notice.Reason, StringComparison.Ordinal);

        viewModel.SelectedLanguage = "Traditional Chinese";

        panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Replace.OutputLayout.Current.Panel);
        Assert.Null(panel.Layout);
        Assert.Empty(panel.Nodes);
        Assert.Equal("等待 Base BIN", panel.Notice!.Title);
        Assert.Contains("載入並檢查 Base BIN", panel.Notice.Reason, StringComparison.Ordinal);
    }

    /// <summary>The DP notice explains the missing input before the output size is known.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void DpPerspectiveMergeCoverageWaitsForSelectedDpLength(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = icId;

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Merge.OutputLayout.Current.Panel);
        Assert.Null(panel.Layout);
        Assert.Empty(panel.Nodes);
        Assert.Equal("Waiting for DP BIN", viewModel.Merge.OutputLayout.Current.RangeLabel);
        Assert.Equal("Waiting for DP BIN", panel.Notice!.Title);
        Assert.Contains("DP BIN", panel.Notice.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("Preserved", panel.Notice.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("CopyRange", panel.Notice.Reason, StringComparison.Ordinal);
        Assert.DoesNotContain("Copies source", panel.Notice.Reason, StringComparison.Ordinal);
    }

    /// <summary>DP owns the customer information beyond the unfilled TP window.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000)]
    [InlineData("NT51951", 0x80000)]
    public void DpPerspectiveCoverageUsesWriterColorsAndProtectedCustomerInformation(string icId, int capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-initial");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = icId;
        viewModel.SetSlotFile("merge-dp", workspace.Write("dp.bin", new byte[capacity]));

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Merge.OutputLayout.Current.Panel);
        Assert.Equal($"0x00000-0x{capacity - 1:X5} (len 0x{capacity:X})", panel.RangeLabel);
        OutputLayoutNodeViewModel dp = Assert.Single(panel.Nodes, node => node.Node.File == MemoryArtifactKind.Dp);
        Assert.Equal("DP BIN", dp.DisplayName);
        Assert.Equal("NfcMemoryDpFillBrush", dp.FillBrushKey);
        Assert.Equal(["0x00000–0x09FFF", $"0x37000–0x{capacity - 1:X5}"], dp.Ranges);
        OutputLayoutNodeViewModel customer = Assert.Single(dp.Children, node => node.AddressText == "0x37000–0x37FFF");
        Assert.Contains(new MemoryRegionFact("From", "DP BIN"), customer.Facts);
        Assert.Equal("NfcMemoryDpFillBrush", customer.FillBrushKey);
        OutputLayoutNodeViewModel gap = Assert.Single(panel.Nodes, node => node.IsHatched);
        Assert.Equal("0x0A000–0x36FFF", gap.AddressText);
        Assert.Equal("Unassigned", gap.DisplayName);
        Assert.Equal("NfcMemoryNeutralFillBrush", gap.FillBrushKey);
        Assert.Contains(new MemoryRegionFact("Initialization", "0xFF"), gap.Facts);
    }

    /// <summary>Switching languages updates gap names and facts while retaining the same ranges and colors.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000)]
    [InlineData("NT51951", 0x80000)]
    public void DpPerspectiveCoverageRelocalizesVisibleAndAccessibleDetails(string icId, int capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-memory-language");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = icId;
        viewModel.SetSlotFile("merge-dp", workspace.Write("dp.bin", new byte[capacity]));
        OutputLayoutPanelModel original = Assert.IsType<OutputLayoutPanelModel>(viewModel.Merge.OutputLayout.Current.Panel);
        Assert.StartsWith("Unassigned, 0x0A000–0x36FFF, 180 KiB",
            Assert.Single(original.Nodes, node => node.IsHatched).AccessibleName, StringComparison.Ordinal);

        viewModel.SelectedLanguage = "Traditional Chinese";

        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Merge.OutputLayout.Current.Panel);
        Assert.Equal(original.Nodes.SelectMany(node => node.Ranges), panel.Nodes.SelectMany(node => node.Ranges));
        Assert.Equal(original.Nodes.Select(node => node.FillBrushKey), panel.Nodes.Select(node => node.FillBrushKey));
        OutputLayoutNodeViewModel gap = Assert.Single(panel.Nodes, node => node.IsHatched);
        Assert.StartsWith("未指派, 0x0A000–0x36FFF, 180 KiB", gap.AccessibleName, StringComparison.Ordinal);
        Assert.Contains(new MemoryRegionFact("初始化", "0xFF"), gap.Facts);
    }

    /// <summary>DP inputs do not display an undeclared IC-specific container hint.</summary>
    [Fact]
    public void DpSlotsDoNotInventInitialCodeAndLdcHint()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51951";
        viewModel.ShowMergeCommand.Execute(null);

        FirmwareSlotViewModel mergeDp = Assert.Single(
            viewModel.Merge.MergeSlots,
            slot => slot.SlotId == Domain.Composition.CompositionSlotIds.MergeDp);
        Assert.DoesNotContain("Initial Code + LDC", mergeDp.Description, StringComparison.Ordinal);

        viewModel.WorkflowSession.SelectedIc = "NT51950";
        Assert.Equal(Domain.Composition.ExperienceIds.StandardMerge, viewModel.Merge.SelectedMergeMode);
        Assert.DoesNotContain("Initial Code + LDC", viewModel.Merge.MergeSlots.Single(
            slot => slot.SlotId == Domain.Composition.CompositionSlotIds.MergeDp).Description, StringComparison.Ordinal);
    }

    /// <summary>Verifies Replace Build validates the current file set without a separate manual Preview.</summary>
    [Fact]
    public async Task BuildReplaceValidatesCurrentInputsWithoutManualPreview()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-replace-gate");
        string basePath = workspace.Write("base.bin", ReadCtrlRamReference());
        string replacementPath = workspace.Write("replacement-dp.bin", ReadCtrlRamNormalSource());
        string replacementPath2 = workspace.PathFor("replacement-dp-copy.bin");
        string outputPath = workspace.PathFor("blocked-output.bin");
        File.Copy(replacementPath, replacementPath2);

        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        OpenReplace(viewModel, Domain.Composition.ExperienceIds.CtrlRamReplace);
        viewModel.SetSlotFile("replace-base", basePath);
        viewModel.SetSlotFile("replace-ctrlram-normal", replacementPath);

        Assert.True(viewModel.Replace.PreviewReplaceCommand.CanExecute(null));
        Assert.True(viewModel.Replace.CanBuildReplace);

        viewModel.SetSlotFile("replace-ctrlram-normal", replacementPath2);

        Assert.True(viewModel.Replace.PreviewReplaceCommand.CanExecute(null));
        Assert.True(viewModel.Replace.CanBuildReplace);
        Assert.True(viewModel.Replace.BuildReplaceCommand.CanExecute(null));

        Assert.True(await viewModel.Replace.RequestCtrlRamBuildSettingsAsync());
        await viewModel.ConfirmLooseBuildAsync(outputPath);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.True(File.Exists(outputPath), outputPath);
        Assert.True(viewModel.Reports.HasLoadedReport);
        Assert.True(viewModel.Reports.CanOpenReport);
        Assert.False(viewModel.Reports.LoadedReport.HasPrimaryIssue);
    }

    /// <summary>CtrlRAM rejects an invalid required Base and relocalizes its terminal blocking diagnostic.</summary>
    [Fact]
    public async Task PreviewCtrlRamRejectsUnsupportedBaseAndRelocalizesDiagnostic()
    {
        using var workspace = TempWorkspace.Create("ctrlram-invalid-base");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.Replace.SelectedReplaceMode = Domain.Composition.ExperienceIds.CtrlRamReplace;
        viewModel.SetSlotFile("replace-base", workspace.Write("base.bin", new byte[0x60000]));
        viewModel.SetSlotFile("replace-ctrlram-normal", workspace.Write("ctrlram.bin", new byte[0x1000]));

        await viewModel.Replace.PreviewReplaceCommand.ExecuteAsync(null);

        Assert.False(viewModel.Replace.CanBuildReplace);
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
        Assert.NotEmpty(viewModel.RunSession.LastRunResult.Detail);
        FirmwareSlotViewModel baseSlot = viewModel.Replace.ReplaceBaseSlot;
        Assert.Equal(FirmwareInputInspectionSeverity.Blocking, baseSlot.InputInspectionSeverity);
        Assert.Equal(FirmwareSlotSemanticState.Error, baseSlot.SemanticState);
        string englishDiagnostic = baseSlot.InputInspectionStatus;
        string englishLabel = baseSlot.SemanticStateLabel;
        Assert.NotEmpty(englishDiagnostic);
        Assert.False(viewModel.Replace.CaptureRunContext(Domain.Composition.ExperienceIds.CtrlRamReplace).IsPublicationCurrent);

        viewModel.SelectedLanguage = "Traditional Chinese";

        Assert.Equal(FirmwareInputInspectionSeverity.Blocking, baseSlot.InputInspectionSeverity);
        Assert.Equal(FirmwareSlotSemanticState.Error, baseSlot.SemanticState);
        Assert.Equal($"{baseSlot.Title} 未通過檢查。", baseSlot.InputInspectionStatus);
        Assert.NotEqual(englishDiagnostic, baseSlot.InputInspectionStatus);
        Assert.NotEqual(englishLabel, baseSlot.SemanticStateLabel);
        Assert.False(viewModel.Replace.CanBuildReplace);
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
    }
}
