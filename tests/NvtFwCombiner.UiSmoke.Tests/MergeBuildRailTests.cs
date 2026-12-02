using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measures the restored floating actions through the production Merge shell.</summary>
public sealed class MergeBuildRailTests
{
    /// <summary>All Merge modes share the same anchored pill, icons and hover and keyboard geometry.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge, 1280, false)]
    [InlineData(ExperienceIds.StandardMerge, 960, true)]
    [InlineData(ExperienceIds.AbMerge, 1280, true)]
    [InlineData(ExperienceIds.AbMerge, 960, false)]
    [InlineData(ExperienceIds.GeneralMerge, 1280, false)]
    [InlineData(ExperienceIds.GeneralMerge, 960, true)]
    public async Task MergePillExpandsWithoutMovingItsWindowAnchor(string mode, int width, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("merge-build-rail");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width, 800, dark);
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
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Button folder = host.Window.BuildPart<Button>("Merge", "LatestOutputButton");
        StackPanel rail = host.Window.FindControl<StackPanel>("CompositionBuildActionRail")!;
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        host.Render();
        Assert.True(build.IsEnabled);
        Assert.Equal(new Size(44, 44), build.Bounds.Size);
        Assert.False(folder.IsEffectivelyVisible);
        Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("buildRailAction"));
        _ = Assert.Single(build.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>());
        Assert.DoesNotContain(rail.GetVisualDescendants().OfType<Label>(),
            label => label.IsEffectivelyVisible && label.Content?.ToString()?.Contains("Verified", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(rail.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text?.Contains("Verified", StringComparison.Ordinal) == true);
        AssertAnchor(host, build);

        host.Window.MouseMove(host.Bounds(build).Center, RawInputModifiers.None);
        host.Render();
        Assert.True(build.IsPointerOver);
        Assert.Equal(new Size(136, 44), build.Bounds.Size);
        AssertAnchor(host, build);
        AssertUnclipped(host, build);
        TextBlock actionLabel = Assert.Single(build.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("railActionLabel"));
        Assert.Equal(host.Shell.Text.BuildActionLabel, actionLabel.Text);
        Assert.Equal(1, actionLabel.Opacity);

        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        host.Render();
        Assert.Equal(44, build.Bounds.Width);
        Assert.True(build.Focus(NavigationMethod.Tab));
        host.Render();
        Assert.Equal(new Size(136, 44), build.Bounds.Size);
        Assert.Equal(1, actionLabel.Opacity);
        AssertAnchor(host, build);
        AssertUnclipped(host, build);
        host.Capture($"merge-restored-rail-{mode}-{width}-{(dark ? "dark" : "light")}");
    }

    /// <summary>The sole notice and output shortcut share the rail, and narrow findings avoid its whole surface.</summary>
    [AvaloniaTheory]
    [InlineData(1280)]
    [InlineData(960)]
    public async Task CommittedOutputUsesOneNoticeAndOneFolderShortcut(int width)
    {
        using TempWorkspace workspace = TempWorkspace.Create("merge-rail-completed");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width, 800);
        await host.LoadStandardAsync();
        Button folder = host.Window.BuildPart<Button>("Merge", "LatestOutputButton");
        Assert.False(folder.IsEffectivelyVisible);
        CompositionRunResult source = CreateHistoricalReplaceInspectionResult();
        CompositionRunResult completed = CloneRunResult(source, workspace.PathFor("output.bin"), source.Report,
            isDeliveryComplete: true);
        Assert.True(host.Shell.TryShowBuildCompleted(completed, build: true));
        host.Render();
        BuildCompletedNotice notice = Assert.Single(host.Window.GetVisualDescendants().OfType<BuildCompletedNotice>());
        Assert.True(notice.IsEffectivelyVisible);
        Button noticeFolder = Assert.Single(notice.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("secondary"));
        Assert.Same(host.Shell.BuildResult.RevealOutputCommand, noticeFolder.Command);
        Assert.Same(noticeFolder.Command, folder.Command);
        Assert.False(folder.IsEffectivelyVisible);
        if (width < MergeWorkspace.NarrowBelowWidth)
        {
            MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
            IssueList list = view.FindControl<IssueList>("MergeIssues")!;
            list.Model = IssueListTestHost.Example();
            MergeIssueToggleButton toggle = view.FindControl<MergeIssueToggleButton>("MergeIssueToggle")!;
            toggle.IsChecked = true;
            host.Render();
            Rect rail = host.Bounds(host.Window.FindControl<StackPanel>("CompositionBuildActionRail")!);
            Assert.True(list.IsEffectivelyVisible);
            Assert.False(host.Bounds(list).Intersects(rail));
            Assert.False(host.Bounds(toggle).Intersects(rail));
        }

        host.Shell.BuildResult.CloseCommand.Execute(null);
        host.Render();
        Assert.False(notice.IsEffectivelyVisible);
        Assert.True(folder.IsEffectivelyVisible);
        _ = Assert.Single(folder.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>());
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.True(host.Bounds(folder).Bottom < host.Bounds(build).Top);
        AssertAnchor(host, build);
    }

    /// <summary>A hidden Merge workspace defers reparenting until shown, and Home keeps the rail hidden.</summary>
    [AvaloniaFact]
    public async Task HiddenPageDefersResponsiveLayoutAndHidesItsRail()
    {
        using TempWorkspace workspace = TempWorkspace.Create("merge-rail-hidden");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        OutputLayoutPanel panel = host.Panel;
        host.Shell.ShowHomeCommand.Execute(null);
        host.Window.Width = 960;
        host.Render();
        Assert.False(view.IsEffectivelyVisible);
        Assert.False(host.Window.FindControl<StackPanel>("CompositionBuildActionRail")!.IsEffectivelyVisible);
        Assert.Same(panel, view.FindControl<ContentControl>("MergeWideOutputHost")!.Content);
        host.Shell.ShowMergeCommand.Execute(null);
        host.Render();
        Assert.Same(panel, host.Panel);
        Assert.Same(panel, view.FindControl<ContentControl>("MergeNarrowOutputHost")!.Content);
        _ = Assert.Single(view.GetVisualDescendants().OfType<OutputLayoutPanel>());
        Assert.True(host.Window.FindControl<StackPanel>("CompositionBuildActionRail")!.IsEffectivelyVisible);
    }

    private static void AssertAnchor(MergeOutputLayoutTestHost host, Button build)
    {
        Rect bounds = host.Bounds(build);
        Assert.InRange(Math.Abs(host.Window.ClientSize.Width - bounds.Right - 24), 0, 0.5);
        Assert.InRange(Math.Abs(host.Window.ClientSize.Height - bounds.Bottom - 16), 0, 0.5);
    }

    private static void AssertUnclipped(MergeOutputLayoutTestHost host, Button build)
    {
        Rect bounds = host.Bounds(build);
        foreach (Visual ancestor in build.GetVisualAncestors().Where(static ancestor => ancestor.ClipToBounds))
        {
            Rect clip = new(ancestor.TranslatePoint(default, host.Window)!.Value, ancestor.Bounds.Size);
            Assert.True(bounds.Left >= clip.Left - 0.5 && bounds.Top >= clip.Top - 0.5 &&
                bounds.Right <= clip.Right + 0.5 && bounds.Bottom <= clip.Bottom + 0.5,
                $"Expanded Build {bounds} is cut by {ancestor.GetType().Name} {clip}.");
        }
    }
}
