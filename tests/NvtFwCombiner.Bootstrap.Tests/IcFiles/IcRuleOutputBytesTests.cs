// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete IC outputs against g.0 using frozen V2 input preparation facts.</summary>
public partial class IcRuleOutputBytesTests(ITestOutputHelper output) : IcRuleOutputFixture
{
    private readonly Lazy<IcRuleCatalog> _catalog = new(IcRuleRouteComparisonFixture.LoadCatalog);
    private readonly Lazy<JsonElement> _oracle = new(IcFrozenV2Oracle.Read);

    /// <summary>82 captured routes compare complete output size and hash; the other 12 remain InputsUnavailable.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public async Task EveryRouteOutputMatchesG0OrProductAsync()
    {
        JsonElement oracle = _oracle.Value;
        Dictionary<string, JsonElement> preparations = Index(oracle.GetProperty("OutputPreparation"), "RouteId");
        Dictionary<string, JsonElement> captures = Index(ReadJson("docs", "references", "g0-output-baseline", "baseline.json").GetProperty("routes"), "route_id");
        Dictionary<string, JsonElement> recipes = Index(ReadJson("docs", "references", "g0-output-baseline", "recipes.json").GetProperty("recipes"), "routeId");
        IcRuleInventoryRoute[] routes = [.. IcRuleRouteComparisonFixture.LoadRoutes().OrderBy(static route => route.RouteId, StringComparer.Ordinal)];
        Assert.Equal(routes.Select(static route => route.RouteId), preparations.Keys.Order(StringComparer.Ordinal));
        int measured = 0;
        List<string> unavailable = [];
        foreach (IcRuleInventoryRoute route in routes)
        {
            JsonElement preparation = preparations[route.RouteId];
            JsonElement capture = captures[route.RouteId];
            if (Text(preparation, "Status") == "InputsUnavailable")
            {
                Assert.NotEqual("ok", Text(capture, "status"));
                Assert.True(recipes[route.RouteId].TryGetProperty("missingInputs", out _) || Text(recipes[route.RouteId], "kind") == "private-native");
                unavailable.Add(route.RouteId);
                output.WriteLine(route.RouteId + " | NOT-RUN | InputsUnavailable");
                continue;
            }
            Assert.Equal("Captured", Text(preparation, "Status"));
            Assert.Equal("ok", Text(capture, "status"));
            using TempWorkspace workspace = TempWorkspace.Create("ic-output-bytes");
            PreparedInputs inputs = await PrepareInputsAsync(route, recipes[route.RouteId], capture, workspace);
            Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
            foreach (JsonElement binding in preparation.GetProperty("InputBindings").EnumerateArray())
            {
                byte[] payload = inputs.Bytes[Text(binding, "InputName")];
                Assert.Equal(binding.GetProperty("Length").GetInt64(), payload.LongLength);
                Assert.Equal(Text(binding, "Sha256"), IcFrozenV2Oracle.HashBytes(payload));
                bytes.Add(Text(binding, "AddressSpaceId"), payload);
            }
            byte[] actual = await ExecuteFrozenPreparationAsync(route.IcId, preparation, bytes);
            JsonElement expected = Assert.Single(capture.GetProperty("outputs").EnumerateArray());
            Assert.True(MatchesCapture(expected, actual), route.RouteId + ": complete g.0 output size/SHA-256 differs.");
            measured++;
            output.WriteLine(route.RouteId + " | BYTES-EQUAL | " + Hash(actual));
        }
        Assert.Equal(82, measured);
        Assert.Equal(12, unavailable.Count);
        Assert.Equal(NotRunPins.Select(static pin => pin.RouteId).Order(StringComparer.Ordinal), unavailable);
        Assert.Equal(captures.Where(static pair => pair.Value.GetProperty("status").GetString() != "ok")
            .Select(static pair => pair.Key).Order(StringComparer.Ordinal), unavailable);
    }

    /// <summary>Builds a declared intermediate through the same engine using frozen preparation facts.</summary>
    private protected override async Task<byte[]> BuildReferenceAsync(IcRuleInventoryRoute route, JsonElement recipe,
        Dictionary<string, string> paths, JsonElement baseBuild)
    {
        _ = recipe;
        _ = baseBuild;
        JsonElement row = Assert.Single(_oracle.Value.GetProperty("OutputPreparation").EnumerateArray(),
            row => Text(row, "RouteId") == route.RouteId);
        JsonElement preparation = row.GetProperty("BaseBuild");
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
        foreach (JsonElement binding in preparation.GetProperty("InputBindings").EnumerateArray())
        {
            byte[] payload = ReadFile(paths[Text(binding, "SlotId")]);
            Assert.Equal(binding.GetProperty("Length").GetInt64(), payload.LongLength);
            Assert.Equal(Text(binding, "Sha256"), IcFrozenV2Oracle.HashBytes(payload));
            bytes.Add(Text(binding, "AddressSpaceId"), payload);
        }
        return await ExecuteFrozenPreparationAsync(route.IcId, preparation, bytes);
    }

    private async Task<byte[]> ExecuteFrozenPreparationAsync(string icId, JsonElement preparation, Dictionary<string, byte[]> bytes)
    {
        IcRuleCatalog catalog = _catalog.Value;
        byte[]? first = null;
        foreach (JsonElement selection in preparation.GetProperty("Selections").EnumerateArray())
        {
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog,
                icId, Text(selection, "Binding"), IcFrozenV2RequestReader.Facts(selection.GetProperty("Facts")))).Value;
            JsonElement request = selection.GetProperty("Request");
            byte[]? reference = request.TryGetProperty("ReferenceBinding", out JsonElement binding)
                ? bytes[Text(binding, "BindingId")] : null;
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcFrozenV2RequestReader.Compile(catalog, rule, request, reference)).Value;
            Dictionary<string, byte[]> executionInputs = new(bytes, StringComparer.Ordinal);
            foreach (NvtFwCombiner.Domain.Firmware.FirmwareArtifactPayload captured in compiled.CapturedReferences)
            {
                if (executionInputs.TryGetValue(captured.ArtifactId, out byte[]? existing))
                {
                    Assert.True(existing.AsSpan().SequenceEqual(captured.Bytes), "Captured reference conflicts with a frozen input binding.");
                }
                else
                {
                    executionInputs.Add(captured.ArtifactId, captured.Bytes.ToArray());
                }
            }
            JsonElement metadata = rule.Facts.TryGetValue("ic-count", out IcFactValue? count)
                ? JsonSerializer.SerializeToElement(new { icCount = checked((int)IcRuleSelector.ParseInteger(count)) })
                : JsonSerializer.SerializeToElement(new { });
            CompositionExecutionResult result = await IcRuleGoldenExecutionTests.ExecutePlanAsync(compiled.Plan, executionInputs, metadata, "ic-output-bytes");
            Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
            byte[] actual = result.OutputBytes.ToArray();
            Assert.True(first is null || first.AsSpan().SequenceEqual(actual), "Recipe selections produce different complete outputs.");
            first = actual;
        }
        return first ?? throw new InvalidDataException("Frozen output recipe has no selections.");
    }

}
