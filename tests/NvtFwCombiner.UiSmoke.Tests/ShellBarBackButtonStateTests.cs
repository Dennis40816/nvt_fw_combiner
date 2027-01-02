using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Owner 12-19 11:02: the shell bar back button and the breadcrumb crumbs have no frame, fill and
/// turn blue on hover, show a ring only for keyboard focus, and the open page is plain text.</summary>
public sealed class ShellBarBackButtonStateTests
{
    /// <summary>Long navigation histories retain every Back target without copying the stack on each step.</summary>
    [Fact]
    public void PageSwitchesKeepEveryBackTargetWithoutAllocatingAHistoryCopy()
    {
        ShellPage selected = ShellPage.Home;
        var navigation = new ShellNavigationViewModel(new ShellNavigationBindings(
            () => selected, static () => ShellTextResources.Neutral, static _ => false,
            static () => { }, static _ => { }, page => selected = page, static page => page.ToString(), static () => { },
            static _ => string.Empty));
        ShellPage[] route = [ShellPage.Merge, ShellPage.Replace, ShellPage.HexEditor, ShellPage.Home];
        const int depth = 1024;
        for (int index = 0; index < depth; index++)
        {
            navigation.NavigateToPage(route[index % route.Length]);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        foreach (ShellPage page in route)
        {
            navigation.NavigateToPage(page);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < depth * sizeof(int), $"Four page switches allocated {allocated} bytes.");

        for (int index = depth + route.Length - 1; index >= 0; index--)
        {
            Assert.Equal(route[index % route.Length], selected);
            navigation.GoBackCommand.Execute(null);
        }
        Assert.Equal(ShellPage.Home, selected);
        Assert.False(navigation.CanGoBack);
    }

    /// <summary>Every state of the back button and the Home crumb uses only Theme tokens and never a frame.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BackButtonAndHomeCrumbHaveNoFrameAndFillOnHover(bool dark)
    {
        string theme = dark ? "dark" : "light";
        using var workspace = TempWorkspace.Create("shell-bar-back");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800, dark);
        Window window = host.Window;
        window.Classes.Add("reducedMotion");
        host.Shell.ShowReplaceCommand.Execute(null);
        host.Render();
        Color text = Token(window, "NfcAccentBrush");
        Color accent = Token(window, "NfcAccentStrongBrush");
        Color hoverFill = Token(window, "Nvt.Button.Accent.HoverFillBrush");
        Color pressedFill = Token(window, "Nvt.Button.Accent.PressedFillBrush");
        Color ring = Token(window, "Nvt.Focus.RingBrush");

        Button back = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            ReferenceEquals(button.Command, host.Shell.Navigation.GoBackCommand));
        Button home = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.Classes.Contains("breadcrumb") &&
            button.DataContext is ShellNavigationEntryViewModel { Page: ShellPage.Home });
        Assert.Equal(32, back.Bounds.Width);
        Assert.Equal(32, back.Bounds.Height);
        Assert.Equal(18, Assert.IsType<TextBlock>(back.Content).FontSize);
        host.Capture($"shellbar-current-{theme}");

        foreach (Button button in new[] { back, home })
        {
            string name = ReferenceEquals(button, back) ? "back" : "home";
            Point away = new(1, 1);
            Point center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;

            window.MouseMove(away, RawInputModifiers.None);
            host.Render();
            AssertState(button, Colors.Transparent, text, ringShown: false);
            host.Capture($"shellbar-{name}-rest-{theme}");

            window.MouseMove(center, RawInputModifiers.None);
            host.Render();
            AssertState(button, hoverFill, accent, ringShown: false);
            host.Capture($"shellbar-{name}-hover-{theme}");

            window.MouseDown(center, MouseButton.Left);
            host.Render();
            AssertState(button, pressedFill, accent, ringShown: false);
            host.Capture($"shellbar-{name}-pressed-{theme}");
            // Release away from the button so the press does not navigate.
            window.MouseMove(away, RawInputModifiers.None);
            window.MouseUp(away, MouseButton.Left);
            host.Render();

            // A mouse click focuses the button but must not draw the keyboard ring.
            Assert.True(button.Focus(NavigationMethod.Pointer));
            host.Render();
            Assert.DoesNotContain(":focus-visible", button.Classes);
            AssertState(button, Colors.Transparent, text, ringShown: false);
            host.Capture($"shellbar-{name}-clickfocus-{theme}");

            // Move focus off the button so the next Tab focus is a real focus change.
            Button other = ReferenceEquals(button, back) ? home : back;
            Assert.True(other.Focus(NavigationMethod.Pointer));
            host.Render();
            Assert.True(button.Focus(NavigationMethod.Tab));
            host.Render();
            Assert.Contains(":focus-visible", button.Classes);
            host.Capture($"shellbar-{name}-focus-{theme}");
            // The ring really reaches the screen outside the box (FluentTheme would clip it to nothing).
            int ringPixels = CountColorPixelsAbove(window, button, ring);
            Assert.True(ringPixels >= 30, $"ring pixels above the {name} box: {ringPixels}");
            AssertState(button, Colors.Transparent, text, ringShown: true);
            Assert.Contains(window.GetVisualDescendants().OfType<Control>(), control =>
                AdornerLayer.GetAdornedElement(control) is { } target &&
                (ReferenceEquals(target, button) || button.GetVisualDescendants().Contains(target)) &&
                control.GetVisualDescendants().Prepend(control).OfType<Border>().Any(border =>
                    border.BorderBrush is ISolidColorBrush brush && brush.Color == ring));
        }

        // The chevron sits beside the crumb, so the hover fill never covers it.
        TextBlock chevron = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.Text == ">" && block.IsEffectivelyVisible);
        Assert.Null(chevron.FindAncestorOfType<Button>());

        // The open page is plain text, not a link, in the strong text colour.
        ShellNavigationEntryViewModel current = host.Shell.Navigation.NavigationTrail[^1];
        Assert.True(current.IsCurrent);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.DataContext is ShellNavigationEntryViewModel { IsCurrent: true });
        TextBlock currentText = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.Classes.Contains("shellCrumbCurrent") && block.IsEffectivelyVisible);
        Assert.Equal(current.Label, currentText.Text);
        Assert.Equal(Token(window, "NfcTextStrongBrush"), Assert.IsType<ISolidColorBrush>(currentText.Foreground, exactMatch: false).Color);

        // The pointer over the open page changes nothing: no fill, same colour.
        Point overCurrent = currentText.TranslatePoint(new Point(currentText.Bounds.Width / 2, currentText.Bounds.Height / 2), window)!.Value;
        window.MouseMove(overCurrent, RawInputModifiers.None);
        host.Render();
        Assert.True(currentText.IsPointerOver);
        Assert.Equal(Token(window, "NfcTextStrongBrush"), Assert.IsType<ISolidColorBrush>(currentText.Foreground, exactMatch: false).Color);
        host.Capture($"shellbar-current-hover-{theme}");

        static void AssertState(Button button, Color fill, Color foreground, bool ringShown)
        {
            Border presenter = Presenter(button);
            Assert.Equal(new Thickness(1), presenter.BorderThickness);
            if (fill.A == 0)
            {
                Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color.A);
            }
            else
            {
                Assert.Equal(fill, Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color);
            }
            TextBlock label = Assert.Single(button.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(foreground, Assert.IsType<ISolidColorBrush>(label.Foreground, exactMatch: false).Color);
            Assert.Equal(ringShown, button.FocusAdorner is not null);
            Assert.Equal(button.Classes.Contains("actionIconButton") ? 6 : 999, presenter.CornerRadius.TopLeft);
        }
    }

    /// <summary>A disabled back button keeps no frame and no fill, only the disabled arrow colour.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledBackButtonOnlyChangesTheArrowColour(bool dark)
    {
        using var workspace = TempWorkspace.Create("shell-bar-back-disabled");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800, dark);
        Window window = host.Window;
        window.Classes.Add("reducedMotion");
        for (int i = 0; i < 6 && host.Shell.Navigation.GoBackCommand.CanExecute(null); i++)
        {
            host.Shell.Navigation.GoBackCommand.Execute(null);
        }
        host.Render();
        Button back = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            ReferenceEquals(button.Command, host.Shell.Navigation.GoBackCommand));
        Assert.False(back.IsEffectivelyEnabled);
        Border presenter = Presenter(back);
        Assert.Equal(new Thickness(1), presenter.BorderThickness);
        Assert.Equal(0, Assert.IsType<ISolidColorBrush>(presenter.Background, exactMatch: false).Color.A);
        TextBlock arrow = Assert.Single(back.GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal(Token(window, "NfcTextDisabledBrush"), Assert.IsType<ISolidColorBrush>(arrow.Foreground, exactMatch: false).Color);
        host.Capture($"shellbar-back-disabled-{(dark ? "dark" : "light")}");
    }

    /// <summary>Counts pixels of the ring colour in the Core ring strip 4 DIP above the button's top edge.</summary>
    private static int CountColorPixelsAbove(Window window, Button button, Color target)
    {
        Point origin = button.TranslatePoint(default, window)!.Value;
        var region = new PixelRect((int)origin.X + 6, (int)origin.Y - 4, (int)button.Bounds.Width - 12, 2);
        using Avalonia.Media.Imaging.Bitmap frame = Assert.IsType<Avalonia.Media.Imaging.Bitmap>(
            window.GetLastRenderedFrame(), exactMatch: false);
        Assert.Equal(Avalonia.Platform.PixelFormat.Rgba8888, frame.Format);
        int stride = region.Width * 4;
        byte[] pixels = new byte[stride * region.Height];
        System.Runtime.InteropServices.GCHandle handle = System.Runtime.InteropServices.GCHandle.Alloc(
            pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(region, handle.AddrOfPinnedObject(), pixels.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        int count = 0;
        for (int offset = 0; offset < pixels.Length; offset += 4)
        {
            if (Math.Abs(pixels[offset] - target.R) <= 24 && Math.Abs(pixels[offset + 1] - target.G) <= 24 &&
                Math.Abs(pixels[offset + 2] - target.B) <= 24)
            {
                count++;
            }
        }

        return count;
    }

    private static Border Presenter(Button button)
    {
        return XamlControlStyleContractTests.CoreButtonFrame(button);
    }

    private static Color Token(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? resource));
        return Assert.IsType<ISolidColorBrush>(resource, exactMatch: false).Color;
    }
}
