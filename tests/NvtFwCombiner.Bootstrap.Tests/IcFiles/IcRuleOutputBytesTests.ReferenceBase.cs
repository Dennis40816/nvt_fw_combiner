// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes every bank choice behind the reference-base metadata rows through the existing real host.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    /// <summary>All complete IC bank outputs equal a fresh V2 execution with the same frozen recipe inputs.</summary>
    [Theory]
    [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseBankCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
    [Trait("Category", "Slow")]
    public async Task ReferenceBaseBankOutputsEqualV2Async(string file, string layoutId, string banks)
    {
        (IcPublishedRoute publication, _, IcRuleSelection selection) = Assert.Single(
            IcMetadataComparisonFixture.ReferenceBaseSelections(products.Catalog, file, layoutId),
            row => row.Selection.Facts["setting.banks"].Text == banks);
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
            row => row.RouteId == publication.RouteId);
        JsonElement recipe = Assert.Single(ReadJson("docs", "references", "g0-output-baseline", "recipes.json")
            .GetProperty("recipes").EnumerateArray(), row => Text(row, "routeId") == route.RouteId);
        JsonElement capture = Assert.Single(ReadJson("docs", "references", "g0-output-baseline", "baseline.json")
            .GetProperty("routes").EnumerateArray(), row => Text(row, "route_id") == route.RouteId);
        JsonObject selectedRecipe = Assert.IsType<JsonObject>(JsonNode.Parse(recipe.GetRawText()));
        selectedRecipe["bank"] = banks;
        using TempWorkspace workspace = TempWorkspace.Create("ic-reference-base-output");
        PreparedInputs inputs = await PrepareInputsAsync(route, recipe, capture, workspace);
        (PreparedProduct product, PreparedProduct ic) = await PrepareProductsAsync(route, JsonSerializer.SerializeToElement(selectedRecipe), inputs);
        IcRuleInventorySelection seed = new(file, selection.Binding.Id, layoutId, selection.Plan.Id, selection.Facts);
        IcCompiledRulePlan candidate = CompileCandidate(route, seed, product);

        byte[] expected = await ExecuteAsync(product, product.Composition.Plan);
        byte[] actual = await ExecuteAsync(ic, candidate.Plan);

        Assert.Null(product.Composition.V2Details.Provenance.IcIdentity);
        Assert.True(expected.AsSpan().SequenceEqual(actual),
            $"{route.RouteId} | {layoutId} | banks={banks} | {DescribeDifferences(expected, actual)}");
        output.WriteLine($"{route.RouteId} | {layoutId} | banks={banks} | length={actual.Length} | sha256={Hash(actual)} | V2-BYTES-EQUAL");
    }
}
