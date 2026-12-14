// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Tests the exact denominator and negative controls of the approved read revision.</summary>
public sealed partial class FixedLayoutEndFlagMigrationTests
{
    /// <summary>Lists the five existing Standard maps, including the NT51917 shared map.</summary>
    public static TheoryData<string, string, long> StandardReadMaps()
    {
        return new()
        {
            { "NT51923", "nt51923-standard-merge-256k", 0x3C000 },
            { "NT51926", "nt51926-standard-merge-256k", 0x3C000 },
            { "NT51927", "nt51927-standard-merge-256k", 0x35000 },
            { "NT51928", "nt51928-standard-merge-256k", 0x35000 },
            { "NT51928", "nt51928-standard-merge-512k", 0x35000 },
        };
    }

    /// <summary>Standard uses only its existing TP range and rejects every unrelated read difference.</summary>
    [Theory]
    [MemberData(nameof(StandardReadMaps))]
    public void StandardReadRevisionRequiresTheExactExistingTpArea(string ic, string mapId, long end)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(mapId);
        FirmwareFamilyResolutionDefinition retained = BuiltInV2RegistrationRegistry.StandardMergeByIc[ic].GetFirmwareFamily();
        FirmwareFamilyResolutionDefinition current = Family(retained.FamilyId, retained.FamilyVersion);
        FirmwareNvtEndFlagResolution before = retained.ResolveNvtEndFlag(mapId);
        FirmwareNvtEndFlagResolution after = current.ResolveNvtEndFlag(mapId);
        FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(after.EndFlag);
        Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(end - 4, 4)), flag.Position);
        Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(0, end)), flag.TouchRange);
        Assert.Equal(retained.ImageMaps.First(map => map.MapId == mapId).Regions,
            current.ImageMaps.First(map => map.MapId == mapId).Regions);
        AssertExactReadRevision(mapId, before, after);
        FirmwareNvtEndFlag wrong = Assert.IsType<FirmwareNvtEndFlag>(FirmwareNvtEndFlag.FromStructures(
            current.GetStructuresForMap(mapId), touchRange: new FirmwareAddressedRange("flash", new ByteRange(1, end - 1))));
        Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId, before,
            FirmwareNvtEndFlagResolution.Declared(wrong), "Physical.NvtEndFlagResolution"));
    }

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
            AssertExactReadRevision(map.MapId, before, after);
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

    /// <summary>A moved Backup keeps its fallback evidence even when the locator repeats the approved map revision.</summary>
    [Fact]
    public void LocatorReadRevisionRequiresTheSameMapDeltaAndPreservesFallback()
    {
        const string mapId = "nt51926-ctrlram-fw200-full-flash-256k";
        const string structureId = "nt51926-fwconfig-backup-envelope";
        FirmwareFamilyResolutionDefinition retained = IcMetadataProjectionComparisonTests.LoadFamily(
            "nt51926-ctrlram-replace-candidate/families/nt51926-ctrlram-replace.json");
        FirmwareFamilyResolutionDefinition current = Family("nt51926-ctrlram-replace", "0.7.1");
        FirmwareNvtEndFlagResolution before = retained.ResolveNvtEndFlag(mapId);
        FirmwareNvtEndFlagResolution after = current.ResolveNvtEndFlag(mapId);
        FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(after.EndFlag);
        byte[] image = new byte[0x40000];
        NvtEndFlagTestData.WriteBackup(image, 0x39FFC);
        FirmwareMapResolutionInputs inputs = new("NT51926", ExperienceIds.CtrlRamReplace, image.Length, null,
            [new FirmwareArtifactPayload("reference-base", image)]);
        FirmwareResolvedMetadataStructure left = Assert.IsType<FirmwareResolvedMetadataStructure>(
            retained.ResolveMetadataStructure(mapId, structureId, inputs).Resolved);
        FirmwareResolvedMetadataStructure right = Assert.IsType<FirmwareResolvedMetadataStructure>(
            current.ResolveMetadataStructure(mapId, structureId, inputs).Resolved);

        const string path = "Physical.ResolvedMetadataStructures[0].LocatorOutcome";
        PlanDifference fallback = new(path + ".UsesNvtEndFlagFallback", bool.FalseString, bool.TrueString);
        Assert.Equal(fallback, Assert.Single(IcMetadataComparisonFixture.CompareResolvedMetadata(
            mapId, "Physical", before, after, [left], [right])));
        PlanDifference copy = new(path + ".EndFlag", string.Empty, flag.ToString());
        Assert.Contains(copy, IcMetadataComparisonFixture.CompareResolvedMetadata(
            mapId, "Physical", after, after, [left], [right]));
        Assert.Contains(copy, IcMetadataComparisonFixture.CompareResolvedMetadata(
            mapId, "Physical", FirmwareNvtEndFlagResolution.Unresolved, after, [left], [right]));
        Assert.Contains(copy, IcMetadataComparisonFixture.CompareResolvedMetadata(
            mapId, "Physical", FirmwareNvtEndFlagResolution.Declared(flag.WithoutTouchRange()), after, [left], [right]));
    }

    private static void AssertExactReadRevision(string mapId, FirmwareNvtEndFlagResolution before,
        FirmwareNvtEndFlagResolution after)
    {
        string[] paths = ["Physical.NvtEndFlagResolution", "ResolvedMap.NvtEndFlagResolution"];
        foreach (string path in paths)
        {
            Assert.Equal(before.UsesLegacyCompatibilityRead ? 2 : 1,
                IcContractStructuralComparer.AllDifferences(before, after, path).Count);
            Assert.Empty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId, before, after, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId + "-undeclared", before, after, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId, before, after, "Unapproved.EndFlag"));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId,
                before, FirmwareNvtEndFlagResolution.Unresolved, path));
            Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId,
                FirmwareNvtEndFlagResolution.Unresolved, after, path));
            if (!before.UsesLegacyCompatibilityRead)
            {
                Assert.NotEmpty(IcMetadataComparisonFixture.CompareEndFlagReadRevision(mapId,
                    FirmwareNvtEndFlagResolution.LegacyCompatibility, after, path));
            }
        }
    }
}
