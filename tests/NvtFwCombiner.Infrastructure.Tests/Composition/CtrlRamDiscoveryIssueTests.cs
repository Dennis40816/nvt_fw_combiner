using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.Tests.FlashMaps;

namespace NvtFwCombiner.Infrastructure.Tests.Composition;

/// <summary>Tests ctrl ram discovery issue tests.</summary>
public sealed class CtrlRamDiscoveryIssueTests
{
    /// <summary>Create Display Marker Slot Carries Marker Reason.</summary>
    [Fact]
    public void CreateDisplayMarkerSlotCarriesMarkerReason()
    {
        BuiltInTpFlashMapCatalog.Catalog catalog = new([],
            [new BuiltInTpFlashMapCatalog.PendingTpFlashMap("NT00001", new(1, 0, 0), "Owner map is pending")]);
        CtrlRamInspectionDisplay display = BuiltInCtrlRamAuthoringAdapter.CreateDisplay(
            "NT00001", "1", null, "1.0.0", false, catalog);
        Assert.Equal("Owner map is pending", display.Issue);
        Assert.Empty(display.Regions);
    }

    /// <summary>Create Display Map Slot Leaves Issue Null.</summary>
    [Fact]
    public void CreateDisplayMapSlotLeavesIssueNull()
    {
        BuiltInTpFlashMapCatalog.Catalog catalog = new(
            [TpFlashMapCatalogTestData.Profile("NT00001", kind: TpFlashMapRegionKind.CtrlRam)]);
        CtrlRamInspectionDisplay display = BuiltInCtrlRamAuthoringAdapter.CreateDisplay(
            "NT00001", "1", null, "1.0.0", false, catalog);
        Assert.Null(display.Issue);
        _ = Assert.Single(display.Regions);
    }
}
