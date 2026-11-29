// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Detail content and missing-data seams preserve the existing coverage presentation contract.</summary>
public sealed class OutputLayoutPanelDetailsTests
{
    /// <summary>Inline context and the retained shared tooltip show each supplied explanation once in either language.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContextDetailsAndSharedTooltipDoNotRepeatTheirSummary(bool dark, bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ShellTextResources text = ShellTextResources.For(language);
        foreach (bool distinct in new[] { false, true })
        {
            string summary = text.MemorySectionContextDetail;
            string detail = distinct ? text.MemoryDpImageContextDetail : summary;
            MemoryCoverageSegmentViewModel segment = new("0x00000–0x0FFFF", "TP FW", detail,
                MemoryCoverageFillRole.Tp, 0x10000, text: text, rangeStart: 0, rangeEndExclusive: 0x10000,
                compactDetail: summary, addressSpaceId: "flash");
            using OutputLayoutPanelTestHost host = new(new([segment]), width: 388, dark: dark, language: language);
            host.Click(host.Row("1"));
            Assert.False(OutputLayoutPanelTestHost.Body(host.Technical("1")).IsVisible);
            host.Click(host.Technical("1"));
            string?[] visible = [.. OutputLayoutPanelTestHost.Body(host.Row("1"))
                .GetVisualDescendants().OfType<TextBlock>()
                .Where(static block => block.IsEffectivelyVisible).Select(static block => block.Text)];
            _ = Assert.Single(visible, value => StringComparer.Ordinal.Equals(value, summary));
            _ = Assert.Single(visible, static value => value == "flash");
            _ = Assert.Single(visible, value => StringComparer.Ordinal.Equals(value, detail));
            Assert.Equal(1, segment.AccessibleDetail.Split(summary, StringSplitOptions.None).Length - 1);
            Assert.Contains(detail, segment.AccessibleDetail, StringComparison.Ordinal);

            IDataTemplate template = (IDataTemplate)host.Panel.FindResource("MemoryCoverageTooltipTemplate")!;
            host.Window.Content = new ContentControl
            {
                Content = segment,
                ContentTemplate = template,
            };
            host.Window.DataContext = new TextContext(text);
            host.Layout();
            visible = [.. host.Window.GetVisualDescendants().OfType<TextBlock>()
                .Where(static block => block.IsEffectivelyVisible).Select(static block => block.Text)];
            _ = Assert.Single(visible, value => StringComparer.Ordinal.Equals(value, summary));
            _ = Assert.Single(visible, value => StringComparer.Ordinal.Equals(value, detail));
            Assert.Equal(distinct, visible.Any(value => StringComparer.Ordinal.Equals(value, text.DetailLabel)));
        }
    }

    /// <summary>The first detail layer shows supplied initialization and unassigned values verbatim.</summary>
    [AvaloniaTheory]
    [InlineData(false, "Source", "Not assigned")]
    [InlineData(true, "Initialization", "0xFF")]
    public void UnwrittenRowsRetainSuppliedSourceOrInitialization(bool initialized, string label, string value)
    {
        var text = ShellTextResources.For(ShellLanguage.English);
        var segment = new MemoryCoverageSegmentViewModel("0x00000–0x00063", value,
            initialized ? text.MemoryNoPlannedWritesDetail : text.MemorySourceNotAssignedDetail,
            MemoryCoverageFillRole.Neutral, 100, disposition: MemoryWorkflowDisposition.Blank,
            rangeStart: 0, rangeEndExclusive: 100, addressSpaceId: "flash", sourceFieldLabel: label, displayTitle: "Unmapped");
        using var host = new OutputLayoutPanelTestHost(new([segment]));
        host.Click(host.Group(OutputLayoutGroupKind.NotWritten));
        host.Click(host.Row("1"));
        string?[] visible = [.. OutputLayoutPanelTestHost.Body(host.Row("1")).GetVisualDescendants().OfType<TextBlock>()
            .Where(static block => block.IsEffectivelyVisible).Select(static block => block.Text)];
        Assert.Contains(label, visible);
        Assert.Contains(value, visible);
        Assert.Contains(segment.PreservationSummary, visible);
        Assert.Contains(segment.SizeValue, visible);
    }

    /// <summary>Technical details keep processing facts and every per-IC preservation display field.</summary>
    [AvaloniaFact]
    public void TechnicalDisclosureRetainsProcessingAndPreservationContent()
    {
        var segment = new MemoryCoverageSegmentViewModel("range", "DP BIN", "Summary sentence.", MemoryCoverageFillRole.Dp, 100,
            disposition: MemoryWorkflowDisposition.WillWrite, rangeStart: 0, rangeEndExclusive: 100, addressSpaceId: "flash",
            processingFacts: [new("Operation", "copy-dp (Sequence 7)"), new("Region ID", "dp")],
            preservationDetails: [new MemoryLayoutPreservationDetail("kept", 0, MemoryEndpointIdentity.NotApplicable,
                "reference-base", new ByteRange(0, 4), new ByteRange(4, 4))]);
        using var host = new OutputLayoutPanelTestHost(new([segment]));
        host.Click(host.Row("1"));
        host.Click(host.Technical("1"));
        string[] visible = [.. OutputLayoutPanelTestHost.Body(host.Technical("1")).GetVisualDescendants().OfType<TextBlock>()
            .Where(static block => block.IsEffectivelyVisible).Select(static block => block.Text ?? string.Empty)];
        DiffDlmPreservationDetailViewModel preserved = Assert.Single(segment.PreservationDetails);
        Assert.Equal(["Address space", "flash", "Operation", "copy-dp (Sequence 7)", "Region ID", "dp",
            preserved.IcLabel, preserved.BlockLabel, preserved.ArtifactRangeLabel,
            preserved.FlashRangeLabel, preserved.DispositionLabel], visible);
    }

    /// <summary>A partial logical row retains both original operations and its supplied overview section facts.</summary>
    [AvaloniaFact]
    public void LogicalRowRetainsPartProcessingAndOverlappingSectionContext()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        MemoryCoverageSegmentViewModel written = new("write", "NF input", "Written part", MemoryCoverageFillRole.CtrlRamNf, 100,
            disposition: MemoryWorkflowDisposition.WillReplace, rangeStart: 100, rangeEndExclusive: 200,
            addressSpaceId: "flash", contentRole: MemoryContentRole.CtrlRam, ctrlRamRegionRole: CtrlRamRegionRole.Nf,
            processingFacts: [new("Write operation", "replace-nf (Sequence 2)")]);
        MemoryCoverageSegmentViewModel kept = new("keep", "Reference", "Kept part", MemoryCoverageFillRole.CtrlRamNf, 100,
            disposition: MemoryWorkflowDisposition.Kept, rangeStart: 200, rangeEndExclusive: 300,
            addressSpaceId: "flash", contentRole: MemoryContentRole.CtrlRam, ctrlRamRegionRole: CtrlRamRegionRole.Nf,
            processingFacts: [new("Preserve operation", "clone-reference (Sequence 1)")]);
        MemoryCoverageSegmentViewModel logical = Assert.Single(new MemoryCoverageLogicalItemViewModel("nf", [written, kept], text).Ranges);
        MemoryCoverageSegmentViewModel section = new("section", "TP section", "Supplied section explanation", MemoryCoverageFillRole.Tp, 1000,
            rangeStart: 0, rangeEndExclusive: 1000, addressSpaceId: "flash", processingFacts: [new("TP field", "flash [0x100,0x110)")]);
        MemoryCoverageSegmentViewModel otherSpace = new("other", "Other address space", "Not related", MemoryCoverageFillRole.Tp, 1000,
            rangeStart: 0, rangeEndExclusive: 1000, addressSpaceId: "ram");
        using OutputLayoutPanelTestHost host = new(new([logical], contextRows: [section, otherSpace]));
        host.Click(host.Row("1"));
        host.Click(host.Technical("1"));
        string?[] visible = [.. OutputLayoutPanelTestHost.Body(host.Technical("1")).GetVisualDescendants().OfType<TextBlock>()
            .Where(static block => block.IsEffectivelyVisible).Select(static block => block.Text)];
        Assert.Contains("Write operation", visible);
        Assert.Contains("replace-nf (Sequence 2)", visible);
        Assert.Contains("Preserve operation", visible);
        Assert.Contains("clone-reference (Sequence 1)", visible);
        Assert.Contains("TP section", visible);
        Assert.Contains(section.AddressRangeLabel, visible);
        Assert.Contains(section.SizeValue, visible);
        Assert.Contains("Supplied section explanation", visible);
        Assert.Contains("TP field", visible);
        Assert.Contains("flash [0x100,0x110)", visible);
        Assert.DoesNotContain("Other address space", visible);
    }

    /// <summary>A legacy conflict without numerical coordinates or disposition uses only explicit supplemental facts.</summary>
    [AvaloniaFact]
    public void ExplicitConflictPlacementAndGroupEnableTheConflictDesignState()
    {
        var conflict = new MemoryCoverageSegmentViewModel("0x00190–0x00257", "Step 2 and step 3", "Existing conflict description.",
            MemoryCoverageFillRole.Conflict, 200, diagnosticSeverity: MemoryDiagnosticSeverity.Error, logicalCoverageGroupId: "conflict:one");
        using var host = new OutputLayoutPanelTestHost(new([
            OutputLayoutPanelTestHost.Slice(0, 400, "DP"), OutputLayoutPanelTestHost.Slice(600, 1000, "TP"), conflict], errorCount: 1,
            rowOptions: [new(OutputLayoutRowIdentity.For(conflict), OutputLayoutGroupKind.Write, new("flash", 400, 600))]));
        Assert.Equal("Conflict", Assert.Single(host.Row("2").GetVisualDescendants().OfType<TextBlock>(),
            static block => block.Classes.Contains("outputLayoutBadge")).Text);
        Assert.InRange(Math.Abs(host.Bar.Children[2].Bounds.Left - (host.Bar.Bounds.Width * 0.4)), 0, 0.5);
        Assert.InRange(Math.Abs(host.Bar.Children[2].Bounds.Width - (host.Bar.Bounds.Width * 0.2)), 0, 0.5);
    }

    /// <summary>Absent supplemental facts do not invent addresses or classify a resolved diagnostic as unwritten.</summary>
    [AvaloniaFact]
    public void MissingConflictFactsStayAbsentInsteadOfParsingItsText()
    {
        var conflict = new MemoryCoverageSegmentViewModel("0x00190–0x00257", "Will write", "0x190 means Conflict and blocked.",
            MemoryCoverageFillRole.Conflict, 200, diagnosticSeverity: MemoryDiagnosticSeverity.Error, logicalCoverageGroupId: "conflict:one");
        using var host = new OutputLayoutPanelTestHost(new([conflict], errorCount: 1));
        Assert.Empty(host.Panel.Model!.Rows);
        Assert.Empty(host.Bar.Children);
        Assert.Empty(host.Pins.Children);
        Assert.Equal("1 error", host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
    }

    /// <summary>Supplies the existing window-level localization binding used by the retained tooltip.</summary>
    private sealed record TextContext(ShellTextResources Text);
}
