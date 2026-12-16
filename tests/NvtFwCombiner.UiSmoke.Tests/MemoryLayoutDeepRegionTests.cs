using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Declared descendants use the production panel's existing recursive controls.</summary>
public sealed class MemoryLayoutDeepRegionTests
{
    /// <summary>A disjoint parent keeps exact size and source slices; a conflict in its gap is unrelated.</summary>
    [Fact]
    public void DisjointRegionKeepsMixedReplacementAndExactConflictParticipation()
    {
        MemoryCoverageSegmentViewModel replaced = OutputLayoutPanelTestHost.Slice(0, 10, "Replacement",
            MemoryWorkflowDisposition.WillReplace, slot: "replacement");
        MemoryCoverageSegmentViewModel kept = OutputLayoutPanelTestHost.Slice(20, 30, "Reference",
            MemoryWorkflowDisposition.Kept, slot: "reference");
        var declaration = new FirmwareRegion("declared", null, FirmwareRegionOwner.Dp, FirmwareRegionKind.Code,
            new ByteRange(0, 30), FirmwareWriteConstraint.ExplicitRange);
        var region = new MemoryLayoutRegion(declaration, MemoryContentRole.Dp, [new(0, 10), new(20, 10)], [], []);
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        MemoryCoverageSegmentViewModel node = MemoryCoverageBarProjection.ContentRun([replaced, kept], text, region, []);
        Assert.Equal("0x14 (0.02 KiB)", node.SizeValue);
        Assert.Equal("0x00000-0x00009, 0x00014-0x0001D", node.AddressRangeLabel);
        Assert.Equal(text.GetMemoryCoveragePartialReplaceLabel(), node.ChangeLabel);
        Assert.Equal([replaced, kept], node.DisplayParts);
        MemoryCoverageSegmentViewModel gap = OutputLayoutPanelTestHost.Slice(10, 20, "Gap conflict", role: MemoryCoverageFillRole.Conflict);
        Assert.False(new OutputLayoutPanelModel([node, gap]).HasProblem(node));
        MemoryCoverageSegmentViewModel overlap = OutputLayoutPanelTestHost.Slice(25, 26, "Conflict", role: MemoryCoverageFillRole.Conflict);
        Assert.True(new OutputLayoutPanelModel([node, overlap]).HasProblem(node));
    }

    /// <summary>Both themes retain an opened AB path through a new localized publication.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task DeclaredDescendantsUseTheSameDisclosureAndSurviveRedraw(bool dark, bool ab)
    {
        using var workspace = TempWorkspace.Create("layout-declared-levels");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        if (ab) { await host.LoadAbAsync(); }
        else { await host.LoadStandardAsync(); }
        OutputLayoutPanelRow row = host.Model.Rows.First(row => Depth(row.Children) >= 2);
        OutputLayoutPanelTestHost.MappingFor(host.Panel, row.Primary).GetVisualDescendants().OfType<Button>()
            .First(button => button.Classes.Contains("outputLayoutMappingButton")).Command!.Execute(null);
        host.Render();
        var path = new List<OutputLayoutRowIdentity>();
        IReadOnlyList<MemoryCoverageSegmentViewModel> children = row.Children;
        while (children.Count > 0)
        {
            MemoryCoverageSegmentViewModel child = children.MaxBy(segment => Depth([segment]))!;
            OutputLayoutRowIdentity identity = OutputLayoutRowIdentity.For(child);
            Button button = Child(identity);
            Assert.True(button.Focus(NavigationMethod.Tab));
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Render();
            Assert.Equal(ExpandCollapseState.Expanded, ControlAutomationPeer.CreatePeerForElement(button)
                .GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState);
            Assert.Contains(button.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == child.AddressRangeLabel);
            path.Add(identity);
            children = child.ExpandableParts;
        }
        Assert.True(path.Count >= 2); // The file row is the first visible level.
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Shell.Merge.RefreshMergeMemoryMapState();
        host.Render();
        foreach (OutputLayoutRowIdentity identity in path)
        {
            Assert.Equal(ExpandCollapseState.Expanded, ControlAutomationPeer.CreatePeerForElement(Child(identity))
                .GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState);
        }

        Button Child(OutputLayoutRowIdentity identity)
        {
            return host.Inline.GetVisualDescendants().OfType<Button>().Single(button =>
                button.Classes.Contains("outputLayoutMappingButton") &&
                button.DataContext is MemoryCoverageSegmentViewModel segment && OutputLayoutRowIdentity.For(segment) == identity);
        }
    }

