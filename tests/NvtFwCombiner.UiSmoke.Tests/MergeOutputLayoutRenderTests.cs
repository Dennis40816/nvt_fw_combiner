// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures the complete production Merge page for the approved layout review matrix.</summary>
public sealed class MergeOutputLayoutRenderTests
{
    /// <summary>Every state is captured in both themes, languages and supported review widths.</summary>
    public static TheoryData<string, int, bool, bool> Cases
    {
        get
        {
            var cases = new TheoryData<string, int, bool, bool>();
            foreach (string state in new[] { "standard", "expanded", "general", "general-expanded", "ab", "ab-expanded", "waiting", "blocked" })
            {
                foreach (int width in new[] { 1280, 980, 960 })
                {
                    cases.Add(state, width, false, false);
                    cases.Add(state, width, false, true);
                    cases.Add(state, width, true, false);
                    cases.Add(state, width, true, true);
                }
            }
            return cases;
        }
    }

    /// <summary>Captures the production page and asserts the reference hierarchy and containment.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public async Task RenderProductionMergeReviewMatrix(string state, int width, bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("merge-layout-render");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width, height: 1800, dark: dark, chinese: chinese);
        await PrepareAsync(host, workspace, state);
        host.Render();
        OutputLayoutPanel panel = host.Panel;
        TextBlock title = panel.FindControl<TextBlock>("LayoutTitle")!;
        StackPanel map = panel.FindControl<StackPanel>("LayoutMap")!;
        StackPanel notice = panel.FindControl<StackPanel>("LayoutNotice")!;
        Assert.InRange(host.Bounds(panel).Right, 1, width);
        ContentControl layout = Assert.IsType<ContentControl>(panel.Parent);
        ScrollViewer main = Assert.Single(panel.GetVisualAncestors().OfType<ScrollViewer>(),
            viewer => viewer.Name == "MergeMainScroll");
        Assert.InRange(Math.Abs(panel.Bounds.Width - layout.Bounds.Width), 0, 0.5);
        Assert.True(main.Extent.Width <= main.Viewport.Width + 0.5);
        Assert.True(host.Bounds(panel).Left >= host.Bounds(main).Left - 0.5);
        Assert.True(host.Bounds(panel).Right <= host.Bounds(main).Right + 0.5);
        Grid column = Assert.Single(host.Window.GetVisualDescendants().OfType<Grid>(),
            control => control.Name == "MergeIssueColumn");
        if (width < MergeWorkspace.NarrowBelowWidth)
        {
            // Findings occupy a bottom bar beside the floating rail.
            Assert.True(column.Bounds.Width < main.Bounds.Width);
            Assert.True(host.Bounds(main).Bottom <= host.Bounds(column).Top);
        }
        else
        {
            Assert.InRange(Math.Abs(column.Bounds.Width - 430), 0, 0.5);
            Assert.True(host.Bounds(panel).Bottom <= host.Bounds(column).Top);
            Control inputs = host.Window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == "MergeInputs");
            Assert.InRange(Math.Abs(host.Bounds(inputs).Top - host.Bounds(panel).Top), 0, 0.5);
        }
        Assert.InRange(host.Bounds(column).Right, 1, width);
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.InRange(host.Bounds(build).Bottom, 1, host.Window.ClientSize.Height);
        Assert.InRange(host.Bounds(build).Right, 1, width);
        Assert.True(host.Bounds(title).Bottom <= host.Bounds(notice.IsVisible ? notice : map).Top);
        Assert.All(panel.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible), text =>
        {
            Assert.True(host.Bounds(text).Left >= host.Bounds(panel).Left);
            Assert.True(host.Bounds(text).Right <= host.Bounds(panel).Right + 0.5);
        });
        host.Capture($"merge-output-layout-{state}-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}");
    }

    /// <summary>Uses accepted production states for planned, pending and admission-blocked captures.</summary>
    private static async Task PrepareAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace, string state)
    {
        if (state == "waiting")
        {
            host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            host.Render();
            Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice!.Kind);
            return;
        }
        if (state == "blocked")
        {
            await host.LoadGeneralAsync(workspace);
            Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = "0x50000";
            await host.SettleAsync();
            Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
            IssueCardViewModel card = host.Shell.MergeBuildBlockerCard;
            Assert.Equal($"{card.Summary} {card.DiagnosticCode}", host.Model.Notice.Reason);
            return;
        }
        string mode = state switch
        {
            "general" or "general-expanded" => ExperienceIds.GeneralMerge,
            "ab" or "ab-expanded" => ExperienceIds.AbMerge,
            _ => ExperienceIds.StandardMerge,
        };
        await MergeOutputLayoutPageTests.LoadAsync(host, workspace, mode);
        Assert.Equal(mode, host.Shell.Merge.SelectedMergeMode);
        if (state is "expanded" or "ab-expanded" or "general-expanded")
        {
            MemoryCoverageSegmentViewModel member = host.Model.Rows.First(static row => row.Group == OutputLayoutGroupKind.Write).Members[0];
            host.Open(member);
            Assert.True(OutputLayoutPanelTestHost.Body(host.RowFor(member)).IsEffectivelyVisible);
        }
    }
}
