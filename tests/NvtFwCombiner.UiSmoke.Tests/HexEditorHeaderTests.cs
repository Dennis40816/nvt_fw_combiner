using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Source selection, reveal and layout in the production Hex Editor page.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class HexEditorHeaderTests
{
    /// <summary>The empty header offers Browse and the former source card area still accepts a file.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyHeaderOffersBrowseAndAcceptsDrop(bool dark)
    {
        using var workspace = TempWorkspace.Create("hex-empty");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: 1440, height: 900, dark: dark);
        string theme = dark ? "dark" : "light";
        host.Shell.ShowHexEditorCommand.Execute(null);
        host.Render();
        HexEditorWorkspaceViewModel editor = host.Shell.HexEditorWorkspace;
        HexEditorPanel panel = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>());
        Assert.Equal(dark ? ThemeVariant.Dark : ThemeVariant.Light, panel.ActualThemeVariant);
        TextBlock[] labels = [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)];
        TextBlock title = Assert.Single(labels, t => t.Text == editor.Text.HexEditorTitle);
        TextBlock detail = Assert.Single(labels, t => t.Text == editor.Text.HexEditorDetail);
        TextBlock empty = Assert.Single(labels, t => t.Text == editor.Text.NoBinSelectedLabel);
        Assert.DoesNotContain(labels, t => t.Text == editor.Text.UtilToolsLabel);
        Button browse = Assert.Single(panel.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && Equals(b.Content, editor.Text.BrowseLabel));
        Assert.True(browse.IsEffectivelyEnabled);
        Assert.InRange(Math.Abs(host.Bounds(title).Center.Y - host.Bounds(browse).Center.Y), 0, 1);
        Assert.InRange(host.Bounds(panel).Right - host.Bounds(browse).Right, 17, 19);
        Assert.True(host.Bounds(empty).Left > host.Bounds(title).Right && host.Bounds(empty).Right < host.Bounds(browse).Left);
        Assert.DoesNotContain(panel.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && b.Command == host.Shell.RevealFileCommand);

        host.Capture($"hex-editor-empty-{theme}");
        Assert.True(browse.Focus());
        Point dropPoint = new(host.Bounds(detail).Left + 40, host.Bounds(detail).Bottom + 60);
        Control hit = Assert.IsType<Control>(host.Window.InputHitTest(dropPoint), exactMatch: false);
        Assert.True(DragDrop.GetAllowDrop(hit), $"{dropPoint} hit {hit.GetType().Name} '{hit.Name}' [{string.Join(' ', hit.Classes)}] " +
            string.Join('/', hit.GetVisualAncestors().OfType<Control>().Select(a => a.GetType().Name)));
        await DropHexSourceAsync(host, panel, workspace.Write("sample.bin", CreateHexPattern(512)));

        Assert.True(editor.HasDocument);
        Assert.False(empty.IsEffectivelyVisible);
        TextBox address = panel.FindControl<TextBox>("GoToAddressTextBox")!;
        Assert.True(address.IsEffectivelyVisible);
        Assert.InRange(host.Bounds(address).Top - host.Bounds(detail).Bottom, 0, 48);
        Border data = Assert.Single(panel.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("hexEditorDataSurface"));
        Border inspector = Assert.Single(panel.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("compactSurface"));
        Assert.InRange(host.Bounds(data).Top - host.Bounds(address).Bottom, 0, 16);
        Assert.InRange(Math.Abs(host.Bounds(data).Top - host.Bounds(inspector).Top), 0, 1);
        Assert.True(host.Bounds(data).Right < host.Bounds(inspector).Left);

        editor.SetByteToFfCommand.Execute(0);
        editor.SetByteToFfCommand.Execute(1);
        host.Capture($"hex-editor-loaded-{theme}");
    }

    /// <summary>At minimum width only the file name trims. Clicking it reveals the full loaded path.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FileNameRevealsLoadedPathAtMinimumWidth(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        var reveal = new BuildCompletionToastTests.RecordingRevealService();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, chinese: chinese, fileReveal: reveal);
        host.Window.WindowState = WindowState.Normal;
        host.Window.Width = host.Window.MinWidth;
        host.Shell.ShowHexEditorCommand.Execute(null);
        HexEditorWorkspaceViewModel editor = host.Shell.HexEditorWorkspace;
        string fileName = new string('W', 80) + "_test.bin";
        string path = workspace.Write(fileName, [0x10, 0x20]);
        await editor.LoadAsync(path, TestContext.Current.CancellationToken);
        host.Render();

        Assert.Equal(host.Window.MinWidth, host.Window.ClientSize.Width);
        HexEditorPanel panel = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>());
        Button[] buttons = [.. panel.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)];
        Button file = Assert.Single(buttons, b => b.Classes.Contains("fileRevealAction"));
        Button browse = Assert.Single(buttons, b => Equals(b.Content, editor.Text.BrowseLabel));
        TextBlock name = Assert.IsType<TextBlock>(file.Content);
        Assert.Equal(fileName, name.Text);
        Assert.Equal(fileName, AutomationProperties.GetName(file));
        Assert.True(Assert.Single(name.TextLayout.TextLines).HasCollapsed);
        Assert.Same(host.Shell.RevealFileCommand, file.Command);
        Assert.Equal(path, ToolTip.GetTip(file));
        TextBlock[] labels = [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)];
        Assert.DoesNotContain(labels, t => t.Text == path);
        Rect title = host.Bounds(Assert.Single(labels, t => t.Text == editor.Text.HexEditorTitle));
        Rect fileBounds = host.Bounds(file);
        Rect size = host.Bounds(Assert.Single(labels, t => t.Text == editor.WorkingLengthLabel));
        Rect browseBounds = host.Bounds(browse);
        Assert.True(title.Right < fileBounds.Left && fileBounds.Right < size.Left);
        Assert.True(size.Right < browseBounds.Left && browseBounds.Right <= host.Window.ClientSize.Width);
        Assert.InRange(Math.Abs(title.Center.Y - host.Bounds(name).Center.Y), 0, 1);
        Assert.InRange(Math.Abs(title.Center.Y - browseBounds.Center.Y), 0, 1);

        Point center = host.Bounds(name).Center;
        host.Window.MouseDown(center, MouseButton.Left);
        host.Window.MouseUp(center, MouseButton.Left);
        Assert.Equal(path, Assert.Single(reveal.Paths));
    }

    internal static async Task DropHexSourceAsync(MergeOutputLayoutTestHost host, HexEditorPanel panel, string path)
    {
        HexEditorWorkspaceViewModel editor = host.Shell.HexEditorWorkspace;
        Border zone = panel.FindControl<Border>("HexEditorDropTarget")!;
        Assert.True(zone.IsEffectivelyVisible && DragDrop.GetAllowDrop(zone));
        using var transfer = new DataTransfer();
        DragEventArgs drop = await FirmwareDropProcessSmokeTests.CreateDropEventAsync(
            host.Window.StorageProvider, zone, [path], transfer);
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        editor.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(editor.SourcePath) && editor.SourcePath == path)
            {
                loaded.SetResult();
            }
        };
        zone.RaiseEvent(drop);
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        Assert.True(drop.Handled);
        host.Render();
    }
}
