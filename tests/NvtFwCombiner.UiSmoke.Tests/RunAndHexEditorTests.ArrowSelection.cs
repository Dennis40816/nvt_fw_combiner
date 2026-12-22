using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class RunAndHexEditorTests
{
    /// <summary>Apply change writes the byte that the arrow keys moved the highlight to.</summary>
    [AvaloniaFact]
    public async Task HexApplyChangeWritesTheByteSelectedByArrowKeys()
    {
        using TempWorkspace workspace = TempWorkspace.Create("hex-arrow-apply");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.ShowHexEditorCommand.Execute(null);
        byte[] source = CreateHexPattern(16 * 80);
        HexEditorWorkspaceViewModel editor = host.Shell.HexEditorWorkspace;
        await editor.LoadAsync(workspace.Write("source.bin", source), TestContext.Current.CancellationToken);
        host.Render();
        HexEditorPanel panel = Assert.Single(host.Window.GetVisualDescendants().OfType<HexEditorPanel>());
        HexViewportControl view = panel.FindControl<HexViewportControl>("HexViewport")!;
        Assert.True(view.TryGetCellBounds(0, out Rect first));
        Point point = view.TranslatePoint(first.Center, host.Window)!.Value;
        host.Window.MouseDown(point, MouseButton.Left);
        host.Window.MouseUp(point, MouseButton.Left);
        host.Render();
        Assert.Equal(0, view.Snapshot!.SelectedAddress);

        Assert.True(view.Focus());
        PressKey(host, Key.Right, PhysicalKey.ArrowRight);
        PressKey(host, Key.Down, PhysicalKey.ArrowDown);
        const long Moved = 17;
        Assert.Equal(Moved, view.Snapshot!.SelectedAddress);
        Assert.Equal(editor.SelectedByteAddress, editor.RangeStartAddress);
        Assert.Equal(editor.SelectedByteAddress, editor.RangeEndAddress);

        editor.IsFillModeSelected = false;
        editor.RangeValue = "5A";
        Button apply = Assert.Single(panel.GetVisualDescendants().OfType<Button>(),
            static button => button.Classes.Contains("hexApplyChange"));
        Assert.True(apply.Command!.CanExecute(apply.CommandParameter));
        apply.Command.Execute(apply.CommandParameter);
        host.Render();

        Assert.True(view.Snapshot!.TryGetVisibleCell(Moved, out HexViewportCell written));
        Assert.Equal(0x5A, written.PrimaryValue);
        Assert.True(view.Snapshot.TryGetVisibleCell(0, out HexViewportCell untouched));
        GoldenAssert.AssertValueEqualsGolden(source[0], untouched.PrimaryValue);
    }

    private static void PressKey(MergeOutputLayoutTestHost host, Key key, PhysicalKey physicalKey)
    {
        host.Window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        host.Window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
        host.Render();
    }
}
