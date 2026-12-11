// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Covers the bottom bar that replaces the right column in a narrow window.</summary>
public sealed class MergeWorkspaceNarrowTests
{
    /// <summary>The count and findings stay clear of the floating rail; the layout footer scrolls below inputs.</summary>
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
        // With findings the host publishes no ready message; the opaque input must not leave a stale one open.
        issues.EmptyMessage = string.Empty;
        host.Render();

        MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
        TextBlock fileName = view.FindControl<TextBlock>("MergeOutputFileName")!;
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        Rect viewport = new(default, host.Window.ClientSize);
        Assert.True(toggle.IsVisible);
        Assert.True(toggle.IsEnabled);
        Assert.False(issues.IsVisible);
        AssertContained(viewport, Bounds(toggle, host.Window));
        AssertContained(viewport, Bounds(build, host.Window));
        Control rail = host.Window.FindControl<StackPanel>("CompositionBuildActionRail")!;
        Assert.False(Bounds(toggle, host.Window).Intersects(Bounds(rail, host.Window)));
        Assert.True(Bounds(toggle, host.Window).Right < Bounds(build, host.Window).Left);
        Assert.True(Bounds(view.FindControl<ContentControl>("MergeInputs")!, host.Window).Bottom <
            Bounds(host.Panel, host.Window).Top);
        _ = Assert.Single(view.GetVisualDescendants().OfType<OutputLayoutPanel>());
        main.Offset = new Vector(0, main.Extent.Height);
        host.Render();
        AssertContained(viewport, Bounds(fileName, host.Window));
        Assert.True(Bounds(fileName, host.Window).Bottom <= Bounds(host.Panel, host.Window).Bottom);
        Assert.InRange(main.Bounds.Width - view.Bounds.Width, -0.5, 0.5);
        host.Capture($"merge-workspace-narrow-closed-{width}-{(dark ? "dark" : "light")}");

        toggle.IsChecked = true;
        host.Render();
        Assert.True(issues.IsVisible);
        AssertContained(viewport, Bounds(issues, host.Window));
        Assert.True(issues.Bounds.Height <= (view.Bounds.Height * 0.4) + 0.5);
        Assert.False(Bounds(issues, host.Window).Intersects(Bounds(rail, host.Window)));
        Assert.False(Bounds(toggle, host.Window).Intersects(Bounds(rail, host.Window)));
        Assert.True(Bounds(issues, host.Window).Right < Bounds(build, host.Window).Left);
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
        StackPanel column = view.FindControl<StackPanel>("MergeWideColumn")!;
        OutputLayoutPanel panel = host.Panel;
        OutputLayoutPanelModel model = host.Model;
        // Publish through the projection: moving the list between hosts re-reads its bindings.
        PublishWarning(host);
        host.Render();
        string key = issues.Model!.Issues[0].Key;
        issues.SelectedKey = key;
        host.Render();
        double wideListLimit = issues.MaxHeight;
        Assert.True(double.IsFinite(wideListLimit));
        Assert.False(toggle.IsVisible);
        Assert.True(issues.IsVisible);
        Assert.InRange(Math.Abs(column.Bounds.Width - 430), 0, 0.5);

        host.Window.Width = 999;
        host.Render();
        Assert.True(toggle.IsVisible);
        Assert.False(issues.IsVisible);
        Assert.Equal(key, issues.SelectedKey);
        Assert.Same(panel, host.Panel);
        Assert.Same(model, host.Model);
        Assert.Same(panel, view.FindControl<ContentControl>("MergeNarrowOutputHost")!.Content);
        Assert.Null(view.FindControl<ContentControl>("MergeWideOutputHost")!.Content);
        _ = Assert.Single(view.GetVisualDescendants().OfType<OutputLayoutPanel>());

