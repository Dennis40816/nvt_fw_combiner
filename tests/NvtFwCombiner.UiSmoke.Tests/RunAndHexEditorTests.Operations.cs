using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class RunAndHexEditorTests
{
    /// <summary>Inline editing commits on Enter and focus loss, cancels on Escape and follows the selected byte.</summary>
    [AvaloniaFact]
    public async Task HexKeysEditCancelAndScrollToTheCaret()
    {
        using TempWorkspace workspace = TempWorkspace.Create("hex-keys");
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
        Assert.True(view.Snapshot.TryGetVisibleCell(address, out NvtFwCombiner.Presentation.Avalonia.HexViewport.HexViewportCell selected));
        Assert.Equal(source[address], selected.PrimaryValue);

        host.Shell.HexEditorWorkspace.InsertZeroBeforeCommand.Execute(address);
        host.Render();
        Point ascii = new(view.Bounds.Width - 72, caret.Center.Y);
        Assert.True(view.TryGetStructuralBlockAt(ascii, out NvtFwCombiner.Presentation.Avalonia.HexViewport.HexViewportCell start, out Rect block));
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
        using TempWorkspace workspace = TempWorkspace.Create("run-stages");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        ContentControl panel = host.Window.FindControl<ContentControl>("DeviceContextHost")!;
        TextBlock stage = Assert.Single(panel.GetVisualDescendants().OfType<TextBlock>(), t => t.Classes.Contains("bodyStrongText"));
        ProgressBar bar = Assert.Single(panel.GetVisualDescendants().OfType<ProgressBar>());
        TaskCompletionSource started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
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
