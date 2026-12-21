using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Visual grouping preserves physical ranges and original slice identities read by the panel.</summary>
public sealed class MemoryCoverageBarProjectionTests
{
    /// <summary>Each small range retains its own physical mapping and original data.</summary>
    [Fact]
    public void AdjacentSmallSlicesRemainIndependent()
    {
        MemoryCoverageSegmentViewModel[] slices = Example();
        var panel = new OutputLayoutPanelModel(slices);
        Assert.Equal(slices, panel.Segments);
        Assert.Equal("0x41000–0x41FFF", panel.Segments[6].AddressRangeLabel);
        Assert.Equal(0x43000, panel.Segments[8].RangeEndExclusive);
    }

    /// <summary>Trace keeps exact width and its display eligibility without hiding adjacent payload.</summary>
    [Fact]
    public void TechnicalTraceRetainsGeometryAndDisplayEligibility()
    {
        MemoryCoverageSegmentViewModel[] slices = Example(withTrace: true);
        var model = new OutputLayoutPanelModel(slices);
        Assert.Equal(slices, model.Segments);
        Assert.Equal(slices.Where(static item => item.IsPrimaryContent), model.Segments.Where(static item => item.IsPrimaryContent));
        MemoryCoverageSegmentViewModel trace = Assert.Single(model.Segments, static slice => !slice.IsPrimaryContent);
        Assert.Same(slices[2], trace);
        Assert.Equal((0x3F400L, 0x3FC00L), (trace.RangeStart!.Value, trace.RangeEndExclusive!.Value));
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
            fillRole, disposition: MemoryWorkflowDisposition.WillWrite,
            rangeStart: start, rangeEndExclusive: end, addressSpaceId: space, addressRangeLabel: range,
            diagnosticSeverity: severity, displayTitle: $"Region 0x{start:X5}",
            isPrimaryContent: isPrimaryContent, logicalCoverageGroupId: $"fixture:{start}");
    }
}
