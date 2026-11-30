// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Captures the existing V2 products before the legacy loader is removed.</summary>
public sealed partial class IcV2RouteCaptureTests
{
    internal JsonElement[] CaptureOracleSelections()
    {
        List<JsonElement> rows = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes())
        {
            CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
            foreach (IcRuleInventorySelection seed in route.Selections)
            {
                IcRuleRouteComparisonResult comparison = CompareSelection(products.Catalog, identity, route, seed);
                CompiledComposition product = comparison.ExpectedProduct ??
                    throw new InvalidDataException(route.RouteId + ": V2 product was not captured: " + comparison.Detail);
                object preparation = comparison.Preparation ??
                    throw new InvalidDataException(route.RouteId + ": V2 input preparation was not captured.");
                rows.Add(JsonSerializer.SerializeToElement(new
                {
                    route.RouteId,
                    route.IcId,
                    route.Workflow,
                    seed.Binding,
                    seed.Layout,
                    seed.Plan,
                    SelectionFacts = IcContractStructuralComparer.Freeze(seed.Facts),
                    Expected = IcFrozenV2Oracle.Product(product),
                    InputPreparation = FreezePreparation(preparation),
                }));
            }
        }
        return [.. rows.OrderBy(IcFrozenV2Oracle.Key, StringComparer.Ordinal)];
    }

    internal static JsonElement FreezePreparation(object request)
    {
        if (request is not IcBankReplaceCompileRequest bank)
        {
            return IcContractStructuralComparer.Freeze(request);
        }
        byte[] bytes = bank.Reference.Bytes.ToArray();
        return IcContractStructuralComparer.Freeze(new
        {
            bank.BaseRequest,
            bank.ReferenceBinding,
            bank.Topology,
            bank.Banks,
            Reference = new
            {
                Synthetic = true,
                bytes.Length,
                NonzeroBytes = bytes.Select(static (value, offset) => new { Offset = offset, Value = value })
                    .Where(static entry => entry.Value != 0).ToArray(),
            },
        });
    }

}
