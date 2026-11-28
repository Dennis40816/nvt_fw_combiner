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
/// <remarks>References: D:/NvtFwCombiner-TestArea/review-719-1129/a_marked.png and b_expanded.png.
/// The supplied crops show Light/English NT51926 CtrlRAM; their original viewport is unspecified.
/// These tests exercise the real 1280 by 2400 host in Light and Dark, including its 430-pixel panel.</remarks>
public sealed class ReplaceOutputLayoutOwnerReviewTests
{
    /// <summary>Canonical base context has no rows, named kept regions start collapsed, and pins follow listed addresses.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nt51926KeepsNamedRegionsCollapsedAndNumbersOnlyListedRows(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-owner-kept");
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
        Button group = Group(host, OutputLayoutGroupKind.Kept);
        Assert.False(OutputLayoutPanelTestHost.Body(group).IsVisible);
        Assert.Equal(FormattableString.Invariant($"{model.Rows.Where(static row => row.Group == OutputLayoutGroupKind.Kept)
            .Sum(static row => row.Members.Count)}"),
            Assert.Single(group.GetVisualDescendants().OfType<TextBlock>(), static text => text.Classes.Contains("captionText")).Text);
        Canvas pins = host.Panel.FindControl<Canvas>("LayoutPins")!;
        int[] numbered = [.. pins.Children.OrderBy(pin => host.Bounds(pin).Left)
            .SelectMany(static pin => (OutputLayoutPanelRow[])pin.DataContext!)
            .SelectMany(static row => Enumerable.Range(row.FirstPin, row.Members.Count))];
        Assert.Equal(Enumerable.Range(1, model.Rows.Sum(static row => row.Members.Count)), numbered);
        Assert.All(pins.Children, pin =>
        {
            Assert.True(host.Bounds(pin).Left >= host.Bounds(pins).Left - 0.5);
            Assert.True(host.Bounds(pin).Right <= host.Bounds(pins).Right + 0.5);
        });
        Canvas bar = host.Panel.FindControl<Canvas>("LayoutBar")!;
        Assert.All(bar.Children, block => Assert.Equal(
            Assert.IsType<MemoryCoverageSegmentViewModel>(block.DataContext).AccessibleDetail, AutomationProperties.GetName(block)));
        group.Command!.Execute(null);
        host.Render();
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.True(OutputLayoutPanelTestHost.Body(Group(host, OutputLayoutGroupKind.Kept)).IsVisible);
        Assert.Equal(model.RowSegments.Select(OutputLayoutRowIdentity.For), host.Model.RowSegments.Select(OutputLayoutRowIdentity.For));
        Assert.Equal(model.WarningCount, host.Model.WarningCount);
        Assert.Equal(model.ErrorCount, host.Model.ErrorCount);
        host.Capture($"replace-owner-nt51926-kept-{(dark ? "dark" : "light")}");
    }

    /// <summary>The expanded Normal row aligns its anchors and technical label and centres padded zoom content in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nt51926ExpandedRowAlignsColumnsZoomAndTechnicalDetails(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-owner-alignment");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, height: 2400, dark: dark);
        await host.LoadCtrlRamAsync("NT51926", "nt51926-fw200-single-auto-prj-597-20260718");
        MemoryCoverageSegmentViewModel normal = host.Model.Rows.SelectMany(static row => row.Members)
            .First(static segment => segment.ContentRole == MemoryContentRole.CtrlRam && segment.CtrlRamRegionRole == CtrlRamRegionRole.Normal);
        host.Open(normal);
        Button row = host.RowFor(normal);
        Grid rowGrid = OutputLayoutPanelAlignmentTests.RowGrid(row);
        Grid groupGrid = OutputLayoutPanelAlignmentTests.GroupGrid(Group(host, OutputLayoutGroupKind.Kept));
        OutputLayoutPanelAlignmentTests.Near(10, host.Bounds(rowGrid.Children[1]).Width);
        OutputLayoutPanelAlignmentTests.Near(10, host.Bounds(groupGrid.Children[0]).Width);
        OutputLayoutPanelAlignmentTests.Near(host.Bounds(groupGrid.Children[0]).Left, host.Bounds(rowGrid.Children[1]).Left);
        OutputLayoutPanelAlignmentTests.Near(host.Bounds(groupGrid.Children[1]).Left, host.Bounds(rowGrid.Children[2]).Left);
        Control body = OutputLayoutPanelTestHost.Body(row);
        CtrlRamZoomBar zoom = Assert.Single(body.GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Button position = Assert.Single(zoom.GetVisualDescendants().OfType<Button>(),
            static button => AutomationProperties.GetAutomationId(button) == "CtrlRamZoom.Position");
        Assert.True(position.Focus(NavigationMethod.Tab));
        host.Render();
        TextBlock heading = Assert.IsType<TextBlock>(position.Content);
        Avalonia.Controls.Shapes.Rectangle focus = Assert.Single(position.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Rectangle>(),
            static shape => shape.Name == "PartOutline");
        Assert.True(focus.IsVisible);
        Assert.Equal("Master · CtrlRAM detail · 20 KiB · flash", heading.Text);
        Assert.True(host.Bounds(heading).Top >= host.Bounds(focus).Top + 4 - 0.5);
        Assert.True(host.Bounds(heading).Bottom <= host.Bounds(focus).Bottom - 4 + 0.5);
        Assert.True(host.Bounds(heading).Left >= host.Bounds(focus).Left + 4 - 0.5);
        Assert.All(focus.GetVisualAncestors().OfType<Control>().Where(static ancestor => ancestor.ClipToBounds), ancestor =>
            Assert.True(host.Bounds(ancestor).Inflate(0.5).Contains(host.Bounds(focus)),
                $"{ancestor.GetType().Name} {ancestor.Name} {host.Bounds(ancestor)} clips the outline {host.Bounds(focus)}"));
        Canvas rail = Assert.Single(zoom.GetVisualDescendants().OfType<Canvas>(), static canvas => canvas.Name == "CtrlRamZoomRail");
        StackPanel root = Assert.IsType<StackPanel>(zoom.Content);
        OutputLayoutPanelAlignmentTests.Near(root.Spacing, host.Bounds(rail).Top - host.Bounds(position).Bottom);
        Assert.DoesNotContain(zoom.GetVisualDescendants().OfType<Border>(), static border => border.Name == "CtrlRamPositionUnderline");
        Assert.Equal(["Normal", "MP"], zoom.Data!.Slices.Select(static slice => slice.Label));
        for (int index = 0; index < zoom.Data.Slices.Count; index++)
        {
            Button slice = Assert.IsType<Button>(rail.Children[index]);
            TextBlock label = Assert.Single(slice.GetVisualDescendants().OfType<TextBlock>());
            Assert.True(label.IsEffectivelyVisible);
            OutputLayoutPanelAlignmentTests.Near(host.Bounds(rail).Center.Y, host.Bounds(label).Center.Y);
            Assert.Equal(ThemeBrush(host.Panel, "NfcSurfaceBrush"), label.Foreground);
        }
        Button technical = Assert.Single(body.GetVisualDescendants().OfType<Button>(),
            static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Technical");
        TextBlock facts = Assert.Single(body.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == host.Model.Text.MemoryTargetAddressLabel);
        TextBlock technicalLabel = Assert.IsType<TextBlock>(Assert.IsType<Grid>(technical.Content).Children[0]);
        OutputLayoutPanelAlignmentTests.Near(host.Bounds(facts).Left, host.Bounds(technicalLabel).Left);
        Assert.True(technical.Focus(NavigationMethod.Tab));
        host.Render();
        OutputLayoutPanelAlignmentTests.Near(host.Bounds(facts).Left, host.Bounds(technicalLabel).Left);
        Assert.All(host.Panel.GetVisualDescendants().OfType<Button>()
            .Where(static button => button.IsEffectivelyVisible && button.Classes.Contains("hexChangedBlockRow")),
            header => OutputLayoutPanelAlignmentTests.AssertCentred(host.Bounds, header));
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
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        MemoryFocusLaneViewModel lane = Assert.Single(MemoryFocusLaneViewModel.Create(
            ranges.Select((range, index) => new MemoryCoverageLogicalItemViewModel($"region-{index}", [range], text)), text));
        using OutputLayoutPanelTestHost host = new(new(ranges,
            laneLinks: ranges.Select(range => new OutputLayoutLaneLink(OutputLayoutRowIdentity.For(range), lane))), dark: dark);
        host.Click(host.Row("1"));
        CtrlRamZoomBar zoom = Assert.Single(OutputLayoutPanelTestHost.Body(host.Row("1")).GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Canvas rail = Assert.Single(zoom.GetVisualDescendants().OfType<Canvas>(), static canvas => canvas.Name == "CtrlRamZoomRail");
        for (int index = 0; index < roles.Length; index++)
        {
            TextBlock label = Assert.Single(rail.Children[index].GetVisualDescendants().OfType<TextBlock>());
            TextBlock main = Assert.Single(host.Bar.Children[index].GetVisualDescendants().OfType<TextBlock>());
            IBrush expected = ThemeBrush(host.Panel, index < 2 ? "NfcTextStrongBrush" : "NfcSurfaceBrush");
            Assert.Equal(expected, label.Foreground);
            Assert.Equal(main.Foreground, label.Foreground);
            OutputLayoutPanelAlignmentTests.Near(host.Bounds(rail).Center.Y, host.Bounds(label).Center.Y);
        }
    }

    /// <summary>Resolves a themed brush for the variant the control is rendered in.</summary>
    private static IBrush ThemeBrush(Control control, string key)
    {
        Assert.True(control.TryFindResource(key, control.ActualThemeVariant, out object? value));
        return Assert.IsType<IBrush>(value, exactMatch: false);
    }

    /// <summary>Locates the current production group after a publication rebuild.</summary>
    private static Button Group(ReplaceOutputLayoutTestHost host, OutputLayoutGroupKind kind)
    {
        return Assert.Single(host.Panel.GetVisualDescendants().OfType<Button>(),
            button => AutomationProperties.GetAutomationId(button) == $"OutputLayout.Group.{kind}");
    }
}
