// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures the actual production Replace surface across the approved review states.</summary>
public sealed partial class ReplaceOutputLayoutRenderTests
{
    /// <summary>Both modes, banks, expanded zoom and terminal notices use both themes, languages and widths.</summary>
    public static TheoryData<string, int, bool, bool> Cases
    {
        get
        {
            var cases = new TheoryData<string, int, bool, bool>();
            foreach (string state in new[] { "general", "ctrlram", "ab-a", "ab-b", "expanded",
                "general-waiting", "ctrlram-waiting", "general-blocked", "ctrlram-blocked" })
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

    /// <summary>Writes the production screenshots and asserts hierarchy, responsive anchors and horizontal containment.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Cases))]
    public async Task RenderProductionReplaceReviewMatrix(string state, int width, bool dark, bool chinese)
    {
        ArgumentNullException.ThrowIfNull(state);
        using var workspace = TempWorkspace.Create("replace-layout-render");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(
            workspace, width, height: 2400, dark: dark, chinese: chinese);
        await PrepareAsync(host, workspace, state);
        host.Render();
        OutputLayoutPanel panel = host.Panel;
        StackPanel outputColumn = Assert.IsType<StackPanel>(panel.Parent);
        Assert.Contains("replaceOutputColumn", outputColumn.Classes);
        Grid layout = Assert.IsType<Grid>(outputColumn.Parent);
        Assert.Equal(2, layout.ColumnDefinitions.Count);
        bool narrow = layout.Bounds.Width <= 1000;
        Assert.Equal(narrow ? 2 : 1, Grid.GetColumnSpan(outputColumn));
        Assert.Equal(narrow ? 3 : 2, Grid.GetRow(outputColumn));
        Assert.Equal(narrow ? 0 : 1, Grid.GetColumn(outputColumn));
        Assert.InRange(Math.Abs(panel.Bounds.Width - (narrow ? layout.Bounds.Width : 430)), 0, 0.5);
        Assert.InRange(host.Bounds(panel).Right, 1, width);
        Assert.Equal(chinese ? "輸出配置" : "Output layout", panel.FindControl<TextBlock>("LayoutTitle")!.Text);
        Control next = host.Model.BlockingInputIssueCount > 0 ? panel.FindControl<TextBlock>("LayoutIssues")!
            : host.Model.Notice is null ? panel.FindControl<StackPanel>("LayoutMap")! : panel.FindControl<StackPanel>("LayoutNotice")!;
        Assert.True(host.Bounds(panel.FindControl<TextBlock>("LayoutTitle")!).Bottom <= host.Bounds(next).Top);
        Assert.All(panel.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible), text =>
        {
            Assert.True(host.Bounds(text).Left >= host.Bounds(panel).Left);
            Assert.True(host.Bounds(text).Right <= host.Bounds(panel).Right + 0.5);
        });
        host.Capture($"replace-output-layout-{state}-{width}-{(dark ? "dark" : "light")}-{(chinese ? "zh-TW" : "en")}");
    }

    /// <summary>Authors each frame through existing production commands and accepted fixture inputs.</summary>
    private static async Task PrepareAsync(ReplaceOutputLayoutTestHost host, TempWorkspace workspace, string state)
    {
        if (state == "ctrlram-inline")
        {
            await host.LoadCtrlRamAsync("NT51927", "nt51927-fw141-single-auto-prj-529-20260717");
            Assert.Null(host.Model.Notice);
            host.Open(host.Model.FocusLanes[0].Ranges[0]);
            _ = Assert.Single(host.Inline.GetVisualDescendants().OfType<CtrlRamZoomBar>());
            return;
        }
        if (state is "ab-a" or "ab-b")
        {
            await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
            host.Shell.Replace.IsViewingCtrlRamBankB = state == "ab-b";
            host.Render();
            Assert.NotNull(host.Model.Bank);
            return;
        }
        string mode = state.StartsWith("general", StringComparison.Ordinal)
            ? ExperienceIds.GeneralReplace : ExperienceIds.CtrlRamReplace;
        if (state.EndsWith("waiting", StringComparison.Ordinal))
        {
            host.Shell.WorkflowSession.SelectedIc = "NT51926";
            host.Shell.Replace.SelectedReplaceMode = mode;
            host.Render();
            Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice!.Kind);
            return;
        }
        await ReplaceOutputLayoutScenarios.LoadAsync(host, workspace, mode);
        if (state.EndsWith("blocked", StringComparison.Ordinal))
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                workspace.Write("blocked-reference.bin", [0]), TestContext.Current.CancellationToken);
            await host.SettleAsync();
            if (mode == ExperienceIds.CtrlRamReplace)
            {
                Assert.Equal(1, host.Shell.Replace.Issues.Projection.Model!.ErrorCount);
                Assert.Equal(1, host.Model.ErrorCount);
                Assert.Null(host.Model.Notice);
            }
            else { Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind); }
        }
        else if (state == "expanded")
        {
            host.Open(host.Model.FocusLanes[0].Ranges[0]);
            _ = Assert.Single(host.Inline.GetVisualDescendants().OfType<CtrlRamZoomBar>());
        }
    }
}
