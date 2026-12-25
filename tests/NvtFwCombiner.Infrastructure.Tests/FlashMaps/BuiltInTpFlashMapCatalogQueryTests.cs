using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Tests.FlashMaps;

/// <summary>Tests versionless query safety and unchanged shipped-catalog behavior.</summary>
public sealed class BuiltInTpFlashMapCatalogQueryTests
{
    /// <summary>An exact synthetic plan still cannot choose a map without its Common FW version.</summary>
    [Fact]
    public void PlanAdjustedQueriesRejectMultipleEntries()
    {
        IReadOnlyList<TpFlashMapProfile> profiles = [
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "1.0.0"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "2.0.0"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-B")];
        BuiltInTpFlashMapCatalog.Catalog catalog = new(profiles);
        LegacyCombinerPostbuildCommand command = new(
            "test-command", LegacyCombinerCommandFamily.CrcOnlyMode, "synthetic-mode", "synthetic-crc", []);
        LegacyCombinerPostbuildProfile postbuildProfile = new(
            "synthetic-processor", "TEST-IC-A", "synthetic-tool", "synthetic-image",
            [command], [command], "synthetic");
        LegacyCombinerPostbuildCommandPlan plan = postbuildProfile.ResolvePlan(icNumberSelection: null);

        Assert.False(catalog.TryFind("TEST-IC-A", out TpFlashMapProfile? multiple));
        Assert.False(catalog.TryFind("TEST-IC-MISSING", out TpFlashMapProfile? missing));
        Assert.Empty(BuiltInTpFlashMapCatalog.GetRegionsOf(multiple, null, postbuildProfile));
        Assert.Empty(BuiltInTpFlashMapCatalog.GetRegionsOf(missing, null, postbuildProfile));
        Assert.True(catalog.TryFind("TEST-IC-B", out TpFlashMapProfile? sole));
        Assert.Equal(profiles[2].Regions, BuiltInTpFlashMapCatalog.GetRegionsForPlan(sole, plan));
        _ = Assert.Throws<ArgumentNullException>(() => BuiltInTpFlashMapCatalog.GetRegionsForPlan(sole, null!));
    }

    /// <summary>Versionless lookup and region queries never select one of several maps, while ids remain unique.</summary>
    [Fact]
    public void VersionlessQueriesRejectMultipleEntriesAndListEachIcOnce()
    {
        IReadOnlyList<TpFlashMapProfile> profiles = [
            TpFlashMapCatalogTestData.Profile("TEST-IC-B"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "2.0.0"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "1.0.0")];
        BuiltInTpFlashMapCatalog.Catalog catalog = new(profiles);

        Assert.Collection(catalog.IcIds,
            icId => Assert.Equal("TEST-IC-A", icId),
            icId => Assert.Equal("TEST-IC-B", icId));
        Assert.False(catalog.TryFind("TEST-IC-A", out TpFlashMapProfile? multiple));
        Assert.Null(multiple);
        Assert.Empty(BuiltInTpFlashMapCatalog.GetRegionsOf(multiple, null, null));
        Assert.Empty(BuiltInTpFlashMapCatalog.GetRegionsOf(multiple, null, null, TpFlashMapRegionKind.Other));
        Assert.False(catalog.TryFind("TEST-IC-MISSING", out TpFlashMapProfile? missing));
        Assert.Null(missing);
        Assert.Empty(BuiltInTpFlashMapCatalog.GetRegionsOf(missing, null, null));
        Assert.True(catalog.TryFind("TEST-IC-B", out TpFlashMapProfile? sole));
        Assert.Same(profiles[0], sole);
        Assert.Equal(sole.Regions, BuiltInTpFlashMapCatalog.GetRegionsOf(sole, null, null));
    }

    /// <summary>NT51925 has two versioned maps; all other shipped ICs retain their sole maps.</summary>
    [Fact]
    public void ShippedCatalogRetainsVersionedAndSingleEntrySelection()
    {
        Assert.False(BuiltInTpFlashMapCatalog.TryFind("NT51925", out _));
        string[] versions = ["1.0.0", "2.0.0"];
        foreach (string version in versions)
        {
            Assert.True(BuiltInTpFlashMapCatalog.TrySelect("NT51925", version, out TpFlashMapProfile? map, out _));
            Assert.Equal(version, map!.EffectiveCommonFwVersion.ToString());
        }
        foreach (string icId in BuiltInTpFlashMapCatalog.IcIds.Where(static id => id != "NT51925"))
        {
            Assert.True(BuiltInTpFlashMapCatalog.TryFind(icId, out TpFlashMapProfile? found));
            Assert.Equal(CommonFirmwareVersion.MinimumSupported, found!.EffectiveCommonFwVersion);
            Assert.True(BuiltInTpFlashMapCatalog.TrySelect(icId, null, out TpFlashMapProfile? selected, out string? issue));
            Assert.Null(issue);
            Assert.Same(found, selected);
        }
    }
}
