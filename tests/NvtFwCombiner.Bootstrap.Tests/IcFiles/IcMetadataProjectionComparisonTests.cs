// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete metadata values against the independent product normalizer.</summary>
public sealed partial class IcMetadataProjectionComparisonTests(IcMetadataComparisonFixture fixture)
    : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>Discovers one explicit row per layout and product-family/map pair.</summary>
    public static TheoryData<string, string, string, string, int> LayoutCases()
    {
        TheoryData<string, string, string, string, int> rows = [];
        foreach ((string file, string layout, string family, string map, int pins) in IcMetadataComparisonInventory.Rows())
        {
            rows.Add(file, layout, family, map, pins);
        }

        return rows;
    }

    /// <summary>The comparison inventory covers every physical layout and excludes only declared logical output.</summary>
    [Fact]
    public void InventoryCoversEveryPhysicalLayoutAcrossAllIcFiles()
    {
        IcRuleCatalog catalog = fixture.Catalog;
        (string File, string Layout)[] declared = [.. catalog.Ics
            .Where(static pair => !pair.Value.IcIds.Any(IcsWithoutV2.Ids.Contains))
            .SelectMany(pair => pair.Value.Layouts.Keys
            .Where(static id => id != "logical-output").Select(id => (pair.Key, id)))];
        (string File, string Layout)[] paired = [.. IcMetadataComparisonInventory.Rows().Select(static row => (row.File, row.Layout)).Distinct()];

        Assert.Equal(106, declared.Length);
        Assert.Equal(declared.OrderBy(static row => row.File, StringComparer.Ordinal).ThenBy(static row => row.Layout, StringComparer.Ordinal),
            paired.OrderBy(static row => row.File, StringComparer.Ordinal).ThenBy(static row => row.Layout, StringComparer.Ordinal));
    }
}
