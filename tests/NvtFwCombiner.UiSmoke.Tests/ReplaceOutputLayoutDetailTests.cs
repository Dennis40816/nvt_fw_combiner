// Copyright (c) 2026 Dennis Liu. All rights reserved.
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

/// <summary>Replace keeps section context separate from the shared inline selection.</summary>
public sealed class ReplaceOutputLayoutDetailTests
{
    /// <summary>Every original overview section remains readable in the technical context.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamRowsKeepOverviewSectionFactsAndNumberedTitles(bool chinese)
    {
        using var workspace = TempWorkspace.Create("replace-layout-section-facts");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        await XamlControlStyleContractTests.LoadNt51950GoldenCtrlRamInputsAsync(host.Shell, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Equal(host.Shell.Replace.CtrlRamOverview, host.Model.ContextRows);
        Assert.Equal(["DP #1", "DP #2"], host.Model.ContextRows
            .Where(static row => row.ContentRole == MemoryContentRole.Dp).Select(static row => row.DisplayTitle));
        foreach (MemoryCoverageSegmentViewModel context in host.Model.ContextRows)
        {
            Expander information = host.Panel.FindControl<Expander>("LayoutContext")!;
            information.IsExpanded = true;
            host.Render();
            string?[] visible = [.. information.GetVisualDescendants().OfType<TextBlock>()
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

    /// <summary>Each lane member selects its own index; Escape returns to its single line.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ZoomSelectionBelongsToTheActiveLaneAndEscapeReturnsToItsLine(bool bankB)
    {
        using var workspace = TempWorkspace.Create("replace-layout-zoom-indices");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
        host.Shell.Replace.IsViewingCtrlRamBankB = bankB;
        host.Render();
        MemoryFocusLaneViewModel lane = host.Model.FocusLanes.First(static item => item.Ranges.Count > 1);
        for (int index = 0; index < lane.Ranges.Count; index++)
        {
            MemoryCoverageSegmentViewModel member = lane.Ranges[index];
            host.Open(member);
            Button row = host.LineFor(member);
            Control body = host.Inline;
            CtrlRamZoomBar zoom = Assert.Single(body.GetVisualDescendants().OfType<CtrlRamZoomBar>());
            Assert.Equal(index, zoom.SelectedIndex);
            Assert.Same(lane, zoom.Lane);
            Button target = Assert.Single(zoom.GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible && button.Focusable && Equals(button.CommandParameter, index));
            Assert.True(target.Focus());
            host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            host.Render();
            Assert.Same(zoom, Assert.Single(host.Inline.GetVisualDescendants().OfType<CtrlRamZoomBar>()));
            Assert.DoesNotContain("active", OutputLayoutPanelTestHost.MappingFor(host.Panel, member).Classes);
            Assert.False(body.IsVisible);
            Assert.True(row.IsFocused);
            host.AssertDetails(member);
        }
    }
}
