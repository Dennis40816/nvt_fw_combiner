// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Loaded AB inputs retain physical-bank facts in the production layered panel.</summary>
public sealed class AbMemoryLayoutControlTests
{
    /// <summary>LDC input children use declared names while DP regions retain their declared names.</summary>
    [AvaloniaFact]
    public async Task LdcChildrenUseDeclaredNamesWithoutRenamingDpRegions()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-ldc-bank-labels");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        UiLaunchOptions options = UiLaunchOptions.Parse(Ab951VisualInputs.Arguments(workspace));
        Assert.Empty(options.Issues);
        host.Shell.ShowHomeCommand.Execute(null);
        await MainWindow.ApplyAbMergeLaunchAsync(host.Shell, options.AbMerge!, TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("ldc-input", Ab951VisualInputs.Ldc(workspace), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        OutputLayoutNodeViewModel ldc = Assert.Single(host.Model.Nodes, node => node.Node.File == MemoryArtifactKind.Ldc);
        Assert.Equal("LDC AB", ldc.DisplayName);
        Assert.Equal(["Ldc Primary", "Ldc Backup"], ldc.Children.Select(node => node.DisplayName));
        OutputLayoutNodeViewModel dp = Assert.Single(host.Model.Nodes, node => node.Node.File == MemoryArtifactKind.DpAb);
        Assert.Equal(["DP A (before TP)", "DP A (after TP)", "Ldc Primary",
            "DP B (before TP)", "DP B (after TP)", "Ldc Backup"],
            dp.Children.Select(node => node.DisplayName));
    }

    /// <summary>DP and both TP banks expose exact supplied details without changing input selection.</summary>
    [AvaloniaTheory]
    [InlineData(1440, 900, false, false)]
    [InlineData(1440, 900, true, true)]
    [InlineData(980, 640, false, true)]
    [InlineData(980, 640, true, false)]
    public async Task LoadedAbRowsRetainBothBanksAndDetails(int width, int height, bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("ab-memory-controls");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width, height, dark, chinese);
        await host.LoadAbAsync();
        Assert.All(host.Shell.Merge.AbMergeSlots, static slot => Assert.True(slot.HasFile));
        CtrlRamSelectorLayoutTests.AssertMergePanelAlignment(host.Window);
        OutputLayoutPanelModel original = host.Model;
        MemoryLayoutSegment dp = Assert.Single(original.Layout!.AfterSegments, static segment => segment.Range.Start == 0);
        MemoryLayoutSegment a = Assert.Single(original.Layout!.AfterSegments, static segment => segment.Range.Start == 0x7000);
        MemoryLayoutSegment b = Assert.Single(original.Layout!.AfterSegments, static segment => segment.Range.Start == 0x47000);
        Assert.Equal(0x7000, dp.Range.EndExclusive);
        Assert.Equal(0x40000, a.Range.EndExclusive);
        Assert.Equal(0x80000, b.Range.EndExclusive);
        host.AssertDetails(dp);
        host.AssertDetails(a);
        host.AssertDetails(b);
        Assert.Same(original, host.Model);
        Assert.Equal("NT51929", host.Shell.WorkflowSession.SelectedIc);
        Assert.Equal(ExperienceIds.AbMerge, host.Shell.Merge.SelectedMergeMode);
        host.Capture($"ab-layout-{width}-{height}-{dark}-{chinese}");
    }
}
