// Copyright (c) 2026. All rights reserved.

using System.Text.Json;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the frozen V2 evidence against the live legacy owner before deletion.</summary>
public sealed class IcFrozenV2OracleTests(ITestOutputHelper output, IcRuleComparisonProducts products)
    : IClassFixture<IcRuleComparisonProducts>
{
    /// <summary>Only an explicit capture request writes; ordinary runs compare all 94 routes and 99 selections.</summary>
    [Fact]
    public async Task EveryFrozenSelectionEqualsV2Async()
    {
        using IcV2RouteCaptureTests routes = new(output, products);
        IcV2OutputCaptureTests bytes = new(products);
        JsonElement actual = JsonSerializer.SerializeToElement(new
        {
            SchemaVersion = 1,
            Provenance = "V2 products captured before loader deletion; synthetic route inputs; g.0 recipes for output preparation; no output-byte certification",
            Selections = routes.CaptureOracleSelections(),
            OutputPreparation = await bytes.CaptureOraclePreparationsAsync(),
            CanonicalRoutes = NeutralPlanComparison.CompareCanonicalRoutes(products.Policy.Routes),
        });
        IcFrozenV2Oracle.AssertInventory(actual);
        if (StringComparer.Ordinal.Equals(Environment.GetEnvironmentVariable(IcFrozenV2Oracle.WriteVariable), "1"))
        {
            IcFrozenV2Oracle.Write(actual);
        }
        JsonElement frozen = IcFrozenV2Oracle.Read();
        Assert.Equal(IcContractStructuralComparer.Freeze(actual).GetRawText(),
            IcContractStructuralComparer.Freeze(frozen).GetRawText());
    }

    /// <summary>The frozen transport reconstructs every complete route request without dropping a typed field.</summary>
    [Fact]
    public void EveryRoutePreparationRoundTrips()
    {
        JsonElement oracle = IcFrozenV2Oracle.Read();
        Assert.All(oracle.GetProperty("Selections").EnumerateArray(), static row =>
        {
            JsonElement preparation = row.GetProperty("InputPreparation");
            object request = preparation.TryGetProperty("BaseRequest", out _)
                ? IcFrozenV2RequestReader.BankRequest(preparation) : IcFrozenV2RequestReader.Request(preparation);
            Assert.Equal(preparation.GetRawText(), IcV2RouteCaptureTests.FreezePreparation(request).GetRawText());
        });
    }

    /// <summary>A missing selection cannot masquerade as a complete capture.</summary>
    [Fact]
    public void IncompleteCaptureIsRejected()
    {
        using JsonDocument incomplete = JsonDocument.Parse("{\"SchemaVersion\":1,\"Selections\":[]}");

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => IcFrozenV2Oracle.AssertInventory(incomplete.RootElement));
    }
}
