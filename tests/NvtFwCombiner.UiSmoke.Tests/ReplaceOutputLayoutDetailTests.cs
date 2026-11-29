// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Replace rows retain the retired map's section facts and own the standalone zoom selection.</summary>
public sealed class ReplaceOutputLayoutDetailTests
{
    /// <summary>Every original overview section remains readable in the technical details of an overlapping row.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamRowsKeepOverviewSectionFactsAndNumberedTitles(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-section-facts");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(host.Shell, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Equal(host.Shell.Replace.CtrlRamOverview, host.Model.ContextRows);
        Assert.Equal(["DP #1", "DP #2"], host.Model.ContextRows
            .Where(static row => row.ContentRole == MemoryContentRole.Dp).Select(static row => row.DisplayTitle));
        foreach (MemoryCoverageSegmentViewModel context in host.Model.ContextRows)
        {
            // Unnamed base context has no row, so the section facts must stay reachable from a listed one.
            MemoryCoverageSegmentViewModel member = host.Model.Rows.SelectMany(static row => row.Members).First(row =>
                row.AddressSpaceId == context.AddressSpaceId && row.RangeStart < context.RangeEndExclusive &&
                context.RangeStart < row.RangeEndExclusive);
            host.AssertDetails(member);
            host.Open(member);
            Control body = OutputLayoutPanelTestHost.Body(host.RowFor(member));
            Button technical = Assert.Single(body.GetVisualDescendants().OfType<Button>(),
                static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Technical");
            if (!OutputLayoutPanelTestHost.Body(technical).IsVisible) { technical.Command!.Execute(null); }
            host.Render();
            string?[] visible = [.. OutputLayoutPanelTestHost.Body(technical).GetVisualDescendants().OfType<TextBlock>()
                .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text)];
            Assert.Contains(context.DisplayTitle, visible);
            Assert.Contains(context.AddressRangeLabel, visible);
            Assert.Contains(context.SizeValue, visible);
            Assert.Contains(context.PreservationSummary, visible);
            foreach (MemoryRegionFact fact in context.ProcessingFacts)
            {
                Assert.Contains(fact.Label, visible);
                Assert.Contains(fact.Value, visible);
            }
        }
        Assert.Empty(host.Shell.Reports.ReportHistoryEntries);
    }

    /// <summary>Each lane member selects its own index; Escape clears a selection, then reaches the row disclosure.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ZoomSelectionBelongsToTheCurrentRowAndEscapeReachesItsHost(bool bankB)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-zoom-indices");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
        host.Shell.Replace.IsViewingCtrlRamBankB = bankB;
        host.Render();
        OutputLayoutPreparedLaneLink link = host.Model.LaneLinks.First(static item => item.Lane.Ranges.Count > 1);
        for (int index = 0; index < link.Lane.Ranges.Count; index++)
        {
            MemoryCoverageSegmentViewModel member = link.Lane.Ranges[index];
            host.Open(member);
            Button row = host.RowFor(member);
            Control body = OutputLayoutPanelTestHost.Body(row);
            CtrlRamZoomBar zoom = Assert.Single(body.GetVisualDescendants().OfType<CtrlRamZoomBar>());
            Assert.Equal(index, zoom.SelectedIndex);
            Assert.Same(link.Zoom, zoom.Data);
            Button position = Assert.Single(zoom.GetVisualDescendants().OfType<Button>(),
                static button => AutomationProperties.GetAutomationId(button) == "CtrlRamZoom.Position");
            Assert.True(position.Focus());
            host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            host.Render();
            Assert.Equal(-1, zoom.SelectedIndex);
            Assert.True(row.IsFocused);
            Assert.True(body.IsVisible);
            Assert.True(position.Focus());
            host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            host.Render();
            Assert.False(body.IsVisible);
            Assert.True(row.IsFocused);
            host.AssertDetails(member);
        }
    }
}
