// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Tests the exact denominator and negative controls of the approved read revision.</summary>
public sealed partial class FixedLayoutEndFlagMigrationTests
{
    /// <summary>The retained source and the IC declaration differ only by the exact admitted read facts.</summary>
    [Theory]
    [MemberData(nameof(TpReadFamilies))]
    public void RetainedReadRevisionRequiresTheExactOriginalResolution(
        string familyId, string version, long start, long end, int maps)
    {
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(version);
        _ = start;
        _ = end;
        FirmwareFamilyResolutionDefinition retained = IcMetadataProjectionComparisonTests.LoadFamily(
            $"{familyId}-candidate/families/{familyId}.json");
        FirmwareFamilyResolutionDefinition current = Family(familyId, version);
        Assert.Equal(maps, retained.ImageMaps.Count);
        foreach (FirmwareImageMap map in retained.ImageMaps)
        {
            FirmwareNvtEndFlagResolution before = retained.ResolveNvtEndFlag(map.MapId);
            FirmwareNvtEndFlagResolution after = current.ResolveNvtEndFlag(map.MapId);
            const string path = "ResolvedMap.NvtEndFlagResolution";
            Assert.Equal(before.UsesLegacyCompatibilityRead ? 2 : 1,
                IcContractStructuralComparer.AllDifferences(before, after, path).Count);
            Assert.Empty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId, before, after, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId + "-undeclared", before, after, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId, before, after, "Unapproved.EndFlag"));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId,
                before, FirmwareNvtEndFlagResolution.Unresolved, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId,
                FirmwareNvtEndFlagResolution.Unresolved, after, path));
            if (!before.UsesLegacyCompatibilityRead)
            {
                Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId,
                    FirmwareNvtEndFlagResolution.LegacyCompatibility, after, path));
            }
        }
    }

    /// <summary>Every declared map permits one read delta and retains changed positions, refusals and foreign maps.</summary>
    [Theory]
    [MemberData(nameof(TpReadFamilies))]
    public void TpReadRevisionRequiresOneExactDelta(string familyId, string version, long start, long end, int maps)
    {
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(version);
        FirmwareFamilyResolutionDefinition family = Family(familyId, version);
        Assert.Equal(maps, family.ImageMaps.Count);
        foreach (FirmwareImageMap map in family.ImageMaps)
        {
            FirmwareNvtEndFlagResolution actual = family.ResolveNvtEndFlag(map.MapId);
            FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(actual.EndFlag);
            FirmwareNvtEndFlagResolution retained = FirmwareNvtEndFlagResolution.Declared(flag.WithoutTouchRange());
            const string path = "Physical.NvtEndFlagResolution";
            PlanDifference delta = Assert.Single(IcContractStructuralComparer.AllDifferences(retained, actual, path));
            Assert.Equal(new PlanDifference(path + ".EndFlag.TouchRange", string.Empty,
                new FirmwareAddressedRange("flash", new ByteRange(start, end - start)).ToString()), delta);
            Assert.Empty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId, retained, actual, path));
            Assert.Equal<PlanDifference>([delta], IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId + "-undeclared", retained, actual, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId,
                FirmwareNvtEndFlagResolution.Unresolved, actual, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId,
                retained, FirmwareNvtEndFlagResolution.Unresolved, path));
            FirmwareAddressedRange wrongArea = new("flash", new ByteRange(start + 1, end - start - 1));
            FirmwareNvtEndFlag wrong = Assert.IsType<FirmwareNvtEndFlag>(FirmwareNvtEndFlag.FromStructures(
                family.GetStructuresForMap(map.MapId), touchRange: wrongArea));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(map.MapId, retained,
                FirmwareNvtEndFlagResolution.Declared(wrong), path));
        }
    }
}
