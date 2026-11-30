// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Covers the bottom bar that replaces the right column in a narrow window.</summary>
public sealed class MergeWorkspaceNarrowTests
{
    /// <summary>The bar keeps the count, the file name and Build in view, and the list opens above it.</summary>
    [AvaloniaTheory]
    [InlineData(940, 640, false)]
    [InlineData(960, 640, false)]
    [InlineData(960, 800, true)]
    [InlineData(999, 800, false)]
    public async Task NarrowWindowShowsBottomBarAndOpensTheList(int width, int height, bool dark)
    {
        using var workspace = TempWorkspace.Create("merge-workspace-narrow");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, height, dark);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList issues = view.FindControl<IssueList>("MergeIssues")!;
        issues.Model = Findings();
        host.Render();

        MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
        TextBlock fileName = view.FindControl<TextBlock>("MergeOutputFileName")!;
        Button build = view.FindControl<Button>("MergeBuildButton")!;
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        Rect viewport = new(default, host.Window.ClientSize);
        Assert.True(toggle.IsVisible);
        Assert.True(toggle.IsEnabled);
        Assert.False(issues.IsVisible);
        AssertContained(viewport, Bounds(toggle, host.Window));
        AssertContained(viewport, Bounds(fileName, host.Window));
        AssertContained(viewport, Bounds(build, host.Window));
        Assert.True(Bounds(toggle, host.Window).Right <= Bounds(fileName, host.Window).Left);
        Assert.True(Bounds(fileName, host.Window).Right <= Bounds(build, host.Window).Left);
        Assert.True(Bounds(main, host.Window).Bottom <= Bounds(build, host.Window).Top);
        Assert.InRange(main.Bounds.Width - view.Bounds.Width, -0.5, 0.5);
        host.Capture($"merge-workspace-narrow-closed-{width}-{(dark ? "dark" : "light")}");

        toggle.IsChecked = true;
        host.Render();
        Assert.True(issues.IsVisible);
        AssertContained(viewport, Bounds(issues, host.Window));
        Assert.True(issues.Bounds.Height <= (view.Bounds.Height * 0.4) + 0.5);
        Assert.True(Bounds(issues, host.Window).Bottom <= Bounds(build, host.Window).Top);
        Assert.True(Bounds(main, host.Window).Bottom <= Bounds(issues, host.Window).Top);
        host.Capture($"merge-workspace-narrow-open-{width}-{(dark ? "dark" : "light")}");

        issues.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        host.Render();
        Assert.False(issues.IsVisible);
        Assert.True(toggle.IsFocused);
    }

    /// <summary>A resize across the threshold moves the same list and keeps the selected row.</summary>
    [AvaloniaFact]
    public async Task ResizeAcrossTheThresholdKeepsTheSelection()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-resize");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1000, 800);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList issues = view.FindControl<IssueList>("MergeIssues")!;
        MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
        Grid column = view.FindControl<Grid>("MergeIssueColumn")!;
        issues.Model = Findings();
        issues.SelectedKey = "past-end";
        host.Render();
        double wideListLimit = issues.MaxHeight;
        Assert.True(double.IsFinite(wideListLimit));
        Assert.False(toggle.IsVisible);
        Assert.True(issues.IsVisible);
        Assert.InRange(Math.Abs(column.Bounds.Width - 360), 0, 0.5);

        host.Window.Width = 999;
        host.Render();
        Assert.True(toggle.IsVisible);
        Assert.False(issues.IsVisible);
        Assert.Equal("past-end", issues.SelectedKey);

        host.Window.Width = 1000;
        host.Render();
        Assert.False(toggle.IsVisible);
        Assert.True(issues.IsVisible);
        Assert.Equal("past-end", issues.SelectedKey);
        Assert.Equal(wideListLimit, issues.MaxHeight);
        Assert.InRange(Math.Abs(column.Bounds.Width - 360), 0, 0.5);
    }

    /// <summary>A slot marker opens the list on its row; Escape closes the details, then the list.</summary>
    [AvaloniaFact]
    public async Task SlotMarkerOpensTheListOnItsRow()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-narrow-marker");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 960, 640);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            workspace.Write("short-tp.bin", [0x10, 0x11]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList issues = view.FindControl<IssueList>("MergeIssues")!;
        MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
        FirmwareSlotViewModel slot = host.Shell.Merge.MergeTpSlot;
        ToggleButton marker = Assert.Single(host.Window.GetVisualDescendants().OfType<ToggleButton>(), button =>
            button.Classes.Contains("slotStateAction") && ReferenceEquals(button.DataContext, slot));
        Assert.False(issues.IsVisible);

        marker.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        Assert.True(issues.IsVisible);
        Assert.NotNull(issues.SelectedKey);
        Assert.Equal(host.Shell.Merge.Issues.Projection.SelectedKey, issues.SelectedKey);

        host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Render();
        Assert.True(issues.IsVisible);
        Assert.Null(issues.SelectedKey);

        host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Render();
        Assert.False(issues.IsVisible);
        Assert.True(toggle.IsFocused);
    }

    /// <summary>With no findings the bar has no count button, and Build stays reachable.</summary>
    [AvaloniaFact]
    public async Task NarrowWindowWithoutFindingsHidesTheCount()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-narrow-empty");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 960, 640);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
        Button build = view.FindControl<Button>("MergeBuildButton")!;
        host.Render();

        Assert.False(toggle.IsVisible);
        Assert.False(view.FindControl<IssueList>("MergeIssues")!.IsVisible);
        TextBlock fileName = view.FindControl<TextBlock>("MergeOutputFileName")!;
        Assert.InRange(fileName.Bounds.X, -0.5, 0.5);
        Assert.True(build.IsEnabled);
        Assert.True(build.Focus(NavigationMethod.Tab));
        host.Capture("merge-workspace-narrow-empty");
    }

    private static IssueListModel Findings()
    {
        // Opaque display input exercises only geometry; it is not a current-draft findings publication.
        return new IssueListModel(Enumerable.Range(0, 6).Select(index => new IssueListItem(
            index == 0 ? "past-end" : $"past-end-{index}",
            index == 0 ? IssueListSeverity.Error : IssueListSeverity.Warning,
            "Synthetic finding with a sentence long enough to wrap in a narrow list.",
            ["DP BIN"], 1, ["Synthetic detail"])));
    }

    private static Rect Bounds(Control control, Visual window)
    {
        return new Rect(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);
    }

    private static void AssertContained(Rect viewport, Rect control)
    {
        Assert.True(control.Width > 0 && control.Height > 0);
        Assert.True(control.Left >= viewport.Left - 0.5 && control.Top >= viewport.Top - 0.5 &&
            control.Right <= viewport.Right + 0.5 && control.Bottom <= viewport.Bottom + 0.5,
            $"Control {control} leaves viewport {viewport}.");
    }
}
