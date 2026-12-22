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
    /// <summary>All Merge experiences align a 430px layout column with inputs and keep Build anchored while scrolling.</summary>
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

        StackPanel column = view.FindControl<StackPanel>("MergeWideColumn")!;
        TextBlock fileName = view.FindControl<TextBlock>("MergeOutputFileName")!;
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        ScrollViewer listScroll = issues.FindControl<ScrollViewer>("IssueListScroll")!;
        Control inputs = view.FindControl<ContentControl>("MergeInputs")!;
        Rect viewport = new(default, host.Window.ClientSize);
        Rect buildBounds = Bounds(build, host.Window);
        Assert.InRange(Math.Abs(column.Bounds.Width - 430), 0, 0.5);
        Assert.InRange(Math.Abs(host.Panel.Bounds.Width - 430), 0, 0.5);
        Assert.InRange(Math.Abs(Bounds(inputs, host.Window).Top - Bounds(host.Panel, host.Window).Top), 0, 0.5);
        Assert.True(Bounds(inputs, host.Window).Right < Bounds(host.Panel, host.Window).Left);
        Assert.True(Bounds(host.Panel, host.Window).Bottom < Bounds(issues, host.Window).Top);
        Assert.True(Bounds(fileName, host.Window).Bottom <= Bounds(host.Panel, host.Window).Bottom);
        // The card ends at the problem summary; the file name belongs below it.
        Border card = host.Panel.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("outputLayoutFrame"));
        Assert.DoesNotContain(card, fileName.GetVisualAncestors());
        Assert.True(Bounds(fileName, host.Window).Top >= Bounds(card, host.Window).Bottom);
        Assert.Equal(host.Shell.Merge.MergeOutputFileName, fileName.Text);
        Assert.Same(main, host.Panel.GetVisualAncestors().OfType<ScrollViewer>().First());
        Assert.Same(main, inputs.GetVisualAncestors().OfType<ScrollViewer>().First());
        Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("buildRailAction"));
        _ = Assert.Single(view.GetVisualDescendants().OfType<OutputLayoutPanel>());
        AssertContained(viewport, buildBounds);

        // Unlike the former fixed action panel, the footer and findings are ordinary page content.
        fileName.BringIntoView();
        host.Render();
        AssertContained(viewport, Bounds(fileName, host.Window));
        main.Offset = new Vector(0, main.Extent.Height);
        host.Render();
        Rect listBounds = Bounds(issues, host.Window);
        AssertContained(viewport, listBounds);
        Assert.False(listBounds.Intersects(buildBounds));
        Assert.True(listBounds.Bottom <= buildBounds.Top);
        Assert.True(listScroll.Extent.Height > listScroll.Viewport.Height);
        Vector mainOffset = main.Offset;
        listScroll.Offset = new Vector(0, listScroll.Extent.Height);
        host.Render();
        Assert.True(listScroll.Offset.Y > 0);
        Assert.Equal(mainOffset, main.Offset);
        Assert.Equal(buildBounds, Bounds(build, host.Window));
        main.Offset = default;
        host.Render();
        Assert.Equal(buildBounds, Bounds(build, host.Window));
        Assert.True(build.IsEnabled);
        Assert.True(build.Focus(NavigationMethod.Tab));
        host.Render();
        Assert.True(build.IsFocused);
        Assert.Contains(":focus-visible", build.Classes);
        host.Capture($"merge-workspace-synthetic-{mode}-{(dark ? "dark" : "light")}");
    }

    /// <summary>The workspace forwards the real button through the existing guarded confirmation entry.</summary>
    [AvaloniaFact]
    public async Task BuildConfirmationReturnsFocusToRailButton()
    {
        using var workspace = TempWorkspace.Create("merge-workspace-build-focus");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        await host.LoadStandardAsync();
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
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

    /// <summary>Asserts positive control bounds contained within the viewport tolerance.</summary>
    internal static void AssertContained(Rect viewport, Rect control)
    {
        Assert.True(control.Width > 0 && control.Height > 0);
        Assert.True(control.Left >= viewport.Left - 0.5 && control.Top >= viewport.Top - 0.5 &&
            control.Right <= viewport.Right + 0.5 && control.Bottom <= viewport.Bottom + 0.5,
            $"Control {control} leaves viewport {viewport}.");
    }
}
