using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Real Merge and Customized Merge cards keep frameless actions and keyboard-only rings.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FolderActionsStayFramelessAcrossPagesAndInputStates(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("frameless-icons");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        string theme = dark ? "dark" : "light";
        FirmwareSlotCard standard = host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .First(card => card.IsEffectivelyVisible);
        CaptureFolderStates(host, standard, $"folder-merge-{theme}");
        await host.LoadGeneralAsync(workspace);
        FirmwareSlotCard source = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => card.IsEffectivelyVisible && card.DataContext is GeneralMergeMappingViewModel);
        CaptureFolderStates(host, source, $"folder-customized-{theme}");
        AssertFramelessInputStates(host.Window, source.FindControl<Button>("BrowseButton")!, false, dark);
        AssertFramelessInputStates(host.Window, source.FindControl<Button>("ClearButton")!, true, dark);
        AssertDashedAddSource(host, theme, dark);

        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Shell.OutputDelivery.SetBundleEnabled(true);
        host.Shell.OutputDelivery.SetParentDirectory(workspace.Root);
        host.Shell.OutputDelivery.BeginBundleDestinationEdit();
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>(),
            item => item.IsEffectivelyVisible);
        Button picker = modal.FindControl<Button>("ChooseParentButton")!;
        Assert.True(picker.IsEffectivelyVisible);
        Assert.DoesNotContain(":focus-visible", picker.Classes);
        host.Window.MouseMove(new Point(1, 1));
        host.Capture($"folder-build-output-{theme}-rest");
        host.Window.MouseMove(IconCentre(host.Window, picker));
        Assert.True(picker.IsPointerOver);
        host.Capture($"folder-build-output-{theme}-hover");
        AssertFramelessInputStates(host.Window, picker, false, dark);
    }

    private static void CaptureFolderStates(MergeOutputLayoutTestHost host, FirmwareSlotCard card, string name)
    {
        Button browse = card.FindControl<Button>("BrowseButton")!;
        _ = host.Window.FocusManager?.Focus(null);
        host.Window.MouseMove(new Point(1, 1));
        RenderIconStates(host.Window);
        host.Capture(name + "-rest");
        host.Window.MouseMove(IconCentre(host.Window, browse));
        Assert.True(browse.IsPointerOver);
        RenderIconStates(host.Window);
        host.Capture(name + "-hover");
        host.Window.MouseMove(new Point(1, 1));
        Assert.True(browse.Focus(NavigationMethod.Tab));
        Assert.Contains(":focus-visible", browse.Classes);
        // The headless frame can lag one tick behind the focus ring.
        RenderIconStates(host.Window);
        host.Capture(name + "-keyboard");
        _ = host.Window.FocusManager?.Focus(null);
    }

    private static void AssertFramelessInputStates(Window window, Button button, bool danger, bool dark)
    {
        button.Classes.Add("reducedMotion");
        button.IsEnabled = true;
        _ = window.FocusManager?.Focus(null);
        window.MouseMove(new Point(1, 1));
        RenderIconStates(window);
        Border presenter = CoreButtonFrame(button);
        Assert.Equal(new Size(32, 32), button.Bounds.Size);
        Rect bounds = button.Bounds;
        Assert.Equal(new Thickness(1), presenter.BorderThickness);
        Assert.True(button.TryFindResource("NfcCompactCornerRadius", button.ActualThemeVariant, out object? radius));
        Assert.Equal(Assert.IsType<CornerRadius>(radius), presenter.CornerRadius);
        AssertInvisibleIconFrame(presenter);
        Assert.DoesNotContain(presenter.Transitions ?? [], transition => transition is global::Avalonia.Animation.BrushTransition);
        Assert.True(button.Focus());
        Assert.DoesNotContain(":focus-visible", button.Classes);
        AssertInvisibleIconFrame(presenter);

        window.MouseMove(IconCentre(window, button));
        RenderIconStates(window);
        Assert.True(button.IsPointerOver);
        AssertBrushMatchesThemeToken(presenter.Background, danger ? "Nvt.Button.Danger.HoverFillBrush" : "Nvt.Button.Accent.HoverFillBrush", dark);
        AssertBrushMatchesThemeToken(presenter.BorderBrush, danger ? "Nvt.Button.Danger.HoverBorderBrush" : "Nvt.Button.Accent.HoverBorderBrush", dark);
        Assert.Equal(new Thickness(1), presenter.BorderThickness);
        window.MouseDown(IconCentre(window, button), MouseButton.Left);
        RenderIconStates(window);
        Assert.True(button.IsPressed);
        Assert.DoesNotContain(":focus-visible", button.Classes);
        AssertBrushMatchesThemeToken(presenter.Background, danger ? "Nvt.Button.Danger.PressedFillBrush" : "Nvt.Button.Accent.PressedFillBrush", dark);
        AssertBrushMatchesThemeToken(presenter.BorderBrush, danger ? "Nvt.Button.Danger.PressedBorderBrush" : "Nvt.Button.Accent.PressedBorderBrush", dark);
        Assert.Equal(new Thickness(1), presenter.BorderThickness);
        // Release outside to exercise pointer focus without invoking a file picker or deletion.
        window.MouseMove(new Point(1, 1));
        window.MouseUp(new Point(1, 1), MouseButton.Left);
        RenderIconStates(window);
        AssertInvisibleIconFrame(presenter);
        _ = window.FocusManager?.Focus(null);
        Assert.True(button.Focus(NavigationMethod.Tab));
        Assert.Contains(":focus-visible", button.Classes);
        Assert.NotNull(button.FocusAdorner);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.BorderBrush, exactMatch: false).Color.A);
        Assert.Equal(new Thickness(1), presenter.BorderThickness);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color.A);
        button.IsEnabled = false;
        window.MouseMove(IconCentre(window, button));
        RenderIconStates(window);
        AssertInvisibleIconFrame(presenter);
        Assert.Equal(1, button.Opacity);
        Assert.Equal(new Thickness(1), presenter.BorderThickness);
        AssertBrushMatchesThemeToken(button.Foreground, "NfcTextDisabledBrush", dark);
        Assert.Equal(bounds, button.Bounds);
        button.IsEnabled = true;
        _ = window.FocusManager?.Focus(null);
        window.MouseMove(new Point(1, 1));
    }

    /// <summary>Add source shows only its dashed frame until the pointer or the keyboard reaches it.</summary>
    private static void AssertDashedAddSource(MergeOutputLayoutTestHost host, string theme, bool dark)
    {
        Button add = Assert.Single(host.Window.GetVisualDescendants().OfType<GeneralMergeSources>())
            .FindControl<Button>("AddSourceButton")!;
        _ = host.Window.FocusManager?.Focus(null);
        host.Window.MouseMove(new Point(1, 1));
        RenderIconStates(host.Window);
        ContentPresenter presenter = Assert.Single(add.GetVisualDescendants().OfType<ContentPresenter>(),
            item => item.Name == "PART_ContentPresenter" && item.TemplatedParent == add);
        Rectangle dashed = Assert.Single(add.GetVisualDescendants().OfType<Rectangle>());
        AssertInvisibleIconFrame(presenter);
        Assert.Null(dashed.Fill);
        host.Capture($"add-source-{theme}-rest");
        host.Window.MouseMove(IconCentre(host.Window, add));
        RenderIconStates(host.Window);
        Assert.True(add.IsPointerOver);
        AssertInvisibleIconFrame(presenter);
        AssertBrushMatchesThemeToken(dashed.Fill, "NfcAccentSurfaceBrush", dark);
        host.Capture($"add-source-{theme}-hover");
        host.Window.MouseMove(new Point(1, 1));
        Assert.True(add.Focus(NavigationMethod.Tab));
        RenderIconStates(host.Window);
        AssertBrushMatchesThemeToken(presenter.BorderBrush, "NfcToolAccentBorderStrongBrush", dark);
        host.Capture($"add-source-{theme}-keyboard");
        _ = host.Window.FocusManager?.Focus(null);
    }

    private static void AssertInvisibleIconFrame(Border presenter)
    {
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color.A);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.BorderBrush, exactMatch: false).Color.A);
    }

    private static void AssertInvisibleIconFrame(ContentPresenter presenter)
    {
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color.A);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.BorderBrush, exactMatch: false).Color.A);
    }

    private static Point IconCentre(Window window, Button button)
    {
        return button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
    }

    /// <summary>Pumps layout and the headless renderer for the supplied window.</summary>
    internal static void RenderIconStates(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }
}
