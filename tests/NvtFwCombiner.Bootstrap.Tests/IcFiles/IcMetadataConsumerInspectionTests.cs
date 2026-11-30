// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes production metadata consumers on both sources without publishing IC routes.</summary>
public sealed partial class IcMetadataConsumerInspectionTests(IcMetadataComparisonFixture fixture, ITestOutputHelper output)
    : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>Retains all 161 explicit comparison pairs, including every blocked AB pair.</summary>
    public static TheoryData<string, string, string, string, int> LayoutCases()
    {
        TheoryData<string, string, string, string, int> rows = [];
        foreach ((string file, string layout, string family, string map, int pins) in IcMetadataComparisonInventory.Rows())
        {
            rows.Add(file, layout, family, map, pins);
        }

        return rows;
    }

    /// <summary>Every runnable layout compares complete missing-artifact outcomes; blocked rows retain exact facts.</summary>
    [Theory]
    [MemberData(nameof(LayoutCases))]
    public void EveryLayoutRunsTheInspectorOrPinsItsExactProjectionBlocker(
        string file, string layoutId, string familyPath, string mapId, int pins)
    {
        IcMetadataProjection projected = fixture.Project(file, layoutId);
        FirmwareFamilyResolutionDefinition product = fixture.Families[familyPath];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == mapId);
        string[] errors = IcMetadataProjectionComparisonTests.ErrorValues(fixture.Catalog.Ics[file].Layouts[layoutId], projected);
        Assert.Equal(IcMetadataComparisonInventory.Expected(pins).Where(static value => value.StartsWith("Error[", StringComparison.Ordinal)), errors);
        ComparePendingOrPin(product, map, projected, pins, errors);
    }

    /// <summary>Counts measured executable and pinned rows rather than reusing the old estimated report.</summary>
    [Fact]
    public void InventoryHasExactly138Complete9PartialAnd14BlockedConsumerRows()
    {
        (string File, string Layout, string Family, string Map, int Pins)[] rows = IcMetadataComparisonInventory.Rows();

        Assert.Equal(161, rows.Length);
        Assert.Equal(158, rows.Select(static row => (row.File, row.Layout)).Distinct().Count());
        Assert.Equal(138, rows.Count(static row => row.Pins is not (7 or 10 or 13 or 14 or 16)));
        Assert.Equal(9, rows.Count(static row => row.Pins is 7 or 10));
        Assert.Equal(14, rows.Count(static row => row.Pins is 13 or 14 or 16));
        Assert.Equal(23, rows.Count(static row => row.Pins is 7 or 10 or 13 or 14 or 16));
    }

    private void ComparePendingOrPin(FirmwareFamilyResolutionDefinition product, FirmwareImageMap map,
        IcMetadataProjection projected, int pins, string[] errors)
    {
        if (pins is 13 or 14 or 16)
        {
            // These full-image reference locators cannot enter the TP-local product map.
            // Do not substitute product locators or silently compare an intersection.
            output.WriteLine($"PINNED: {map.MapId}: {string.Join(" | ", errors)}; " +
                "reference-base needs an owner-declared full-image metadata binding, not tp-a-input/tp-b-input.");
            Assert.Contains(projected.Structures, static structure => structure.ArtifactBindingId == "reference-base");
            return;
        }

        string member = map.Applicability.MemberIds[0];
        TopologySelection? topology = IcMetadataComparisonFixture.MapTopology(map);
        ResolvedMetadataPlan baseline = IcMetadataComparisonFixture.ConsumerPlan(map, member,
            product.GetStructuresForMap(map.MapId), topology);
        ResolvedMetadataPlan candidate = IcMetadataComparisonFixture.ConsumerPlan(map, member,
            projected.Structures, topology, projected.Bindings);
        MetadataInspectionSnapshot expected = FirmwareMetadataInspector.Inspect(baseline, []);
        MetadataInspectionSnapshot actual = FirmwareMetadataInspector.Inspect(candidate, []);

        EqualSnapshots(expected, actual);
        Assert.Equal(product.GetStructuresForMap(map.MapId).Count, actual.Results.Count);
        Assert.All(actual.Results, static result => Assert.Equal(MetadataInspectionState.WaitingForArtifact, result.State));
        output.WriteLine(pins is 7 or 10
            ? $"PARTIAL: {map.MapId}: product-declared TP structures compare; version-info lacks at.within and a product DP metadata owner."
            : $"COMPARED: {map.MapId}: missing-artifact consumer result; unknown integrity still blocks publication.");
    }
}
