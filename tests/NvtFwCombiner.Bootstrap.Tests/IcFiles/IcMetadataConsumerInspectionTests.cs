// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes production metadata consumers on both sources without publishing IC routes.</summary>
public sealed partial class IcMetadataConsumerInspectionTests(IcMetadataComparisonFixture fixture, ITestOutputHelper output)
    : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>Retains all 158 explicit comparison pairs, including every reference-base pair.</summary>
    public static TheoryData<string, string, string, string, int> LayoutCases()
    {
        TheoryData<string, string, string, string, int> rows = [];
        foreach ((string file, string layout, string family, string map, int pins) in IcMetadataComparisonInventory.Rows())
        {
            rows.Add(file, layout, family, map, pins);
        }

        return rows;
    }

    /// <summary>Every layout compares complete missing-artifact outcomes and retains integrity diagnostics.</summary>
    [Theory]
    [MemberData(nameof(LayoutCases))]
    public void EveryLayoutRunsTheInspectorOrPinsItsExactProjectionBlocker(
        string file, string layoutId, string familyPath, string mapId, int pins)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(familyPath);
        ArgumentNullException.ThrowIfNull(mapId);
        IcMetadataProjection projected = fixture.Project(file, layoutId);
        FirmwareFamilyResolutionDefinition product = fixture.Families[familyPath];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == mapId);
        string[] errors = IcMetadataProjectionComparisonTests.ErrorValues(fixture.Catalog.Ics[file].Layouts[layoutId], projected);
        Assert.Equal(IcMetadataComparisonInventory.Expected(pins).Where(static value => value.StartsWith("Error[", StringComparison.Ordinal)), errors);
        ComparePending(product, map, projected);
    }

    /// <summary>Every row has executable metadata, with only independent integrity diagnostics remaining.</summary>
    [Fact]
    public void InventoryHasExactly158CompleteConsumerRows()
    {
        (string File, string Layout, string Family, string Map, int Pins)[] rows = IcMetadataComparisonInventory.Rows();

        Assert.Equal(158, rows.Length);
        Assert.Equal(155, rows.Select(static row => (row.File, row.Layout)).Distinct().Count());
        Assert.Equal(158, rows.Count(row => fixture.Project(row.File, row.Layout).Errors.All(
            static error => error.Subject == "integrity.header-crc")));
        Assert.Equal(20, rows.Count(static row => row.Pins is 7 or 10 or 13 or 14 or 16));
    }

    private void ComparePending(FirmwareFamilyResolutionDefinition product, FirmwareImageMap map,
        IcMetadataProjection projected)
    {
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
        output.WriteLine($"COMPARED: {map.MapId}: missing-artifact consumer result; unknown integrity still blocks publication.");
    }
}
