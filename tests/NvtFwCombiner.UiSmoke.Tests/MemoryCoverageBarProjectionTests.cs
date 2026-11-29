using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Visual grouping preserves physical ranges and original slice identities read by the panel.</summary>
public sealed class MemoryCoverageBarProjectionTests
{
    /// <summary>The illustrative group retains all eight original slices in physical range order.</summary>
    [Fact]
    public void AdjacentSmallSlicesRetainOriginalReferencesAndInclusiveEndpoints()
    {
        MemoryCoverageSegmentViewModel[] slices = Example();
        IReadOnlyList<MemoryCoverageBarItem> items = MemoryCoverageBarProjection.Create(slices);
        Assert.Equal(3, items.Count);
        MemoryCoverageBarItem group = items[1];
        Assert.Equal(8, group.Slices.Count);
        Assert.Equal("output", group.Slices[0].AddressSpaceId);
        Assert.Equal(0x3F000, group.Slices[0].RangeStart);
        Assert.Equal(0x43000, group.Slices[^1].RangeEndExclusive);
        Assert.Equal(slices, items.SelectMany(static item => item.Slices));
        for (int i = 0; i < 8; i++) { Assert.Same(slices[i + 1], group.Slices[i]); }
        Assert.Equal("0x41000–0x41FFF", $"{group.Slices[5].AddressRangeLabel}");
    }

    /// <summary>Gaps, overlaps, space boundaries, attention and unknown metadata are not hidden by grouping.</summary>
    [Theory]
    [InlineData("gap")]
    [InlineData("overlap")]
    [InlineData("space")]
    [InlineData("unknown")]
    [InlineData("warning")]
    [InlineData("threshold")]
    public void BoundaryOrIncompleteFactsPreventAggregation(string boundary)
    {
        MemoryCoverageSegmentViewModel first = Slice(0, 100);
        MemoryCoverageSegmentViewModel second = Slice(boundary == "gap" ? 101 : boundary == "overlap" ? 99 : 100,
            boundary == "threshold" ? 200 : 100, boundary == "space" ? "other" : boundary == "unknown" ? null : "output",
            boundary == "warning" ? MemoryDiagnosticSeverity.Warning : MemoryDiagnosticSeverity.None);
        // Total weight is exactly 10000: 200 is on, not below, the two-percent threshold.
        MemoryCoverageSegmentViewModel tail = Slice(1000, 10000 - first.BarWidth - second.BarWidth);
        IReadOnlyList<MemoryCoverageBarItem> items = MemoryCoverageBarProjection.Create([first, second, tail]);
        Assert.Equal(3, items.Count);
        Assert.All(items, static item =>
        {
            _ = Assert.Single(item.Slices);
        });
    }

    /// <summary>Empty and degenerate layouts never create a fabricated group.</summary>
    [Fact]
    public void EmptyAndUnknownRangesStayUnaggregated()
    {
        Assert.Empty(MemoryCoverageBarProjection.Create([]));
        MemoryCoverageSegmentViewModel unknown = new("unknown", "input", "detail", MemoryCoverageFillRole.Source, 0);
        Assert.Same(unknown, Assert.Single(Assert.Single(MemoryCoverageBarProjection.Create([unknown])).Slices));
    }

    /// <summary>A pair immediately below the threshold still groups, independently of its content color.</summary>
    [Fact]
    public void JustBelowTwoPercentAggregates()
    {
        MemoryCoverageSegmentViewModel first = Slice(0, 199);
        MemoryCoverageSegmentViewModel second = Slice(199, 199);
        IReadOnlyList<MemoryCoverageBarItem> items = MemoryCoverageBarProjection.Create([first, second, Slice(398, 9602)]);
        Assert.Equal(2, items.Count);
        Assert.Equal([first, second], items[0].Slices);
    }

    /// <summary>Trace keeps exact width and breaks aggregation and supporting rows without hiding adjacent payload.</summary>
    [Fact]
    public void TechnicalTraceRetainsGeometryButNeverJoinsPrimaryGroups()
    {
        MemoryCoverageSegmentViewModel[] slices = Example(withTrace: true);
        IReadOnlyList<MemoryCoverageBarItem> items = MemoryCoverageBarProjection.Create(slices);
        Assert.Equal(slices, items.SelectMany(static item => item.Slices));
        MemoryCoverageBarItem trace = Assert.Single(items, static item => !item.Slices[0].IsPrimaryContent);
        Assert.Same(slices[2], Assert.Single(trace.Slices));
        Assert.All(items.Where(static item => item.Slices.Count > 1), item => Assert.All(item.Slices, static slice => Assert.True(slice.IsPrimaryContent)));
        Assert.DoesNotContain(ReplaceRegionGroupBuilder.CreateLogicalItems(slices, ShellTextResources.For(ShellLanguage.English))
            .SelectMany(static item => item.Segments), static slice => !slice.IsPrimaryContent);
    }

    internal static MemoryCoverageSegmentViewModel[] Example(bool withTrace = false)
    {
        var result = new List<MemoryCoverageSegmentViewModel> { Slice(0, 0x3F000) };
        MemoryCoverageFillRole[] roles = [MemoryCoverageFillRole.CtrlRamNf, MemoryCoverageFillRole.Tp,
            MemoryCoverageFillRole.CtrlRamVn, MemoryCoverageFillRole.TpBackup, MemoryCoverageFillRole.CtrlRamVector,
            MemoryCoverageFillRole.CtrlRamNormal, MemoryCoverageFillRole.CtrlRamMp, MemoryCoverageFillRole.DiffDlm];
        int index = 0;
        long address = 0x3F000;
        foreach (int kib in new[] { 1, 2, 1, 2, 2, 4, 2, 2 })
        {
            result.Add(Slice(address, kib * 1024, fillRole: roles[index], isPrimaryContent: !withTrace || index != 1));
            index++;
            address += kib * 1024;
        }
        result.Add(Slice(0x43000, 0x3D000, fillRole: MemoryCoverageFillRole.Tp));
        return [.. result];
    }

    private static MemoryCoverageSegmentViewModel Slice(long start, double size, string? space = "output", MemoryDiagnosticSeverity severity = MemoryDiagnosticSeverity.None, MemoryCoverageFillRole fillRole = MemoryCoverageFillRole.Dp, bool isPrimaryContent = true)
    {
        long end = checked(start + (long)size);
        string range = $"0x{start:X5}–0x{end - 1:X5}";
        return new MemoryCoverageSegmentViewModel(range, "DP BIN", "Typed display fixture, no firmware execution.",
            fillRole, size,
            rangeStart: start, rangeEndExclusive: end, addressSpaceId: space, addressRangeLabel: range,
            diagnosticSeverity: severity, displayTitle: $"Region 0x{start:X5}",
            isPrimaryContent: isPrimaryContent, logicalCoverageGroupId: $"fixture:{start}");
    }
}
