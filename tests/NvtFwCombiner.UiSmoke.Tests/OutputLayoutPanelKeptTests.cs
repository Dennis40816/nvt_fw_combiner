// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Preserved base context stays on the bar while only named regions and exceptions receive rows.</summary>
public sealed class OutputLayoutPanelKeptTests
{
    /// <summary>Typed identity, role and disposition control visibility even when localized labels are identical.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnnamedBaseHasNoMappingOrInteractionButRetainsItsAccessibleBarRange(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        MemoryCoverageSegmentViewModel context = Base(0, "Normal CtrlRAM");
        MemoryCoverageSegmentViewModel named = OutputLayoutPanelTestHost.Slice(100, 200, "Base flash",
            MemoryWorkflowDisposition.Kept, role: MemoryCoverageFillRole.CtrlRamNormal, contentRole: MemoryContentRole.CtrlRam);
        MemoryCoverageSegmentViewModel write = OutputLayoutPanelTestHost.Slice(200, 300, "Data", MemoryWorkflowDisposition.WillReplace);
        using OutputLayoutPanelTestHost host = new(new([context, named, write], writeDisposition: MemoryWorkflowDisposition.WillReplace),
            language: language);
        Assert.Equal([named, write], host.Panel.Model!.Rows.SelectMany(static row => row.Members));
        _ = Assert.Single(host.Lines);
        Assert.Equal(3, host.Bar.Children.Count);
        Control block = host.Bar.Children[0];
        Assert.Equal(context.AccessibleDetail, AutomationProperties.GetName(block));
        Assert.False(block.Focusable);
        Assert.False(block.IsHitTestVisible);
        Assert.Null(block.Tag);
        Assert.False(block.Focus());
        host.Click(block);
        Assert.False(host.Inline.IsVisible);
        Assert.True(host.Mapping(0).IsEffectivelyVisible);
        host.Panel.Labels = ShellTextResources.For(chinese ? ShellLanguage.English : ShellLanguage.ChineseTraditional);
        host.Layout();
        Assert.False(host.Inline.IsVisible);
        Assert.False(host.Mapping(0).Focusable);
    }

    /// <summary>Warnings, errors, conflicts and observed state badges survive base-context suppression.</summary>
    [AvaloniaFact]
    public void UnnamedBaseExceptionsRemainListedAndAddressOrdered()
    {
        MemoryCoverageSegmentViewModel[] exceptions =
        [
            Base(100, "Same", severity: MemoryDiagnosticSeverity.Warning),
            Base(200, "Same", severity: MemoryDiagnosticSeverity.Error),
            Base(300, "Same", observed: MemoryObservedChange.Changed),
            Base(400, "Same", observed: MemoryObservedChange.Unchanged),
            Base(500, "Same", role: MemoryCoverageFillRole.Conflict),
        ];
        using OutputLayoutPanelTestHost host = new(new([.. exceptions.Reverse(), Base(0, "Same")], warningCount: 7, errorCount: 9));
        Assert.Equal(exceptions, host.Panel.Model!.Rows.SelectMany(static row => row.Members));
        Assert.Empty(host.Lines);
        Assert.Equal(7, host.Panel.Model.WarningCount);
        Assert.Equal(9, host.Panel.Model.ErrorCount);
        Assert.All(exceptions, item => Assert.True(OutputLayoutPanelTestHost.MappingFor(host.Panel, item).IsEffectivelyVisible));
    }

    /// <summary>Supplies generic reference context with canonical identity but no named content role.</summary>
    private static MemoryCoverageSegmentViewModel Base(long start, string title,
        MemoryDiagnosticSeverity severity = MemoryDiagnosticSeverity.None,
        MemoryObservedChange observed = MemoryObservedChange.NotObserved,
        MemoryCoverageFillRole role = MemoryCoverageFillRole.Kept)
    {
        return new("range", "Reference", "Preserved bytes", role, 100,
            MemoryWorkflowDisposition.Kept, observed, severity, usesBaseFirmwarePattern: true,
            regionId: "canonical-container", rangeStart: start, rangeEndExclusive: start + 100,
            addressSpaceId: "flash", displayTitle: title, contentRole: MemoryContentRole.Tp);
    }
}
