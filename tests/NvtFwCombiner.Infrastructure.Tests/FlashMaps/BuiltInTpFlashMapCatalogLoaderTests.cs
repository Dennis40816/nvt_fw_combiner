using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.FlashMaps;

/// <summary>Tests TP/full-Flash shape facts for the built-in TP flash map.</summary>
public sealed class BuiltInTpFlashMapCatalogLoaderTests
{
    /// <summary>The shipped catalog lists each selectable IC once.</summary>
    [Fact]
    public void LoadReadsEveryBuiltInProfile()
    {
        Assert.Equal(11, BuiltInTpFlashMapCatalog.IcIds.Count);
        Assert.Equal(BuiltInTpFlashMapCatalog.IcIds.Count, BuiltInTpFlashMapCatalog.IcIds.Distinct().Count());
    }

    /// <summary>Declared TP prefixes and full-Flash containers remain separate config facts.</summary>
    [Theory]
    [InlineData("NT51917", 0x35000, 0x40000)]
    [InlineData("NT51919", 0x40000, 0x40000)]
    [InlineData("NT51923", 0x3C000, 0x40000)]
    [InlineData("NT51926", 0x3C000, 0x40000)]
    [InlineData("NT51927", 0x35000, 0x40000)]
    [InlineData("NT51928", 0x35000, 0x80000)]
    [InlineData("NT51929", 0x40000, 0x40000)]
    [InlineData("NT51932", 0x40000, 0x40000)]
    [InlineData("NT51950", 0x37000, 0x40000)]
    [InlineData("NT51951", 0x37000, 0x80000)]
    public void ProfilesDeclareTpAndFullFlashShapes(string icId, long tpPrefix, long evidencedFlashCapacity)
    {
        Assert.True(BuiltInTpFlashMapCatalog.TrySelect(icId, "1.0.0", out Application.FlashMaps.TpFlashMapProfile? profile, out _));
        Assert.Equal(tpPrefix, profile!.TpPrefixLength);
        Assert.Contains(evidencedFlashCapacity, profile.FullFlashCapacities);
        Assert.False(string.IsNullOrWhiteSpace(profile.BaseShapeEvidence));
    }

    /// <summary>Every public direct Standard Merge fixture shape must be declared by config.</summary>
    [Fact]
    public void DirectGoldenFixtureShapesMatchConfig()
    {
        using JsonDocument manifest = CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge");

        foreach (JsonElement fixtureCase in manifest.RootElement.GetProperty("cases").EnumerateArray())
        {
            string icId = $"NT{fixtureCase.GetProperty("ic").GetString()}";
            if (!BuiltInTpFlashMapCatalog.TryFind(icId, out Application.FlashMaps.TpFlashMapProfile? profile))
            {
                // Retired fixtures remain immutable historical evidence, not production map admission.
                continue;
            }

            long tpLength = fixtureCase.GetProperty("inputs").GetProperty("tp-input").GetProperty("size").GetInt64();
            long flashLength = fixtureCase.GetProperty("expectedOutput").GetProperty("size").GetInt64();

            Assert.Equal(tpLength, profile!.TpPrefixLength);
            Assert.Contains(flashLength, profile.FullFlashCapacities);
        }
    }
}
