// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Measures the NT51926 production Replace panel against the owner's returned review crops.</summary>
/// <remarks>The reference crops show Light/English NT51926 CtrlRAM; their original viewport is unspecified.
/// These tests exercise the real 1280 by 2400 host in Light and Dark, including its 430-pixel panel.</remarks>
public sealed class ReplaceOutputLayoutOwnerReviewTests
{
    /// <summary>Canonical base context has no rows, named kept regions have passive mappings.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nt51926KeepsNamedRegionsInClickableMappings(bool dark)
    {
        using var workspace = TempWorkspace.Create("replace-owner-kept");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, height: 2400, dark: dark);
        await host.LoadCtrlRamAsync("NT51926", "nt51926-fw200-single-auto-prj-597-20260718");
        OutputLayoutPanelModel model = host.Model;
        MemoryCoverageSegmentViewModel[] context = [.. model.RowSegments.Where(static segment =>
            segment.Disposition == MemoryWorkflowDisposition.Kept && segment.FillRole == MemoryCoverageFillRole.Kept &&
            segment.ContentRole is not (MemoryContentRole.CtrlRam or MemoryContentRole.Reserved or MemoryContentRole.CustomerInformation))];
        Assert.NotEmpty(context);
        Assert.All(context, segment => Assert.DoesNotContain(model.Rows.SelectMany(static row => row.Members),
            row => OutputLayoutRowIdentity.For(row) == OutputLayoutRowIdentity.For(segment)));
        MemoryCoverageSegmentViewModel[] named = [.. model.RowSegments.Where(static segment =>
            segment.Disposition == MemoryWorkflowDisposition.Kept && segment.ContentRole == MemoryContentRole.CtrlRam)];
        Assert.Contains(named, static segment => segment.CtrlRamRegionRole == CtrlRamRegionRole.Normal);
        Assert.Contains(named, static segment => segment.CtrlRamRegionRole == CtrlRamRegionRole.Vn);
        Assert.All(named, segment => Assert.Contains(model.Rows, row => row.Group == OutputLayoutGroupKind.Kept &&
            row.Members.Contains(segment)));
        Assert.All(named, segment =>
        {
            Border mapping = OutputLayoutPanelTestHost.MappingFor(host.Panel, segment);
            Assert.False(mapping.Focusable);
            _ = Assert.Single(mapping.GetVisualDescendants().OfType<Button>());
        });
        Assert.False(host.Inline.IsVisible);
        Assert.Equal(model.FocusLanes.Count, OutputLayoutPanelTestHost.LinesOf(host.Panel).Length);
        Canvas bar = host.Panel.FindControl<Canvas>("LayoutBar")!;
        Assert.All(bar.Children, block => Assert.Equal(
            Assert.IsType<MemoryCoverageSegmentViewModel>(block.DataContext).AccessibleDetail, AutomationProperties.GetName(block)));
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.False(host.Inline.IsVisible);
        Assert.Equal(model.RowSegments.Select(OutputLayoutRowIdentity.For), host.Model.RowSegments.Select(OutputLayoutRowIdentity.For));
        Assert.Equal(model.WarningCount, host.Model.WarningCount);
        Assert.Equal(model.ErrorCount, host.Model.ErrorCount);
        host.Capture($"replace-owner-nt51926-kept-{(dark ? "dark" : "light")}");
    }

    /// <summary>The expanded Normal row aligns its anchors and technical label and centres padded zoom content in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nt51926ExpandedLeafAlignsColumnsFactsAndTechnicalDetails(bool dark)
    {
        using var workspace = TempWorkspace.Create("replace-owner-alignment");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, height: 2400, dark: dark);
        await host.LoadCtrlRamAsync("NT51926", "nt51926-fw200-single-auto-prj-597-20260718");
        MemoryCoverageSegmentViewModel normal = host.Model.Rows.SelectMany(static row => row.Members)
            .First(static segment => segment.ContentRole == MemoryContentRole.CtrlRam && segment.CtrlRamRegionRole == CtrlRamRegionRole.Normal);
        host.Open(normal);
        Control body = host.Inline;
        OutputLayoutPanelRow mapping = host.Model.Rows.First(row => row.Members.Contains(normal));
        Assert.Equal("Master", mapping.Bands[0].Title);
        Assert.Contains(normal, mapping.Bands[0].Ranges);
        Button nameRow = OutputLayoutPanelTestHost.MappingFor(host.Panel, normal).GetVisualDescendants().OfType<Button>()
            .First(static button => button.Classes.Contains("outputLayoutMappingButton"));
        Assert.Contains(body.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == normal.SourceLabel);
        Assert.Contains(body.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == normal.SizeValue);
        Assert.True(nameRow.IsEffectivelyVisible);
        Button technical = Assert.Single(body.GetVisualDescendants().OfType<Button>(),
            static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Technical");
        TextBlock facts = Assert.Single(body.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == host.Model.Text.MemoryTargetAddressLabel);
        TextBlock technicalLabel = Assert.IsType<TextBlock>(Assert.IsType<Grid>(technical.Content).Children[0]);
        OutputLayoutPanelAlignmentTests.Near(host.Bounds(facts).Left, host.Bounds(technicalLabel).Left);
        Assert.True(technical.Focus(NavigationMethod.Tab));
        host.Render();
        OutputLayoutPanelAlignmentTests.Near(host.Bounds(facts).Left, host.Bounds(technicalLabel).Left);
        Assert.True(technical.IsFocused);
        host.Capture($"replace-owner-nt51926-expanded-{(dark ? "dark" : "light")}");
    }

    /// <summary>Neutral and coloured zoom fills use exactly the main bar's typed foreground rule.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZoomLabelsOnLightAndDarkFillsShareTheMainBarForeground(bool dark)
    {
        MemoryCoverageFillRole[] roles = [MemoryCoverageFillRole.Neutral, MemoryCoverageFillRole.Kept, MemoryCoverageFillRole.CtrlRamNormal];
        MemoryCoverageSegmentViewModel[] ranges = [.. roles.Select((role, index) => OutputLayoutPanelTestHost.Slice(index * 100, (index + 1) * 100,
            $"Region {index}", role: role, contentRole: MemoryContentRole.CtrlRam))];
        var text = ShellTextResources.For(ShellLanguage.English);
        MemoryFocusLaneViewModel lane = Assert.Single(MemoryFocusLaneViewModel.Create(
            ranges.Select((range, index) => new MemoryCoverageLogicalItemViewModel($"region-{index}", [range], text)), text));
        using OutputLayoutPanelTestHost host = new(new([OutputLayoutPanelTestHost.Parent(ranges)]), dark: dark);
        host.Click(host.Lines[0]);
        CtrlRamZoomBar zoom = Assert.Single(host.Inline.GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Canvas rail = Assert.Single(zoom.GetVisualDescendants().OfType<Canvas>(), static canvas => canvas.Name == "CtrlRamZoomRail");
        for (int index = 0; index < roles.Length; index++)
        {
            TextBlock label = Assert.Single(rail.Children[index].GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(OutputLayoutRowIdentity.For(ranges[index]), OutputLayoutRowIdentity.For(lane.Ranges[index]));
            IBrush expected = ThemeBrush(host.Panel, index < 2 ? "NfcTextStrongBrush" : "NfcSurfaceBrush");
            Assert.Equal(expected, label.Foreground);

            OutputLayoutPanelAlignmentTests.Near(host.Bounds(rail).Center.Y, host.Bounds(label).Center.Y);
        }
    }

    /// <summary>Resolves a themed brush for the variant the control is rendered in.</summary>
    private static IBrush ThemeBrush(Control control, string key)
    {
        Assert.True(control.TryFindResource(key, control.ActualThemeVariant, out object? value));
        return Assert.IsType<IBrush>(value, exactMatch: false);
    }


}
