using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueProjectionTests
{
    /// <summary>Captures the same short DP issue and immutable Hex input before and after H3.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CaptureShortStandardDp(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800,
            chinese: chinese);
        await host.LoadStandardAsync();
        byte[] bytes = CreateHexPattern(0x1000);
        await host.Shell.WorkflowSession.SetSlotFileAsync(Domain.Composition.CompositionSlotIds.MergeDp,
            workspace.Write("short-dp.bin", bytes), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.True(projection.SelectSlot(host.Shell.Merge.MergeDpSlot.InspectedSlotId!));
        host.Render();
        IssueList list = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueList>());
        list.BringIntoView();
        host.Render();
        string language = chinese ? "zh-TW" : "en";
        host.Capture($"h3-short-dp-{language}");
        IssueListItem row = Assert.Single(projection.Model!.Issues, item => item.Key == projection.SelectedKey);
        Assert.Single(row.HexLocations).Open();
        host.Render();
        Assert.Equal(bytes, projection.HexDialog!.Capture.Bytes.ToArray());
        host.Capture($"h3-short-dp-hex-{language}");
    }
}
