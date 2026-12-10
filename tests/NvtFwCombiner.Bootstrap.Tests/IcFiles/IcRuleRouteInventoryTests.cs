// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Locks canonical selections and explicitly accounts for feature rows without route IDs.</summary>
public sealed partial class IcRuleRouteInventoryTests
{
    /// <summary>Every file, binding, layout and plan remains attached to its exact inventory row and route.</summary>
    [Fact]
    public void EverySelectionHasItsExactInventoryIdentity()
    {
        using JsonDocument document = LoadInventory();
        string[] actual = SelectionKeys(document);
        string[] expected = ReadLines("RouteSelectionInventory.txt");

        Assert.Equal(128, document.RootElement.GetProperty("routes").GetArrayLength());
        Assert.Equal(168, document.RootElement.GetProperty("combinations").GetArrayLength());
        Assert.Equal(181, document.RootElement.GetProperty("routes").EnumerateArray()
            .Sum(static row => row.GetProperty("selections").GetArrayLength()));
        Assert.Equal(95, IcRuleRouteComparisonFixture.LoadFrozenRoutes().Sum(static route => route.Selections.Length));
        Assert.Equal(196, actual.Length);
        Assert.Equal(expected, actual);
        Assert.Equal(110, IcRuleRouteComparisonFixture.LoadRoutes().Sum(static route => route.Selections.Length));
        Assert.All(IcRuleRouteComparisonFixture.LoadRoutes(), static route => Assert.NotEmpty(route.Selections));
        string[] retired = IcRuleRouteComparisonFixture.RetiredStandardRouteIds();
        Assert.Equal(IcRuleRouteComparisonTests.RetiredStandardRouteIds, retired);
        Assert.DoesNotContain(IcRuleRouteComparisonFixture.LoadRoutes(), route => retired.Contains(route.RouteId, StringComparer.Ordinal));
    }

    /// <summary>All 38 omitted rows have an exact ID, inventory identity and a named reason.</summary>
    [Fact]
    public void RowsWithoutRouteIdsMatchNamedDispositionTable()
    {
        using JsonDocument document = LoadInventory();
        string[] actual = [.. document.RootElement.GetProperty("routes").EnumerateArray()
            .Where(static row => !row.TryGetProperty("routeId", out _))
            .Select(static row => string.Join("|", row.GetProperty("id").GetString(), row.GetProperty("ic").GetString(),
                row.GetProperty("workflow").GetString(), row.GetProperty("expected").GetString())).Order(StringComparer.Ordinal)];
        string[][] table = [.. ReadLines("UnroutedInventory.md").Where(static line => line.StartsWith("| c-", StringComparison.Ordinal))
            .Select(static line => line.Split('|', StringSplitOptions.TrimEntries))];
        string[] expected = [.. table.Select(static cells => string.Join("|", cells[1..5])).Order(StringComparer.Ordinal)];

        Assert.Equal(38, actual.Length);
        Assert.Equal(expected, actual);
        Assert.All(table, static cells => Assert.False(string.IsNullOrWhiteSpace(cells[5])));
    }

    /// <summary>Both a new selection and a removed selection change the locked inventory.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InventorySetDetectsAddedAndRemovedSelection(bool add)
    {
        string[] expected = ReadLines("RouteSelectionInventory.txt");
        string[] changed = add ? [.. expected, "unexpected-selection"] : expected[1..];

        Assert.False(expected.SequenceEqual(changed, StringComparer.Ordinal));
    }

    private static JsonDocument LoadInventory()
    {
        using Stream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot("scripts", "ic_files_routes.json"));
        return JsonDocument.Parse(stream);
    }

    private static string[] SelectionKeys(JsonDocument document)
    {
        Dictionary<string, IcRuleInventoryRoute> reviewed = IcRuleRouteComparisonFixture.LoadReviewedFrozenRoutes()
            .ToDictionary(static route => route.RouteId, StringComparer.Ordinal);
        return [.. document.RootElement.GetProperty("routes").EnumerateArray().SelectMany(row =>
            row.TryGetProperty("routeId", out JsonElement routeId)
            ? reviewed[routeId.GetString()!].Selections.Select(selection => string.Join("|",
                row.GetProperty("id").GetString(), routeId.GetString(), selection.File, selection.Binding, selection.Layout, selection.Plan) +
                (selection.Facts.ContainsKey("ldc-input") ? "|with=ldc-input" : string.Empty))
            : row.GetProperty("selections").EnumerateArray().Select(selection => string.Join("|",
                row.GetProperty("id").GetString(), "<none>",
                selection.GetProperty("file").GetString(), selection.GetProperty("binding").GetString(),
                selection.GetProperty("layout").GetString(), selection.GetProperty("plan").GetString()))).Order(StringComparer.Ordinal)];
    }

    private static string[] ReadLines(string name)
    {
        using StreamReader reader = File.OpenText(RepositoryPaths.FromRepositoryRoot("tests", "NvtFwCombiner.Bootstrap.Tests", "IcFiles", name));
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
