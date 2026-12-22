using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IssueHexRangeTests
{
    /// <summary>AB short inputs use the same capture entry; absent and mismatched captures cannot acquire actions.</summary>
    [AvaloniaFact]
    public async Task AbShortInputsRequireTheExactInspectionCaptureAndCloseOnFileSelection()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        string dpPath = workspace.Write("synthetic-ab-dp.bin", new byte[0x80000]);
        await host.Shell.WorkflowSession.SetSlotFileAsync("dp-ab-input", dpPath, TestContext.Current.CancellationToken);
        string tpPath = workspace.Write("synthetic-a.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102)[..0x37010]);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-a-input", tpPath, TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-b-input",
            workspace.Write("synthetic-b.bin", CreateUiAbTpImage(0x82, 3, 2, 0, 0, 0x6A5C)), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        FirmwareSlotViewModel slot = host.Shell.Merge.AbMergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        FirmwareInspectionSnapshot inspection = slot.CurrentInspectionProjection!;
        Assert.True(slot.BlocksBuild);
        IssueListItem item = projection.Model!.Issues.First(item => item.HexLocations.Count > 0);
        projection.SelectedKey = item.Key;
        item.HexLocations[0].Open();
        Assert.True(projection.IsHexDialogOpen);
        Assert.All(projection.Snapshot!.Occurrences, occurrence => Assert.True(occurrence.Locations
            .Where(location => location.SourceRange is not null).Select(location => location.SlotId).Distinct().Count() <= 1));
        int originalEntries = projection.Model!.Issues.Sum(item => item.HexLocations.Count);
        int inputEntries = projection.Snapshot!.Occurrences.SelectMany(occurrence => occurrence.Locations)
            .Count(location => location.SlotId == slot.InspectedSlotId && location.SourceRange is not null);
        Assert.True(inputEntries > 0);
        slot.SetCurrentInspectionProjection(inspection with { Capture = null });
        host.Shell.Merge.Issues.Refresh();
        Assert.False(projection.IsHexDialogOpen);
        Assert.Equal(originalEntries - inputEntries, projection.Model!.Issues.Sum(item => item.HexLocations.Count));
        slot.SetCurrentInspectionProjection(inspection with { Capture = new(FileStamp.FromBytes([1]), new byte[] { 1 }) });
        host.Shell.Merge.Issues.Refresh();
        Assert.Equal(originalEntries - inputEntries, projection.Model!.Issues.Sum(item => item.HexLocations.Count));
        slot.SetCurrentInspectionProjection(inspection);
        host.Shell.Merge.Issues.Refresh();
        item = projection.Model!.Issues.First(item => item.HexLocations.Count > 0);
        projection.SelectedKey = item.Key;
        item.HexLocations[0].Open();
        IssueHexRangeViewModel dialog = projection.HexDialog!;
        await File.WriteAllBytesAsync(tpPath, new byte[8], TestContext.Current.CancellationToken);
        Assert.Equal(0x37010, dialog.Capture.Bytes.Length);
        Assert.Equal(inspection.FileStamp, dialog.Capture.FileStamp);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-a-input",
            workspace.Write("replacement-a.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102)), TestContext.Current.CancellationToken);
        Assert.False(projection.IsHexDialogOpen);
    }
}
