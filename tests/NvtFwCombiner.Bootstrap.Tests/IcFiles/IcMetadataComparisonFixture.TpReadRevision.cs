// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Declares exact additive TP read revisions without changing execution comparisons.</summary>
public sealed partial class IcMetadataComparisonFixture
{
    private static readonly Dictionary<string, (FirmwareNvtEndFlag Flag, bool RetainedCompatibility)> TpReadRevisions = CreateTpReadRevisions();

    // Owner answers of 2026-12-05: only additive read authority. Retained maps supply
    // the exact denominator; neither candidate results nor observed outputs define it.
    private static Dictionary<string, (FirmwareNvtEndFlag Flag, bool RetainedCompatibility)> CreateTpReadRevisions()
    {
        Dictionary<string, (FirmwareNvtEndFlag Flag, bool RetainedCompatibility)> revisions = new(StringComparer.Ordinal);
        foreach ((string familyId, string version, long start, long end, int maps) in
            FixedLayoutEndFlagMigrationTests.TpReadFamilies().Select(static row => row.Data))
        {
            FirmwareFamilyResolutionDefinition retained = IcMetadataProjectionComparisonTests.LoadFamily(
                $"{familyId}-candidate/families/{familyId}.json");
            Assert.Equal(version, retained.FamilyVersion);
            Assert.Equal(maps, retained.ImageMaps.Count);
            foreach (FirmwareImageMap map in retained.ImageMaps)
            {
                FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(FirmwareNvtEndFlag.FromStructures(
                    retained.MetadataSets.SelectMany(static set => set.Structures)
                        .Select(structure => ApplyFixedEndFlagAmendment(map, structure)),
                    touchRange: new FirmwareAddressedRange("flash", new ByteRange(start, end - start))));
                revisions.Add(map.MapId, (flag, retained.ResolveNvtEndFlag(map.MapId).UsesLegacyCompatibilityRead));
            }
        }
        Assert.Equal(29, revisions.Count);
        // The owner confirmed that the same read policy applies to every IC. These Standard
        // maps already declare their complete TP code ranges; no new range is authorized here.
        foreach ((string ic, string mapId, long end) in
            FixedLayoutEndFlagMigrationTests.StandardReadMaps().Select(static row => row.Data))
        {
            FirmwareFamilyResolutionDefinition retained = BuiltInV2RegistrationRegistry.StandardMergeByIc[ic].GetFirmwareFamily();
            FirmwareImageMap map = retained.ImageMaps.First(candidate => candidate.MapId == mapId);
            FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(FirmwareNvtEndFlag.FromStructures(
                retained.GetStructuresForMap(mapId).Select(structure => ApplyFixedEndFlagAmendment(map, structure)), map));
            Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(0, end)), flag.TouchRange);
            Assert.True(retained.ResolveNvtEndFlag(mapId).UsesLegacyCompatibilityRead);
            revisions.Add(mapId, (flag, true));
        }
        Assert.Equal(34, revisions.Count);
        return revisions;
    }

    internal static List<PlanDifference> CompareEndFlagReadRevision(string mapId,
        FirmwareNvtEndFlagResolution expected, FirmwareNvtEndFlagResolution actual, string path)
    {
        List<PlanDifference> differences = IcContractStructuralComparer.AllDifferences(expected, actual, path);
        if (path is not ("Physical.NvtEndFlagResolution" or "ResolvedMap.NvtEndFlagResolution") ||
            !TpReadRevisions.TryGetValue(mapId, out (FirmwareNvtEndFlag Flag, bool RetainedCompatibility) revision) ||
            !expected.Succeeded || !actual.Succeeded || actual.EndFlag != revision.Flag)
        {
            return differences;
        }
        // B preserves the switch-head V2 read. The existing fixed-locator amendment and the owner's
        // exact TP areas declare the IC read facts; refusals, bytes and write contracts are compared elsewhere.
        PlanDifference[] declared = expected.UsesLegacyCompatibilityRead && revision.RetainedCompatibility
            ? [new(path + ".EndFlag", string.Empty, revision.Flag.ToString()),
                new(path + ".UsesLegacyCompatibilityRead", bool.TrueString, bool.FalseString)]
            : expected.EndFlag is { TouchRange: null } before && before.Position == revision.Flag.Position
                ? [new(path + ".EndFlag.TouchRange", string.Empty, revision.Flag.TouchRange!.ToString())]
                : [];
        if (declared.Length == 0 || !differences.SequenceEqual(declared))
        {
            return differences;
        }
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Declared TP read revision | {mapId} | {string.Join("; ", declared.Select(static delta => delta.ToString()))} | expected count={declared.Length}");
        return [];
    }
}
