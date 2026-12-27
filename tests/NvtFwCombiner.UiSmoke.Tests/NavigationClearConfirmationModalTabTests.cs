using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Window keyboard input stays in the active confirmation and preserves its commands.</summary>
public sealed class NavigationClearConfirmationModalTabTests
{
    /// <summary>Both confirmations cycle in visual order, cancel safely, and retain their accept effects.</summary>
    /// <remarks>Opening draws no focus ring; closing returns one only to an invoker that was reached by keyboard.</remarks>
    [AvaloniaTheory]
    [InlineData(false, false, Key.Escape, true)]
    [InlineData(true, false, Key.Escape, true)]
    [InlineData(false, false, Key.Enter, true)]
    [InlineData(true, false, Key.Enter, true)]
    [InlineData(false, false, Key.Space, true)]
    [InlineData(true, false, Key.Space, true)]
    [InlineData(false, true, Key.Enter, true)]
    [InlineData(true, true, Key.Enter, true)]
    [InlineData(false, false, Key.Escape, false)]
    [InlineData(true, false, Key.Space, false)]
    public void OpenConfirmationCyclesAndClosingPreservesCommandEffects(bool exit, bool accept, Key closingKey, bool keyboardInvoker)
    {
        ShellPage selectedPage = ShellPage.Merge;
        bool hasSelectedInputs = true;
        int clearCount = 0;
        int exitCount = 0;
        var navigation = new ShellNavigationViewModel(new ShellNavigationBindings(
            () => selectedPage,
            () => ShellTextResources.For(ShellLanguage.English),
            _ => hasSelectedInputs,
            static () => { },
            page =>
            {
                Assert.Equal(ShellPage.Merge, page);
                hasSelectedInputs = false;
                clearCount++;
            },
            page => selectedPage = page,
            static page => page.ToString(),
            static () => { },
            static _ => "selected.bin"));
        var trigger = new Button
        {
            Content = "Open confirmation",
            Command = new RelayCommand(() =>
            {
                if (exit)
                {
                    navigation.RequestExitConfirmation(() => exitCount++, hasSelectedInputs, hasSettingsDraft: false);
                }
                else
                {
                    navigation.NavigateToPage(ShellPage.Home);
                }
            }),
        };
        var background = new Button { Content = "Background action" };
        var modal = new NavigationClearConfirmationModal { DataContext = navigation };
        var window = new Window
        {
            Width = 800,
            Height = 600,
            Content = new Grid
            {
                Children =
                {
                    new StackPanel { Children = { trigger, background } },
                    modal,
                },
            },
        };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.False(modal.IsEffectivelyVisible);
            if (keyboardInvoker)
            {
                Assert.True(trigger.Focus(NavigationMethod.Tab));
                Press(window, Key.Space);
            }
            else
            {
                Point center = trigger.TranslatePoint(new Point(trigger.Bounds.Width / 2, trigger.Bounds.Height / 2), window)!.Value;
                window.MouseDown(center, MouseButton.Left);
                window.MouseUp(center, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
            }
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();

            Button cancel = modal.FindControl<Button>("CancelButton")!;
            Button confirm = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), button => button != cancel);
            Assert.True(navigation.IsNavigationClearConfirmationOpen);
            Assert.Equal(exit, navigation.IsExitConfirmationOpen);
            if (exit)
            {
                Assert.Equal("selected.bin\nChoose Cancel or Exit. Your source files will be kept.", navigation.ConfirmationDetail);
            }
            Assert.Same(cancel, window.FocusManager!.GetFocusedElement());
            Assert.DoesNotContain(":focus-visible", cancel.Classes);
            Assert.True(cancel.TranslatePoint(default, modal)!.Value.X < confirm.TranslatePoint(default, modal)!.Value.X);