        host.Window.Width = 1000;
        host.Render();
        Assert.False(toggle.IsVisible);
        Assert.True(issues.IsVisible);
        Assert.Equal(key, issues.SelectedKey);
        Assert.Equal(wideListLimit, issues.MaxHeight);
        Assert.Same(panel, host.Panel);
        Assert.Same(model, host.Model);
        Assert.Same(panel, view.FindControl<ContentControl>("MergeWideOutputHost")!.Content);
        Assert.Null(view.FindControl<ContentControl>("MergeNarrowOutputHost")!.Content);
        _ = Assert.Single(view.GetVisualDescendants().OfType<OutputLayoutPanel>());
        await host.LoadGeneralAsync(workspace);
        Assert.Same(panel, host.Panel);
        Assert.Same(host.Shell.Merge.OutputLayout.Current.Panel, panel.Model);
        Assert.NotSame(model, panel.Model);
        Assert.InRange(Math.Abs(column.Bounds.Width - 430), 0, 0.5);
    }

    /// <summary>Moving the output panel between the two hosts keeps the groups the user opened.</summary>
    [AvaloniaFact]
    public async Task ResizeAcrossTheThresholdKeepsTheOpenedGroups()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-resize-groups");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1000, 800);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        Button Group()
        {
            return host.Panel.GetVisualDescendants().OfType<Button>().First(button =>
                AutomationProperties.GetAutomationId(button)?.StartsWith("OutputLayout.Group.", StringComparison.Ordinal) == true);
        }

        Button opened = Group();
        string id = AutomationProperties.GetAutomationId(opened)!;
        bool wasOpen = OutputLayoutPanelTestHost.Body(opened).IsVisible;
        opened.Command!.Execute(null);
        host.Render();
        Assert.NotEqual(wasOpen, OutputLayoutPanelTestHost.Body(opened).IsVisible);
        bool toggled = OutputLayoutPanelTestHost.Body(opened).IsVisible;

        host.Window.Width = 999;
        host.Render();
        host.Window.Width = 1000;
        host.Render();

        Button reopened = Group();
        Assert.Equal(id, AutomationProperties.GetAutomationId(reopened));
        Assert.Equal(toggled, OutputLayoutPanelTestHost.Body(reopened).IsVisible);
    }

    /// <summary>A keyboard-focused group keeps its focus ring when the window crosses the threshold.</summary>
    [AvaloniaFact]
    public async Task ResizeAcrossTheThresholdKeepsKeyboardFocusOnTheGroup()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-resize-focus");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1000, 800);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        Button group = host.Panel.GetVisualDescendants().OfType<Button>().First(button =>
            AutomationProperties.GetAutomationId(button)?.StartsWith("OutputLayout.Group.", StringComparison.Ordinal) == true);
        Assert.True(group.Focus(NavigationMethod.Tab));
        host.Render();
        Assert.Same(group, host.Window.FocusManager.GetFocusedElement());
        Assert.Contains(":focus-visible", group.Classes);

        host.Window.Width = 999;
        host.Render();

        Assert.Same(group, host.Window.FocusManager.GetFocusedElement());
        Assert.Contains(":focus-visible", group.Classes);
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
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        host.Render();

        Assert.False(toggle.IsVisible);
        // Without findings the list holds only the host's ready message, and it stays in the bar.
        IssueList emptyList = view.FindControl<IssueList>("MergeIssues")!;
        Assert.False(string.IsNullOrEmpty(emptyList.EmptyMessage));
        Assert.True(emptyList.IsVisible);
        TextBlock fileName = view.FindControl<TextBlock>("MergeOutputFileName")!;
        Assert.Contains(host.Panel, fileName.GetVisualAncestors());
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        main.Offset = new Vector(0, main.Extent.Height);
        host.Render();
        AssertContained(new Rect(default, host.Window.ClientSize), Bounds(fileName, host.Window));
        Assert.True(build.IsEnabled);
        Assert.True(build.Focus(NavigationMethod.Tab));
        host.Capture("merge-workspace-narrow-empty");
    }

    /// <summary>A real short DP finding sits in the right column above Build, then moves to the bottom bar at the minimum width.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShortDpIssueMovesFromBesideBuildToTheBottomBar(bool dark)
    {
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        string dpPath = golden.ManifestPath(golden.CaseByIc("51929", "nt51929-gen-flash").GetProperty("inputs").GetProperty("dp-input"));
        using var workspace = TempWorkspace.Create("merge-workspace-narrow-short-dp");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1600, 900, dark);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadStandardAsync();
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            workspace.Write("short-dp.bin", File.ReadAllBytes(dpPath)[..0x5FFF]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.Issues.Projection.Model!.ErrorCount > 0);
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList issues = view.FindControl<IssueList>("MergeIssues")!;
        MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
        ContentControl wideHost = view.FindControl<ContentControl>("MergeWideIssuesHost")!;
        ContentControl narrowHost = view.FindControl<ContentControl>("MergeNarrowIssuesHost")!;
        Control inputs = view.FindControl<ContentControl>("MergeInputs")!;
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        string theme = dark ? "dark" : "light";

        // Wide: the list is in the right column, above Build and right of the inputs.
        main.Offset = new Vector(0, main.Extent.Height);
        host.Render();
        Rect viewport = new(default, host.Window.ClientSize);
        Rect list = Bounds(issues, host.Window);
        Rect buildBounds = Bounds(build, host.Window);
        Assert.Contains(wideHost, issues.GetVisualAncestors());
        Assert.Null(narrowHost.Content);
        Assert.True(issues.IsVisible);
        Assert.False(toggle.IsVisible);
        AssertContained(viewport, list);
        Assert.True(list.Left > Bounds(inputs, host.Window).Right);
        Assert.True(list.Left < buildBounds.Right && list.Right > buildBounds.Left);
        Assert.True(list.Bottom <= buildBounds.Top);
        host.Capture($"short-dp-wide-1600-{theme}");

        // Narrow: the same list moves into the bottom bar, left of Build and below the page.
        host.Window.Width = 940;
        host.Render();
        viewport = new(default, host.Window.ClientSize);
        buildBounds = Bounds(build, host.Window);
        Assert.Contains(narrowHost, issues.GetVisualAncestors());
        Assert.Null(wideHost.Content);
        Assert.False(view.FindControl<StackPanel>("MergeWideColumn")!.IsVisible);
        Assert.True(toggle.IsVisible);
        Assert.False(issues.IsVisible);
        Rect bar = Bounds(toggle, host.Window);
        AssertContained(viewport, bar);
        Assert.True(Bounds(main, host.Window).Bottom <= bar.Top);
        Assert.True(bar.Right < buildBounds.Left);
        host.Capture($"short-dp-narrow-940-{theme}");

        toggle.IsChecked = true;
        host.Render();
        list = Bounds(issues, host.Window);
        Assert.True(issues.IsVisible);
        AssertContained(viewport, list);
        Assert.True(Bounds(main, host.Window).Bottom <= list.Top);
        Assert.True(list.Right < buildBounds.Left);
        host.Capture($"short-dp-narrow-940-open-{theme}");

        // Wide again: the list returns to the right column.
        host.Window.Width = 1600;
        host.Render();
        Assert.Contains(wideHost, issues.GetVisualAncestors());
        Assert.Null(narrowHost.Content);
        Assert.True(issues.IsVisible);
        Assert.False(toggle.IsVisible);
    }

    private static void PublishWarning(MergeOutputLayoutTestHost host)
    {
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        CompositionIssueSnapshotIdentity identity = projection.Snapshot!.Identity;
        CompositionIssue warning = new("synthetic.resize-warning", "Resize warning.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputNamePreview naming = new("fixture.bin", null, [warning],
            [new(warning, new(CompositionIssueSource.OutputNaming, warning.Code, "resize"), "resize",
                new CompositionIssueLocation("output-image", outputRange: new ByteRange(0x100, 1)))]);
        projection.Publish(CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Merge.BuildAvailability), [], naming: new(identity, naming)), host.Shell.Text);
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