    /// <summary>Reloading the same AB reference retains every opened declared region.</summary>
    [AvaloniaFact]
    public async Task ReplaceReferenceReloadKeepsTheDeclaredOpenPath()
    {
        using var workspace = TempWorkspace.Create("layout-replace-reload");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(host);
        OutputLayoutPanelRow row = host.Model.Rows.First(row => Depth(row.Children) >= 2);
        OutputLayoutPanelTestHost.MappingFor(host.Panel, row.Primary).GetVisualDescendants().OfType<Button>()
            .First(button => button.Classes.Contains("outputLayoutMappingButton")).Command!.Execute(null);
        host.Render();
        var path = new List<OutputLayoutRowIdentity>();
        IReadOnlyList<MemoryCoverageSegmentViewModel> children = row.Children;
        while (children.Count > 0)
        {
            MemoryCoverageSegmentViewModel child = children.MaxBy(segment => Depth([segment]))!;
            OutputLayoutRowIdentity identity = OutputLayoutRowIdentity.For(child);
            Child(identity).Command!.Execute(null);
            host.Render();
            path.Add(identity);
            children = child.ExpandableParts;
        }
        Assert.True(path.Count >= 2);
        string reference = host.Shell.Replace.ReplaceBaseSlot.FilePath!;
        Task reload = host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            reference, TestContext.Current.CancellationToken);
        host.Render();
        Assert.False(host.Inline.IsVisible);
        await reload;
        await host.SettleAsync();
        Assert.True(host.Inline.IsVisible);
        foreach (OutputLayoutRowIdentity identity in path)
        {
            Assert.Equal(ExpandCollapseState.Expanded, ControlAutomationPeer.CreatePeerForElement(Child(identity))
                .GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState);
        }

        Button Child(OutputLayoutRowIdentity identity)
        {
            return host.Inline.GetVisualDescendants().OfType<Button>().Single(button =>
                button.Classes.Contains("outputLayoutMappingButton") &&
                button.DataContext is MemoryCoverageSegmentViewModel segment && OutputLayoutRowIdentity.For(segment) == identity);
        }
    }

    /// <summary>Declared DP fields use their parent's readable name in address order, in both languages.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeclaredFieldsUseReadableParentNamesAndKeepOpaqueIdentity(bool chinese)
    {
        using var workspace = TempWorkspace.Create("layout-region-names");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        await host.LoadStandardAsync();
        MemoryCoverageSegmentViewModel dp = host.Model.Rows.SelectMany(row => row.Children)
            .Single(segment => segment.ContentRole == MemoryContentRole.Dp);
        Assert.Equal("DP BIN", dp.DisplayTitle);
        Assert.Equal(["DP BIN #1", "DP BIN #2", "DP BIN #3"],
            dp.DeclaredChildren.Select(child => child.DisplayTitle));
        Assert.Equal(dp.DeclaredChildren.OrderBy(child => child.RangeStart), dp.DeclaredChildren);
        MemoryCoverageSegmentViewModel anchor = Assert.Single(dp.DeclaredChildren,
            child => child.RangeStart == 0x4004);
        Assert.Equal("initial-code-cmd1-page0-anchor", anchor.RegionId);
        Assert.Equal(anchor.RegionId, OutputLayoutRowIdentity.For(anchor).Region);
        Assert.DoesNotContain(anchor.RegionId!, anchor.DisplayTitle, StringComparison.Ordinal);
    }

    private static int Depth(IReadOnlyList<MemoryCoverageSegmentViewModel> nodes)
    {
        return nodes.Count == 0 ? 0 : 1 + nodes.Max(node => Depth(node.ExpandableParts));
    }
}
