// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares each available complete output with persisted V2 evidence.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    /// <summary>Current V2 output cannot redefine its own expected hash.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public async Task V2OutputsMatchFrozenOracleAsync()
    {
        await AssertFrozenOutputsAsync(useIcFiles: false);
    }

    /// <summary>IC-file output must match the frozen hash without a product-equality fallback.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public async Task IcFileOutputsMatchFrozenOracleAsync()
    {
        await AssertFrozenOutputsAsync(useIcFiles: true);
    }

    private async Task AssertFrozenOutputsAsync(bool useIcFiles)
    {
        ImmutableArray<IcFrozenGroup> frozen = IcFrozenOracle.Read();
        ImmutableDictionary<string, IcFrozenOutput> actual = await CaptureFrozenOutputsAsync(useIcFiles);
        foreach (IcFrozenRoute route in frozen.SelectMany(static group => group.Routes))
        {
            output.WriteLine(route.RouteId);
            IcFrozenOracle.AssertSame(route.Output, actual[route.RouteId]);
        }
    }

    internal async Task<ImmutableDictionary<string, IcFrozenOutput>> CaptureFrozenOutputsAsync(bool useIcFiles)
    {
        Dictionary<string, JsonElement> recipes = Index(ReadJson("docs", "references", "g0-output-baseline", "recipes.json")
            .GetProperty("recipes"), "routeId");
        Dictionary<string, JsonElement> captures = Index(ReadJson("docs", "references", "g0-output-baseline", "baseline.json")
            .GetProperty("routes"), "route_id");
        ImmutableArray<IcRuleInventoryRoute> inventory = IcRuleRouteComparisonFixture.LoadRoutes();
        string[] ids = [.. inventory.Select(static route => route.RouteId).Order(StringComparer.Ordinal)];
        Assert.Equal(ids, products.Policy.Routes.Select(static route => route.Identity.RouteId).Order(StringComparer.Ordinal));
        Assert.Equal(ids, recipes.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(ids, captures.Keys.Order(StringComparer.Ordinal));
        ImmutableDictionary<string, IcFrozenOutput>.Builder results =
            ImmutableDictionary.CreateBuilder<string, IcFrozenOutput>(StringComparer.Ordinal);
        foreach (IcRuleInventoryRoute route in inventory.OrderBy(static route => route.RouteId, StringComparer.Ordinal))
        {
            output.WriteLine("frozen output | " + route.RouteId);
            using TempWorkspace workspace = TempWorkspace.Create();
            try
            {
                PreparedInputs inputs = await PrepareInputsAsync(route, recipes[route.RouteId], captures[route.RouteId], workspace);
                PreparedProduct product = await PrepareProductAsync(route, recipes[route.RouteId], inputs);
                Assert.DoesNotContain(new NotRunPin(route.RouteId, NotRunReason.InputsUnavailable), NotRunPins);
                IcFrozenOutput measured = useIcFiles
                    ? await CaptureIcOutputAsync(route, product) : DescribeFrozenOutput(product, await ExecuteAsync(product, product.Composition.Plan));
                results.Add(route.RouteId, measured);
            }
            catch (OutputBytesUnavailableException error) when (error.Reason == NotRunReason.InputsUnavailable)
            {
                // Only the already reviewed unavailable-input disposition is admissible.
                // Compilation, execution and processor failures always fail the capture.
                Assert.Contains(new NotRunPin(route.RouteId, error.Reason), NotRunPins);
                results.Add(route.RouteId, new IcFrozenOutput(true, []));
            }
        }
        return results.ToImmutable();
    }

    private async Task<IcFrozenOutput> CaptureIcOutputAsync(IcRuleInventoryRoute route, PreparedProduct product)
    {
        List<IcFrozenOutput> measured = [];
        foreach (IcRuleInventorySelection seed in route.Selections.Where(seed => RecipeApplies(products.Catalog, seed, product)))
        {
            IcCompiledRulePlan candidate = CompileCandidate(route, seed, product);
            measured.Add(DescribeFrozenOutput(product, await ExecuteAsync(product, candidate.Plan)));
        }
        Assert.NotEmpty(measured);
        Assert.All(measured, item => IcFrozenOracle.AssertSame(measured[0], item));
        return measured[0];
    }

    private static IcFrozenOutput DescribeFrozenOutput(PreparedProduct product, byte[] bytes)
    {
        // Persist binding identities, sizes and hashes only, never paths or input names.
        string inputDigest = IcFrozenOracle.Digest(product.Bytes.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .Select(static pair => new { Binding = pair.Key, Length = pair.Value.LongLength, Sha256 = Hash(pair.Value) }));
        return new IcFrozenOutput(false,
            [new IcFrozenOutputCase("approved-baseline-recipe", inputDigest, bytes.LongLength, Hash(bytes))]);
    }
}
