using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>NT51925 picks its Standard map by the TP Common FW version, so the DP row says that it waits for it.</summary>
    [Fact]
    public async Task Nt51925DpRowNamesTheCommonFwVersionItWaitsFor()
    {
        MainWindowViewModel viewModel = await PresentationTestHost.CreateViewModelAsync(
            TestContext.Current.CancellationToken);
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        viewModel.WorkflowSession.SelectedIc = "NT51925";
        FirmwareSlotViewModel dp = viewModel.Merge.MergeSlots.Single(static slot =>
            slot.SlotId == CompositionSlotIds.MergeDp);
        FirmwareSlotViewModel tp = viewModel.Merge.MergeSlots.Single(static slot =>
            slot.SlotId == CompositionSlotIds.MergeTp);

        // The former label said only "Waiting for TP BIN" and the detail repeated the raw slot id.
        Assert.True(tp.CanSelectFile);
        Assert.Equal("Waiting for TP BIN: Common FW Version", dp.SelectionReadinessLabel);
        Assert.Equal("This IC has one map for each Common FW version. Load TP BIN so the app can read " +
            "the Common FW Version in its FWConfig and pick the map.", dp.SelectionReadinessDetail);

        viewModel.SelectedLanguage = "Traditional Chinese";

        Assert.Equal("等待 TP BIN：Common FW Version", dp.SelectionReadinessLabel);
        Assert.StartsWith("這顆 IC 依 Common FW 版本使用不同的 map。", dp.SelectionReadinessDetail, StringComparison.Ordinal);
    }
}
