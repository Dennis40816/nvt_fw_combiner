// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    // Owner decision 2026-12-09: the inventory's retirement data is the one list of retired Standard templates.
    private static readonly Lazy<ImmutableHashSet<string>> RetiredStandardMaps = new(LoadRetiredStandardMaps);

    internal static ImmutableArray<IcRuleInventoryRoute> LoadIndependentRoutes()
    {
        return [.. LoadReviewedFrozenRoutes().Where(static route => !IsRetiredStandardMap(route.Selections[0].Layout))];
    }

    // The inventory no longer lists the retired Standard capacity routes; published comparisons exclude them.
    internal static ImmutableArray<IcRuleInventoryRoute> LoadReviewedFrozenRoutes()
    {
        return [.. LoadFrozenRoutes().Select(IcRestoredRouteV2EvidenceTests.ApplyReviewedSelections)];
    }

    // The frozen V2 policy still publishes each retired route under its retired template.
    internal static string[] RetiredStandardRouteIds()
    {
        return [.. CanonicalCapabilityCatalogMigrationTests.LoadV2Policy().Routes
            .Where(static route => IsRetiredStandardMap(route.Identity.MapVariant))
            .Select(static route => route.Identity.RouteId).Order(StringComparer.Ordinal)];
    }

    internal static bool IsRetiredStandardMap(string mapId)
    {
        return RetiredStandardMaps.Value.Contains(mapId);
    }

    private static ImmutableHashSet<string> LoadRetiredStandardMaps()
    {
        using Stream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot("scripts", "ic_files_routes.json"));
        using JsonDocument document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("retired-template-replacements").EnumerateObject()
            .Select(static entry => entry.Name).ToImmutableHashSet(StringComparer.Ordinal);
    }

    internal static ImmutableArray<IcRuleInventoryRoute> LoadFrozenRoutes()
    {
        string path = RepositoryPaths.FromRepositoryRoot("scripts", "ic_files_routes.json");
        using Stream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        ImmutableArray<IcRuleInventoryRoute>.Builder routes = ImmutableArray.CreateBuilder<IcRuleInventoryRoute>();
        foreach (JsonElement route in document.RootElement.GetProperty("routes").EnumerateArray())
        {
            if (!route.TryGetProperty("routeId", out JsonElement routeId))
            {
                continue;
            }

            ImmutableArray<IcRuleInventorySelection>.Builder selections =
                ImmutableArray.CreateBuilder<IcRuleInventorySelection>();
            foreach (JsonElement selection in route.GetProperty("selections").EnumerateArray())
            {
                ImmutableDictionary<string, IcFactValue>.Builder facts =
                    ImmutableDictionary.CreateBuilder<string, IcFactValue>(StringComparer.Ordinal);
                foreach (JsonProperty fact in selection.GetProperty("facts").EnumerateObject())
                {
                    facts.Add(fact.Name, fact.Value.ValueKind switch
                    {
                        JsonValueKind.Undefined => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        JsonValueKind.Object => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        JsonValueKind.Array => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        JsonValueKind.Number => IcFactValue.Integer(fact.Value.GetInt64()),
                        JsonValueKind.True => IcFactValue.Boolean(true),
                        JsonValueKind.False => IcFactValue.Boolean(false),
                        JsonValueKind.String => IcFactValue.String(fact.Value.GetString()!),
                        JsonValueKind.Null => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        _ => throw new InvalidDataException("Unsupported route inventory fact kind."),
                    });
                }

                selections.Add(new IcRuleInventorySelection(
                    selection.GetProperty("file").GetString()!,
                    selection.GetProperty("binding").GetString()!,
                    selection.GetProperty("layout").GetString()!,
                    selection.GetProperty("plan").GetString()!, facts.ToImmutable()));
            }

            routes.Add(new IcRuleInventoryRoute(routeId.GetString()!,
                route.GetProperty("ic").GetString()!, route.GetProperty("workflow").GetString()!,
                selections.ToImmutable()));
        }

        return routes.ToImmutable();
    }
}
