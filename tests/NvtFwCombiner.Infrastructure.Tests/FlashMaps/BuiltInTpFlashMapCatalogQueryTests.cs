using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;

namespace NvtFwCombiner.Infrastructure.Tests.FlashMaps;

/// <summary>Tests versionless query safety and unchanged shipped-catalog behavior.</summary>
public sealed class BuiltInTpFlashMapCatalogQueryTests
{
    /// <summary>An exact synthetic plan still cannot choose a map without its Common FW version.</summary>
    [Fact]
    public void PlanAdjustedQueriesRejectMultipleEntries()
    {
        IReadOnlyList<TpFlashMapProfile> profiles = TpFlashMapCatalogTestData.Load(
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "1.0.0"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "2.0.0"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-B"));
        var catalog = new BuiltInTpFlashMapCatalog.Catalog(profiles);
        var command = new LegacyCombinerPostbuildCommand(
            "test-command", LegacyCombinerCommandFamily.CrcOnlyMode, "synthetic-mode", "synthetic-crc", []);
        var postbuildProfile = new LegacyCombinerPostbuildProfile(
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
        IReadOnlyList<TpFlashMapProfile> profiles = TpFlashMapCatalogTestData.Load(
            TpFlashMapCatalogTestData.Profile("TEST-IC-B"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "2.0.0"),
            TpFlashMapCatalogTestData.Profile("TEST-IC-A", "1.0.0"));
        var catalog = new BuiltInTpFlashMapCatalog.Catalog(profiles);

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
    public void ShippedCatalogRetainsPinnedHashAndSingleEntrySelection()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,
            "profiles/built-in/ctrlram-postbuild-v2/flash-map.json".Replace('/', Path.DirectorySeparatorChar)));
        BuiltInTpFlashMapCatalog.LoadedCatalog loaded = BuiltInTpFlashMapCatalog.LoadCatalog(bytes,
            "510699e6bff5c0acfa4e95c5532c705803774f2e744a12c7f8c5948662d98b02");
        IReadOnlyList<TpFlashMapProfile> profiles = loaded.Profiles;

        Assert.Equal(BuiltInTpFlashMapCatalog.IcIds,
            profiles.Select(profile => profile.IcId).Concat(loaded.PendingMaps.Select(map => map.IcId))
                .Distinct().Order(StringComparer.Ordinal));
        Assert.All(profiles.Where(profile => profile.IcId != "NT51925").GroupBy(profile => profile.IcId),
            group => Assert.Single(group));
        Assert.Equal(["1.0.0", "2.0.0"], profiles.Where(profile => profile.IcId == "NT51925")
            .Select(profile => profile.EffectiveCommonFwVersion.ToString()));
        Assert.Empty(loaded.PendingMaps);
        foreach (string icId in BuiltInTpFlashMapCatalog.IcIds.Where(static id => id != "NT51925"))
        {
            Assert.True(BuiltInTpFlashMapCatalog.TryFind(icId, out TpFlashMapProfile? found));
            Assert.Equal(LegacyCombinerCommonFwVersion.MinimumSupported, found!.EffectiveCommonFwVersion);
            Assert.True(BuiltInTpFlashMapCatalog.TrySelect(icId, null, out TpFlashMapProfile? selected, out string? issue));
            Assert.Null(issue);
            Assert.Same(found, selected);
        }
    }
}
