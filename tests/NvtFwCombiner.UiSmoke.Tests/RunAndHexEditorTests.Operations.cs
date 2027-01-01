using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class RunAndHexEditorTests
{
    /// <summary>A dropped document discards the previous inline edit, including a late commit.</summary>
    [AvaloniaFact]
    public async Task HexEditorDropCancelsOpenByteEdit()
    {
        using var workspace = TempWorkspace.Create("hex-drop");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.ShowHexEditorCommand.Execute(null);
        HexEditorWorkspaceViewModel editor = host.Shell.HexEditorWorkspace;
        await editor.LoadAsync(workspace.Write("a.bin", [0x10]), TestContext.Current.CancellationToken);
        host.Render();
        HexEditorPanel panel = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>());
        TextBox edit = panel.FindControl<TextBox>("HexInlineEditor")!;
        editor.SelectByte(0);
        Assert.True(panel.FindControl<HexViewportControl>("HexViewport")!.Focus());
        host.Press(PhysicalKey.Enter);
        host.Window.KeyTextInput("A5");
        Assert.True(edit.IsVisible);
        Assert.Equal("A5", edit.Text);

        await HexEditorHeaderTests.DropHexSourceAsync(host, panel, workspace.Write("b.bin", [0x42]));
        Assert.False(edit.IsVisible);
        Assert.False(editor.IsInlineEditActive);
        Assert.False(editor.IsTextEntryFocused);
        editor.CommitByteEditCommand.Execute(new HexEditorByteEditRequest(0, "A5"));
        Assert.Equal(0x42, editor.ViewportSnapshot.Rows[0].Cells[0].PrimaryValue);
        Assert.False(editor.CanSave);
    }

    /// <summary>A byte edit that cannot be committed stays over its byte: the document does not scroll.</summary>
    [AvaloniaFact]
    public async Task HexScrollWaitsForARejectedByteEdit()
    {
        using var workspace = TempWorkspace.Create("hex-rejected-scroll");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.ShowHexEditorCommand.Execute(null);
        await host.Shell.HexEditorWorkspace.LoadAsync(workspace.Write("source.bin", CreateHexPattern(16 * 80)),
            TestContext.Current.CancellationToken);
        host.Render();
        HexEditorPanel panel = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>());
        HexViewportControl view = panel.FindControl<HexViewportControl>("HexViewport")!;
        TextBox edit = panel.FindControl<TextBox>("HexInlineEditor")!;
        ScrollBar scroll = Assert.Single(panel.GetVisualDescendants().OfType<ScrollBar>(), bar => bar.Maximum == host.Shell.HexEditorWorkspace.DocumentScrollMaximum);
        Assert.True(view.TryGetCellBounds(0, out Rect first));
        Point point = view.TranslatePoint(first.Center, host.Window)!.Value;
        host.Window.MouseDown(point, MouseButton.Left);
        host.Window.MouseUp(point, MouseButton.Left);
        host.Press(PhysicalKey.Enter);
        host.Press(PhysicalKey.Delete);
        Assert.Equal(string.Empty, edit.Text);

        host.Window.MouseWheel(point, new Vector(0, -1));
        host.Render();
        scroll.Value = 3;
        host.Render();

        Assert.True(edit.IsVisible);
        Assert.Equal(0, view.Snapshot!.StartAddress);
        Assert.Equal(0, scroll.Value);
    }

    /// <summary>Inline editing commits on Enter and focus loss, cancels on Escape and follows the selected byte.</summary>
    [AvaloniaFact]
    public async Task HexKeysEditCancelAndScrollToTheCaret()
    {
        using var workspace = TempWorkspace.Create("hex-keys");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.ShowHexEditorCommand.Execute(null);
        byte[] source = CreateHexPattern(16 * 80);
        await host.Shell.HexEditorWorkspace.LoadAsync(workspace.Write("source.bin", source), TestContext.Current.CancellationToken);
        host.Render();
        HexEditorPanel panel = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>());
        HexViewportControl view = panel.FindControl<HexViewportControl>("HexViewport")!;
        TextBox edit = panel.FindControl<TextBox>("HexInlineEditor")!;
        Assert.True(view.TryGetCellBounds(0, out Rect first));
        Point point = view.TranslatePoint(first.Center, host.Window)!.Value;
        host.Window.MouseDown(point, MouseButton.Left);
        host.Window.MouseUp(point, MouseButton.Left);

        TypeByte("00", "A5");
        host.Press(PhysicalKey.Enter);
        Assert.False(edit.IsVisible);
        Assert.Equal(0xA5, view.Snapshot!.Rows[0].Cells[0].PrimaryValue);
        TypeByte("A5", "BB");
        host.Press(PhysicalKey.Escape);
        Assert.False(edit.IsVisible);
        Assert.Equal(0xA5, view.Snapshot.Rows[0].Cells[0].PrimaryValue);
        host.Press(PhysicalKey.ArrowRight);
        Assert.Equal(1, view.Snapshot.SelectedAddress);
        Assert.Equal("0x000001: 01", AutomationProperties.GetHelpText(view));
        TypeByte("01", "CC");
        _ = panel.FindControl<TextBox>("GoToAddressTextBox")!.Focus();
        host.Render();
        Assert.False(edit.IsVisible);
        Assert.Equal(0xCC, view.Snapshot.Rows[0].Cells[1].PrimaryValue);

        Assert.True(view.Focus());
        int rows = view.Snapshot.Rows.Count;
        for (int row = 1; row <= rows; row++) { host.Press(PhysicalKey.ArrowDown); }
        int address = (rows * 16) + 1;
        Assert.True(view.Snapshot.StartAddress > 0);
        Assert.Equal(address, view.Snapshot.SelectedAddress);
        Assert.True(view.TryGetCellBounds(address, out Rect caret));
        Assert.InRange(caret.Bottom, 0, view.Bounds.Height);
        Assert.True(view.Snapshot.TryGetVisibleCell(address, out Presentation.Avalonia.HexViewport.HexViewportCell selected));
        GoldenAssert.AssertValueEqualsGolden(source[address], selected.PrimaryValue);

        host.Shell.HexEditorWorkspace.InsertZeroBeforeCommand.Execute(address);
        host.Render();
        Point ascii = new(view.Bounds.Width - 72, caret.Center.Y);
        Assert.True(view.TryGetStructuralBlockAt(ascii, out Presentation.Avalonia.HexViewport.HexViewportCell start, out Rect block));
        Assert.True(block.Height > caret.Height);
        Assert.Equal(address, start.Address);
        Assert.Equal(0, start.PrimaryValue);

        void TypeByte(string original, string value)
        {
            host.Press(PhysicalKey.Enter);
            Assert.True(edit.IsFocused);
            Assert.Equal(original, edit.SelectedText);
            host.Window.KeyTextInput(value);
            Assert.Equal(value, edit.Text);
            Assert.Equal(2, edit.CaretIndex);
        }
    }

    /// <summary>The active panel shows each phase and keeps the text when reduced motion hides the bar.</summary>
    [AvaloniaFact]
    public async Task PreviewAndBuildShowStagesThroughReportReady()
    {
        using var workspace = TempWorkspace.Create("run-stages");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        ContentControl panel = host.Window.FindControl<ContentControl>("DeviceContextHost")!;
        TextBlock stage = Assert.Single(panel.GetVisualDescendants().OfType<TextBlock>(), t => t.Classes.Contains("bodyStrongText"));
        ProgressBar bar = Assert.Single(panel.GetVisualDescendants().OfType<ProgressBar>());
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string?> labels = [];
        bool? animated = null;
        stage.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBlock.TextProperty || !stage.IsEffectivelyVisible) { return; }
            if (stage.Text == "Build in progress") { _ = started.TrySetResult(); }
            if (stage.Text == "Executing composition") { animated = bar.IsEffectivelyVisible; }
            if (host.Shell.RunSession.HasTypedRunProgress) { labels.Add(stage.Text); }
        };

        host.Shell.IsReducedMotionEnabled = false;
        // The product AXAML has no button bound to PreviewMergeCommand.
        Task preview = host.Shell.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(stage.IsEffectivelyVisible);
        Assert.Equal("Preview in progress", stage.Text);
        await preview;
        Assert.True(animated);
        Assert.Equal(["Preparing run", "Reading input files", "Executing composition", "Validating output",
            "Preparing report", "Report ready"], labels);

        host.Shell.IsReducedMotionEnabled = true;
        await host.OpenBuildDialogAsync();
        host.Shell.OutputDelivery.SetBundleEnabled(true);
        host.Shell.OutputDelivery.SetParentDirectory(workspace.Root);
        host.Render();
        labels.Clear();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        Assert.True(modal.FindControl<Button>("ConfirmButton")!.Focus());
        host.Press(PhysicalKey.Enter);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        await host.Shell.RunSession.ActiveRunCompletion.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        host.Render();
        Assert.False(animated);
        Assert.Equal(["Preparing run", "Reading input files", "Executing composition",
            "Validating output", "Committing output", "Output ready; preparing report in background", "Report ready"], labels);
        Assert.False(stage.IsEffectivelyVisible);
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == "Build complete");
    }
}
