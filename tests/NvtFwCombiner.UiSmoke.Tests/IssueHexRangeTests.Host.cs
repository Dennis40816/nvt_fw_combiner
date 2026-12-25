using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IssueHexRangeTests
{
    /// <summary>Real Merge inspection supplies eye actions and shell dialogs with retained selection and focus.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task MergeEyeOpensCapturedRangeAndReturnsFocus(bool dark, bool shortFile)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 900, dark);
        byte[] tp = CreateUiAbTpImage(0x42, 0, 1, 0, 0, 0x1234);
        if (shortFile) { tp = tp[..0x37010]; }
        await host.Shell.WorkflowSession.SetSlotFileAsync(host.Shell.Merge.MergeDpSlot.SlotId,
            workspace.Write("synthetic-dp.bin", new byte[0x40000]), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(host.Shell.Merge.MergeTpSlot.SlotId,
            workspace.Write("synthetic-tp.bin", tp), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        IssueListItem item = projection.Model!.Issues.First(item => item.HexLocations.Count > 0 &&
            item.Severity == (shortFile ? IssueListSeverity.Error : IssueListSeverity.Warning));
        projection.SelectedKey = item.Key;
        host.Render();
        IssueList list = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueList>());
        Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), button =>
            button.Classes.Contains("issueListRow") && (string?)button.CommandParameter == item.Key);
        Button eye = row.GetVisualDescendants().OfType<Button>().First(button =>
            button.IsEffectivelyVisible && AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex");
        Assert.Equal(new Size(32, 32), eye.Bounds.Size);
        Assert.Equal("View in Hex", ToolTip.GetTip(eye));
        Assert.StartsWith("View in Hex · ", AutomationProperties.GetName(eye), StringComparison.Ordinal);
        Avalonia.Controls.Shapes.Path glyph = Assert.Single(eye.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
        TextBlock detail = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == host.Shell.Text.DiagnosticCodeLabel);
        Assert.Equal(item.DiagnosticTooltip, ToolTip.GetTip(row));
        Assert.InRange(Math.Abs(host.Bounds(glyph).Left - host.Bounds(detail).Left), 0, 0.5);
        string theme = dark ? "dark" : "light";
        string kind = shortFile ? "short" : "warning";
        host.Capture($"hex-list-{kind}-{theme}");
        Assert.True(host.Shell.IsFreeOfBlockingSurface);
        Assert.True(host.Shell.IsCompositionActionRailVisible);
        List<string?> notifications = [];
        host.Shell.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        Assert.True(eye.Focus(NavigationMethod.Tab));
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        host.Render();
        Assert.Equal(item.Key, projection.SelectedKey);
        IssueHexRangeViewModel dialog = Assert.IsType<IssueHexRangeViewModel>(projection.HexDialog);
        Assert.False(host.Shell.IsFreeOfBlockingSurface);
        Assert.False(host.Shell.IsCompositionActionRailVisible);
        Assert.Contains(nameof(MainWindowViewModel.IsCompositionActionRailVisible), notifications);
        notifications.Clear();
        IssueHexRangeModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueHexRangeModal>());
        Assert.True(modal.FindControl<Button>("CloseButton")!.IsFocused);
        _ = Assert.Single(modal.GetVisualDescendants().OfType<HexViewportControl>());
        if (shortFile)
        {
            Assert.Contains(dialog.ViewportSnapshot.Rows, row => row.IsEndOfFile);
            Assert.True(host.Shell.Merge.MergeTpSlot.CurrentInspectionProjection!.InputSlotStatus!.BlocksBuild);
            Assert.Null(host.Shell.Merge.MergeTpSlot.CurrentInspectionProjection.InputSlotStatus!.AcceptedBytes);
        }
        Assert.Equal(dialog.Capture.FileStamp, FileStamp.FromBytes(dialog.Capture.Bytes.Span));
        host.Capture($"hex-dialog-{kind}-{theme}");
        HexViewportControl viewport = modal.FindControl<HexViewportControl>("Viewport")!;
        Assert.True(viewport.Focus(NavigationMethod.Tab));
        long expectedAddress = dialog.ViewportSnapshot.SelectedAddress!.Value + (shortFile ? -1 : 1);
        Key key = shortFile ? Key.Left : Key.Right;
        PhysicalKey physical = shortFile ? PhysicalKey.ArrowLeft : PhysicalKey.ArrowRight;
        host.Window.KeyPress(key, RawInputModifiers.None, physical, null);
        host.Window.KeyRelease(key, RawInputModifiers.None, physical, null);
        host.Render();
        Assert.Equal(expectedAddress, dialog.ViewportSnapshot.SelectedAddress);
        Assert.Contains(FormattableString.Invariant($"0x{expectedAddress:X6}: 0x"), dialog.SelectedByteAccessibleLabel, StringComparison.Ordinal);
        Assert.Equal(dialog.SelectedByteAccessibleLabel, ControlAutomationPeer.CreatePeerForElement(viewport).GetHelpText());
        if (shortFile) { Assert.Contains("missing bytes", dialog.SelectedByteAccessibleLabel, StringComparison.Ordinal); }

        host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(host.Shell.IsFreeOfBlockingSurface);
        Assert.True(host.Shell.IsCompositionActionRailVisible);
        Assert.Contains(nameof(MainWindowViewModel.IsCompositionActionRailVisible), notifications);
        Assert.Equal(item.Key, projection.SelectedKey);
        Assert.True(eye.IsFocused);
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        modal = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueHexRangeModal>());
        Button close = modal.FindControl<Button>("CloseButton")!;
        Point closePoint = host.Bounds(close).Center;
        host.Window.MouseMove(closePoint, RawInputModifiers.None);
        host.Window.MouseDown(closePoint, MouseButton.Left);
        host.Window.MouseUp(closePoint, MouseButton.Left);
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(eye.IsFocused);
        Assert.Equal(item.Key, projection.SelectedKey);
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        projection.SelectedKey = null;
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        // Row presses keep the existing toggle behavior.
        row.Command!.Execute(row.CommandParameter);
        host.Render();
        Assert.Equal(item.Key, projection.SelectedKey);
        row.Command.Execute(row.CommandParameter);
        host.Render();
        Assert.Null(projection.SelectedKey);
        Assert.False(projection.IsHexDialogOpen);
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        Assert.True(projection.IsHexDialogOpen);
        host.Shell.ShowReplaceCommand.Execute(null);
        Assert.True(host.Shell.Navigation.IsNavigationClearConfirmationOpen);
        host.Shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
        host.Render();
        Assert.True(host.Shell.IsReplaceVisible);
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(host.Shell.IsFreeOfBlockingSurface);
        Assert.True(host.Shell.IsCompositionActionRailVisible);
    }

    /// <summary>Customized Merge never offers a source Hex action.</summary>
    [AvaloniaFact]
    public async Task CustomizedMergeHasNoHexEntry()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        Assert.All(host.Shell.Merge.Issues.Projection.Model?.Issues ?? [], item => Assert.Empty(item.HexLocations));
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<Button>(), button =>
            AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex" && button.IsEffectivelyVisible);
    }
}