            foreach (RawInputModifiers modifiers in new[] { RawInputModifiers.None, RawInputModifiers.Shift })
            {
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    Press(window, Key.Tab, modifiers);
                    Assert.Same(confirm, window.FocusManager.GetFocusedElement());
                    Assert.Contains(":focus-visible", confirm.Classes);
                    Press(window, Key.Tab, modifiers);
                    Assert.Same(cancel, window.FocusManager.GetFocusedElement());
                }
            }

            if (accept)
            {
                Press(window, Key.Tab);
                Assert.Same(confirm, window.FocusManager.GetFocusedElement());
            }
            Press(window, closingKey);

            Assert.False(navigation.IsNavigationClearConfirmationOpen);
            Assert.False(navigation.IsExitConfirmationOpen);
            Assert.False(modal.IsEffectivelyVisible);
            Assert.Equal(accept && !exit ? ShellPage.Home : ShellPage.Merge, selectedPage);
            Assert.Equal(accept && !exit ? 1 : 0, clearCount);
            Assert.Equal(accept && exit ? 1 : 0, exitCount);
            Assert.Equal(!accept || exit, hasSelectedInputs);
            Assert.Same(trigger, window.FocusManager.GetFocusedElement());
            Assert.Equal(keyboardInvoker, trigger.Classes.Contains(":focus-visible"));
            Press(window, Key.Tab);
            Assert.Same(background, window.FocusManager.GetFocusedElement());
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Back survives a cancelled narrow-window confirmation and clears only after accepting the retry.</summary>
    [AvaloniaFact]
    public async Task BackAfterCancelAndMaximizeClearsOnceAndRestoresKeyboardFocus()
    {
        using var workspace = TempWorkspace.Create("navigation-resize");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 960, 640);
        Window window = host.Window;
        window.WindowState = WindowState.Normal;
        window.Width = 960;
        // Leave another page in history so Back remains available after confirmation.
        host.Shell.ShowReplaceCommand.Execute(null);
        host.Shell.ShowMergeCommand.Execute(null);
        await host.LoadStandardAsync();
        Assert.True(window.ClientSize.Width < MergeWorkspace.NarrowBelowWidth);
        FirmwareSlotViewModel slot = host.Shell.Merge.MergeDpSlot;
        Assert.True(slot.HasFile);
        string? path = slot.FilePath;
        int clears = 0;
        slot.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(slot.FilePath) && !slot.HasFile)
            {
                clears++;
            }
        };

        Button back = BackButton(host);
        Assert.True(back.Focus(NavigationMethod.Tab));
        Press(window, Key.Space);
        host.Render();
        NavigationClearConfirmationModal modal = Assert.Single(window.GetVisualDescendants().OfType<NavigationClearConfirmationModal>());
        Button cancel = modal.FindControl<Button>("CancelButton")!;
        Assert.True(cancel.IsFocused);
        Press(window, Key.Escape);
        Assert.True(back.IsFocused);
        Assert.Equal(ShellPage.Merge, host.Shell.SelectedPage);
        Assert.Equal(path, slot.FilePath);
        Assert.Equal(0, clears);

        // The headless window manager needs an explicit wide size for the maximized layout.
        window.Width = 1280;
        window.WindowState = WindowState.Maximized;
        host.Render();
        Assert.True(window.ClientSize.Width >= MergeWorkspace.NarrowBelowWidth);
        Press(window, Key.Space);
        host.Render();
        Assert.True(cancel.IsFocused);
        Press(window, Key.Tab);
        Press(window, Key.Enter);
        host.Render();
        Assert.Equal(ShellPage.Replace, host.Shell.SelectedPage);
        Assert.Equal(1, clears);
        Assert.False(slot.HasFile);
        Assert.False(modal.IsEffectivelyVisible);
        Assert.True(back.IsFocused);
        Assert.Contains(":focus-visible", back.Classes);
    }

    /// <summary>Escape returns focus to Back when Alt+F4 replaces its navigation confirmation.</summary>
    [AvaloniaFact]
    public async Task EscapeRestoresBackAfterExitReplacesNavigationConfirmation()
    {
        using var workspace = TempWorkspace.Create("navigation-exit-focus");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        Window window = host.Window;
        ShellNavigationViewModel navigation = host.Shell.Navigation;
        Assert.True(host.Shell.Merge.MergeDpSlot.HasFile);
        Button back = BackButton(host);
        Assert.True(back.Focus(NavigationMethod.Tab));
        Press(window, Key.Space);
        host.Render();
        Assert.True(navigation.IsNavigationClearConfirmationOpen);
        Assert.False(navigation.IsExitConfirmationOpen);

        window.Close(); // Headless equivalent of Alt+F4.
        host.Render();
        Assert.True(navigation.IsExitConfirmationOpen);
        Press(window, Key.Escape);
        host.Render();

        Assert.False(navigation.IsNavigationClearConfirmationOpen);
        Assert.Equal(ShellPage.Merge, host.Shell.SelectedPage);
        Assert.True(host.Shell.Merge.MergeDpSlot.HasFile);
        Assert.Same(back, window.FocusManager.GetFocusedElement());
        Assert.Contains(":focus-visible", back.Classes);
    }

    /// <summary>A rendered breadcrumb passes its own page to the shared command and opens that page.</summary>
    [AvaloniaFact]
    public async Task RenderedHomeBreadcrumbIsEnabledAndNavigatesHome()
    {
        using var workspace = TempWorkspace.Create("navigation-breadcrumb");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        Window window = host.Window;
        host.Shell.ShowReplaceCommand.Execute(null);
        host.Render();

        Button home = HomeBreadcrumb(window);
        Assert.True(home.IsEffectivelyEnabled);
        Assert.True(home.Focus(NavigationMethod.Tab));
        Press(window, Key.Space);
        host.Render();

        Assert.Equal(ShellPage.Home, host.Shell.SelectedPage);
    }

    /// <summary>Escape returns keyboard focus to the same Merge control and preserves selected files.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EscapeRestoresHomeBreadcrumbOrBuildAfterCancellingNavigationOrExit(bool exit)
    {
        using var workspace = TempWorkspace.Create("navigation-focus");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        Window window = host.Window;
        FirmwareSlotViewModel slot = host.Shell.Merge.MergeDpSlot;
        Assert.True(slot.HasFile);
        string? path = slot.FilePath;
        Button trigger = exit ? window.BuildPart<Button>("Merge", "BuildButton") : HomeBreadcrumb(window);
        Assert.True(trigger.Focus(NavigationMethod.Tab));
        if (exit)
        {
            // Headless has no window manager to translate Alt+F4 into a close request.
            window.Close();
        }
        else
        {
            Press(window, Key.Space);
        }
        host.Render();
        Assert.Equal(exit, host.Shell.Navigation.IsExitConfirmationOpen);
        NavigationClearConfirmationModal modal = Assert.Single(window.GetVisualDescendants().OfType<NavigationClearConfirmationModal>());
        Assert.True(modal.FindControl<Button>("CancelButton")!.IsFocused);

        Press(window, Key.Escape);
        host.Render();

        Assert.False(modal.IsEffectivelyVisible);
        Assert.Equal(ShellPage.Merge, host.Shell.SelectedPage);
        Assert.Equal(path, slot.FilePath);
        Assert.Same(trigger, window.FocusManager!.GetFocusedElement());
        Assert.Contains(":focus-visible", trigger.Classes);
    }

    private static Button BackButton(MergeOutputLayoutTestHost host)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            button => ReferenceEquals(button.Command, host.Shell.Navigation.GoBackCommand));
    }

    private static Button HomeBreadcrumb(Window window)
    {
        return Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.Classes.Contains("breadcrumb") &&
            button.DataContext is ShellNavigationEntryViewModel { Page: ShellPage.Home });
    }

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        PhysicalKey physicalKey = key == Key.Tab ? PhysicalKey.Tab :
            key == Key.Escape ? PhysicalKey.Escape :
            key == Key.Enter ? PhysicalKey.Enter :
            key == Key.Space ? PhysicalKey.Space :
            throw new ArgumentOutOfRangeException(nameof(key));
        window.KeyPress(key, modifiers, physicalKey, null);
        window.KeyRelease(key, modifiers, physicalKey, null);
        Dispatcher.UIThread.RunJobs();
    }
}
