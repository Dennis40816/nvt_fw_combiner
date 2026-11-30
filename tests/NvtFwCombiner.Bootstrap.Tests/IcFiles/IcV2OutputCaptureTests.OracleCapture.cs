// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Captures V2 input preparation facts without storing firmware or temporary file paths.</summary>
internal sealed partial class IcV2OutputCaptureTests
{
    internal async Task<JsonElement[]> CaptureOraclePreparationsAsync()
    {
        JsonElement recipes = ReadJson("docs", "references", "g0-output-baseline", "recipes.json");
        JsonElement baseline = ReadJson("docs", "references", "g0-output-baseline", "baseline.json");
        Dictionary<string, JsonElement> declarations = Index(recipes.GetProperty("recipes"), "routeId");
        Dictionary<string, JsonElement> captures = Index(baseline.GetProperty("routes"), "route_id");
        List<JsonElement> rows = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes().OrderBy(static route => route.RouteId, StringComparer.Ordinal))
        {
            JsonElement recipe = declarations[route.RouteId];
            if (recipe.TryGetProperty("missingInputs", out _) || Text(recipe, "kind") == "private-native")
            {
                rows.Add(JsonSerializer.SerializeToElement(new { route.RouteId, Status = "InputsUnavailable" }));
                continue;
            }
            using TempWorkspace workspace = TempWorkspace.Create("ic-v2-oracle");
            PreparedInputs inputs = await PrepareInputsAsync(route, recipe, captures[route.RouteId], workspace);
            PreparedProduct product = await PrepareProductAsync(route, recipe, inputs);
            JsonElement[] selections = CapturePreparedSelections(route, product);
            rows.Add(JsonSerializer.SerializeToElement(new
            {
                route.RouteId,
                Status = "Captured",
                Expected = IcFrozenV2Oracle.Product(product.Composition),
                BaseBuild = _baseBuilds.TryGetValue(route.RouteId, out JsonElement preparedBase) ? preparedBase : (JsonElement?)null,
                product.Number,
                Topology = IcContractStructuralComparer.Freeze(product.Topology),
                product.Format,
                InputBindings = product.Paths.OrderBy(static pair => pair.Key, StringComparer.Ordinal).Select(pair => new
                {
                    AddressSpaceId = pair.Key,
                    InputName = Assert.Single(inputs.Paths, input => input.Value == pair.Value).Key,
                    Length = product.Bytes[pair.Key].LongLength,
                    Sha256 = IcRuleComparisonProducts.HashBytes(product.Bytes[pair.Key]),
                }).ToArray(),
                Selections = selections,
            }));
        }
        return [.. rows];
    }

    private JsonElement[] CapturePreparedSelections(IcRuleInventoryRoute route, PreparedProduct product)
    {
        List<JsonElement> selections = [];
        foreach (IcRuleInventorySelection seed in route.Selections.Where(seed => RecipeApplies(_products.Catalog, seed, product)))
        {
            (IcRuleSelection rule, object request) = PrepareCandidateRequest(route, seed, product);
            object preparation = request is IcBankReplaceCompileRequest bank ? new
            {
                bank.BaseRequest,
                bank.ReferenceBinding,
                bank.Topology,
                bank.Banks,
                ReferenceSha256 = IcRuleComparisonProducts.HashBytes(bank.Reference.Bytes),
            } : request;
            selections.Add(JsonSerializer.SerializeToElement(new
            {
                seed.Binding,
                seed.Layout,
                seed.Plan,
                Facts = IcContractStructuralComparer.Freeze(rule.Facts),
                Request = IcContractStructuralComparer.Freeze(preparation),
            }));
        }
        Assert.NotEmpty(selections);
        return [.. selections.OrderBy(static row => row.GetProperty("Binding").GetString(), StringComparer.Ordinal)];
    }

}
