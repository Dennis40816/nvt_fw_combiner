// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks every migrated map and supported count against its previous Backup position.</summary>
public sealed class CountDerivedEndFlagTests(IcRuleComparisonProducts products)
{
    /// <summary>The shared rule preserves the existing positions for each count and map member.</summary>
    [Theory]
    [InlineData(1, 0x2EFFC)]
    [InlineData(2, 0x2FFFC)]
    [InlineData(3, 0x30FFC)]
    [InlineData(4, 0x31FFC)]
    [InlineData(5, 0x33FFC)]
    [InlineData(6, 0x34FFC)]
    [InlineData(7, 0x35FFC)]
    [InlineData(8, 0x36FFC)]
    public void EveryMapRetainsItsCountPosition(byte count, int expectedMarker)
    {
        byte[] image = new byte[0x40000];
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x7168), 0x1F200);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x7114), 0xDEFF);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x716C), 0x2D100);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x7120), 0x13FF);
        image[0x1F217] = count;
        NvtEndFlagTestData.WriteBackup(image, expectedMarker);
        image[expectedMarker - 0xFFC + 0x17] = count;
        TopologySelection topology = new(count, "count", TopologySelectionSource.Requested, "test");
        (FirmwareFamilyResolutionDefinition Family, FirmwareImageMap Map)[] maps =
        [
            .. products.DynamicSource.ReadMetadataFamilies().Require().Select(static item => item.Family)
                .Where(static family => (family.FamilyId == "nt51929-nt51932" && family.FamilyVersion == "1.2.2") ||
                    family.FamilyId is "nt51929-ctrlram-replace" or "nt51932-ctrlram-replace")
                .SelectMany(family => family.ImageMaps.Where(map => map.Applicability.TopologyRequirement.Matches(topology))
                    .Select(map => (Family: family, Map: map))),
        ];
        Assert.Equal(5, maps.Length);

        Assert.All(maps, pair =>
        {
            (FirmwareFamilyResolutionDefinition family, FirmwareImageMap map) = pair;
            FirmwareMetadataStructure backup = Assert.Single(family.GetStructuresForMap(map.MapId),
                static structure => structure.Locator is FirmwareMarkerRelativeLocator);
            Assert.All(map.Applicability.MemberIds, memberId =>
            {
                FirmwareMapResolutionInputs inputs = new(memberId, map.Applicability.ModeIds[0], 0x40000,
                    topology, [new FirmwareArtifactPayload(backup.ArtifactBindingId, image)]);
                FirmwareMetadataStructureResolution result = family.ResolveMetadataStructure(map.MapId, backup.StructureId, inputs);

                Assert.NotNull(result.Resolved);
                Assert.Equal(expectedMarker - 0xFFC, result.Resolved.LocatorOutcome.ResolvedRange.Range.Start);
                Assert.Equal(expectedMarker, Assert.IsType<FirmwareNvtEndFlag>(result.Resolved.LocatorOutcome.EndFlag).Position.Range.Start);
                Assert.False(result.Resolved.LocatorOutcome.UsesNvtEndFlagFallback);
            });
        });
    }
}
