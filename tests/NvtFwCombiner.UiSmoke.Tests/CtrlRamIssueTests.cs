using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>Replace uses the shipped list below Output with owner counts, bilingual details and unchanged admission.</summary>
    [AvaloniaTheory]
    [InlineData(1280, false)]
    [InlineData(960, true)]
    public async Task ListFollowsOutputAndRetainsBlockingInputState(int width, bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, width, 1600);
        await LoadIssuesAsync(host, workspace);
        if (chinese) { host.Shell.SelectedLanguage = "Traditional Chinese"; }
        host.Render();
        IssueList list = List(host);
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        Assert.Same(projection.Model, list.Model);
        Assert.Equal(1L, list.Model!.ErrorCount);
        Assert.Equal(1L, list.Model.WarningCount);
        Assert.Equal(chinese ? "問題" : "Issues", list.FindControl<TextBlock>("IssueListTitle")!.Text);
        Assert.True(host.Bounds(list).Top >= host.Bounds(host.Panel).Bottom);
        Assert.True(host.Bounds(list).Right <= host.Window.Width);
        Assert.False(host.Window.BuildPart<Button>("Replace", "BuildButton").IsEnabled);
        Assert.True(host.Shell.Replace.ReplaceSlots.Single(slot => slot.SlotId == "replace-ctrlram-normal").IsSemanticStateError);
        IssueListItem error = Assert.Single(list.Model.Issues, item => item.Severity == IssueListSeverity.Error);
        Assert.Empty(error.HexLocations);
        IssueListItem warning = Assert.Single(list.Model.Issues, item => item.Severity == IssueListSeverity.Warning);
        _ = Assert.Single(warning.HexLocations);
        list.SelectedKey = warning.Key;
        host.Render();
        Button eye = Eye(list);
        Assert.Equal(new Size(32, 32), eye.Bounds.Size);
        Assert.Equal(chinese ? "以 Hex 檢視" : "View in Hex", ToolTip.GetTip(eye));
        Assert.Equal(warning.Key, projection.SelectedKey);
        Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible &&
            (text.Text ?? string.Concat(text.Inlines!.OfType<Run>().Select(static run => run.Text))).Contains("[0x2A10, 0x5000)", StringComparison.Ordinal));
        host.Capture($"ctrlram-issues-expanded-{width}");
    }

    /// <summary>The same shell modal reads immutable inspection bytes and restores focus after Escape and X.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EyeUsesCapturedBytesAndSharedDialog(bool dark)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1600, dark);
        await LoadIssuesAsync(host, workspace);
        IssueList list = List(host);
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        list.SelectedKey = projection.Model!.Issues.Single(item => item.HexLocations.Count > 0).Key;
        host.Render();
        Button eye = Eye(list);
        Assert.True(eye.Focus(NavigationMethod.Tab));
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        IssueHexRangeViewModel dialog = Assert.IsType<IssueHexRangeViewModel>(projection.HexDialog);
        Assert.Equal("nf-ctrlram.bin", dialog.FileName);
        Assert.Equal(new ByteRange(0x2A10, 0x25F0), dialog.Range);
        GoldenAssert.AssertEqualsGolden(CreateHexPattern(0x5000), dialog.Capture.Bytes.ToArray());
        GoldenAssert.AssertEqualsGolden([.. dialog.Capture.Bytes.ToArray().Skip(0x2A10).Take(dialog.ViewportSnapshot.Rows.Sum(row => row.Cells.Count))],
            [.. dialog.ViewportSnapshot.Rows.SelectMany(row => row.Cells).Select(cell => cell.PrimaryValue)]);
        await File.WriteAllBytesAsync(workspace.PathFor("nf-ctrlram.bin"), [0xFF], TestContext.Current.CancellationToken);
        GoldenAssert.AssertEqualsGolden(CreateHexPattern(0x5000), dialog.Capture.Bytes.ToArray());
        Assert.False(host.Shell.IsCompositionActionRailVisible);
        Assert.False(host.Shell.IsFreeOfBlockingSurface);
        IssueHexRangeModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueHexRangeModal>());
        Assert.Same(dialog, modal.DataContext);
        host.Capture($"ctrlram-issues-hex-{(dark ? "dark" : "light")}");
        host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(eye.IsFocused);
        Assert.True(host.Shell.IsCompositionActionRailVisible);
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        modal = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueHexRangeModal>());
        Point close = host.Bounds(modal.FindControl<Button>("CloseButton")!).Center;
        host.Window.MouseDown(close, MouseButton.Left);
        host.Window.MouseUp(close, MouseButton.Left);
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(eye.IsFocused);
    }

    /// <summary>No eye is offered without the exact same-inspection capture and current typed scope.</summary>
    [AvaloniaTheory]
    [InlineData("missing")]
    [InlineData("mismatch")]
    [InlineData("address")]
    public async Task MissingOrMismatchedCaptureWithdrawsEye(string condition)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await LoadIssuesAsync(host, workspace);
        FirmwareSlotViewModel slot = host.Shell.Replace.ReplaceSlots.Single(slot => slot.SlotId == "replace-ctrlram-nf");
        FirmwareInspectionSnapshot inspection = slot.CurrentInspectionProjection!;
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        projection.Model!.Issues.Single(item => item.HexLocations.Count > 0).HexLocations[0].Open();
        Assert.True(projection.IsHexDialogOpen);
        slot.SetCurrentInspectionProjection(condition switch
        {
            "missing" => inspection with { Capture = null },
            "mismatch" => inspection with { Capture = new(FileStamp.FromBytes([1]), new byte[] { 1 }) },
            _ => inspection with { InputSlotStatus = host.Shell.Replace.ReplaceBaseSlot.CurrentInspectionProjection!.InputSlotStatus },
        });
        host.Shell.Replace.Issues.Refresh();
        Assert.False(projection.IsHexDialogOpen);
        Assert.All(projection.Model!.Issues, item => Assert.Empty(item.HexLocations));
        slot.SetCurrentInspectionProjection(inspection);
        host.Shell.Replace.Issues.Refresh();
        _ = Assert.Single(projection.Model!.Issues.SelectMany(item => item.HexLocations));
    }

    private static IssueList List(ReplaceOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<IssueList>(), list => list.Name == "ReplaceIssues");
    }

    private static Button Eye(IssueList list)
    {
        return Assert.Single(list.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex");
    }
}
