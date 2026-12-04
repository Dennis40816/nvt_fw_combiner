// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains complete declarations separately from effective bank read contracts.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{
    /// <summary>Every inventory row compares every declared structure and every comparer field.</summary>
    [Theory]
    [MemberData(nameof(LayoutCases))]
    public void EveryMappedLayoutRetainsItsCompleteDeclaredStructureComparison(
        string file, string layoutId, string familyPath, string mapId, int pins)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(familyPath);
        ArgumentNullException.ThrowIfNull(mapId);
        IcLayout layout = fixture.Catalog.Ics[file].Layouts[layoutId];

        string[] differences = Measure(layout, fixture.Families[familyPath].GetStructuresForMap(mapId));

        Assert.Equal(IcMetadataComparisonInventory.Declared(pins), differences);
    }

    /// <summary>Local resolution reads and both reference Headers have identical complete effective contracts.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void ReferenceBaseEffectiveReadContractsAreExactlyEqual(string file, string layoutId, string mapId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(mapId);
        IcLayout layout = fixture.Catalog.Ics[file].Layouts[layoutId];
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, layout);
        (IcPublishedRoute route, _, _) = IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layoutId)[0];
        (BankReplaceRouteBinding binding, _) = IcMetadataComparisonFixture.ReferenceBaseLocal(route.RouteId);
        Assert.Equal(mapId, binding.Definition.Layout.MapId);

        // V2 ValidateBankAddresses reads A's declaration from the reference image;
        // the same lowering-derived pair already supplies the effective B contract.
        FirmwareMetadataStructure[] effective = [.. expected.Select(structure =>
            structure.StructureId == "type-ab-tpa-tp-flash-header"
                ? DerivedReferenceBaseHeaders(binding, structure).A
                : structure)];

        Assert.Equal(IcMetadataComparisonInventory.Expected(0), Measure(layout, effective, projection));
    }
}
