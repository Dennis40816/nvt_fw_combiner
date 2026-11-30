// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measures the wide workspace with an explicitly synthetic display stress fixture.</summary>
public sealed class MergeWorkspaceLayoutTests
{
    /// <summary>All Merge experiences reserve a fixed column with independent scrolling and a reachable Build.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge, false)]
    [InlineData(ExperienceIds.StandardMerge, true)]
    [InlineData(ExperienceIds.AbMerge, false)]
    [InlineData(ExperienceIds.AbMerge, true)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, true)]
    public async Task WideWorkspaceKeepsIssuesAndOutputActionsInsideWindow(string mode, bool dark)
    {
        using var workspace = TempWorkspace.Create("merge-workspace-layout");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, dark);
        host.Window.WindowState = WindowState.Normal;
        switch (mode)
        {
            case ExperienceIds.StandardMerge:
                await host.LoadStandardAsync();
                break;
            case ExperienceIds.AbMerge:
                await host.LoadAbAsync();
                break;
            default:
                await host.LoadGeneralAsync(workspace);
                break;
        }
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        IssueList issues = view.FindControl<IssueList>("MergeIssues")!;
        // Opaque display input exercises only geometry; it is not a current-draft findings publication.
        issues.Model = new IssueListModel(Enumerable.Range(0, 3).SelectMany(index =>
            IssueListTestHost.Example().Issues.Select(issue => new IssueListItem(
                $"{issue.Key}-{index}", issue.Severity, issue.Sentence, issue.LocationChips,
                issue.OccurrenceCount, issue.DetailLines))));
        issues.SelectedKey = "past-end-0";
        host.Render();

        Grid column = view.FindControl<Grid>("MergeIssueColumn")!;
        TextBlock fileName = view.FindControl<TextBlock>("MergeOutputFileName")!;
        Button build = view.FindControl<Button>("MergeBuildButton")!;
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        ScrollViewer listScroll = issues.FindControl<ScrollViewer>("IssueListScroll")!;
        Rect viewport = new(default, host.Window.ClientSize);
        Rect listBounds = Bounds(issues, host.Window);
        Rect fileBounds = Bounds(fileName, host.Window);
        Rect buildBounds = Bounds(build, host.Window);
        Assert.InRange(Math.Abs(column.Bounds.Width - 360), 0, 0.5);
        AssertContained(viewport, listBounds);
        AssertContained(viewport, fileBounds);
        AssertContained(viewport, buildBounds);
        Assert.False(listBounds.Intersects(fileBounds));
        Assert.False(listBounds.Intersects(buildBounds));
        Assert.False(fileBounds.Intersects(buildBounds));
        Assert.InRange(listBounds.Right - buildBounds.Right, 0, 32);
        Assert.Equal(host.Shell.Merge.MergeOutputFileName, fileName.Text);
        Assert.InRange(Bounds(main, host.Window).Right, 0, listBounds.Left);
        Assert.Same(main, host.Panel.GetVisualAncestors().OfType<ScrollViewer>().First());
        Assert.Same(main, view.FindControl<ContentControl>("MergeInputs")!
            .GetVisualAncestors().OfType<ScrollViewer>().First());
        Assert.True(listScroll.Extent.Height > listScroll.Viewport.Height);

        Vector mainOffset = main.Offset;
        listScroll.Offset = new Vector(0, listScroll.Extent.Height);
        host.Render();
        Assert.True(listScroll.Offset.Y > 0);
        Assert.Equal(mainOffset, main.Offset);
        Assert.Equal(buildBounds, Bounds(build, host.Window));
        main.Offset = new Vector(0, main.Extent.Height);
        host.Render();
        Assert.Equal(buildBounds, Bounds(build, host.Window));
        Assert.Equal(fileBounds, Bounds(fileName, host.Window));
        Assert.True(build.IsEnabled);
        Assert.True(build.Focus(NavigationMethod.Tab));
        host.Render();
        Assert.True(build.IsFocused);
        Assert.Contains(":focus-visible", build.Classes);
        host.Capture($"merge-workspace-synthetic-{mode}-{(dark ? "dark" : "light")}");
    }

    /// <summary>The workspace forwards the real button through the existing guarded confirmation entry.</summary>
    [AvaloniaFact]
    public async Task BuildConfirmationReturnsFocusToWorkspaceButton()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-build-focus");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        await host.LoadStandardAsync();
        Button build = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
            control => control.Name == "MergeBuildButton");
        Assert.True(build.IsEnabled);
        Assert.True(build.Focus(NavigationMethod.Tab));
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void ObserveOpen(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(OutputDeliveryConfirmationViewModel.IsOpen) && host.Shell.OutputDelivery.IsOpen)
            {
                _ = opened.TrySetResult();
            }
        }
        host.Shell.OutputDelivery.PropertyChanged += ObserveOpen;
        try
        {
            build.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await opened.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            host.Render();
            Assert.True(host.Shell.OutputDelivery.IsOpen);
            host.Shell.OutputDelivery.CancelCommand.Execute(null);
            host.Render();
            Assert.False(host.Shell.OutputDelivery.IsOpen);
            Assert.True(build.IsFocused);
        }
        finally
        {
            host.Shell.OutputDelivery.PropertyChanged -= ObserveOpen;
        }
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
