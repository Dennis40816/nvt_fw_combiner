// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares the route and inventory selection lookups of the comparison fixtures.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static (IcRuleInventoryRoute Route, IcRuleInventorySelection Selection) InventorySelection(string icId, string layoutId)
    {
        return IcRuleRouteComparisonFixture.LoadRoutes().Where(route => route.IcId == icId)
            .SelectMany(static route => route.Selections.Select(selection => (Route: route, Selection: selection)))
            .First(item => item.Selection.Layout == layoutId);
    }

    private CapabilityRouteIdentity RouteIdentity(string routeId)
    {
        return products.Policy.Routes
            .First(route => route.Identity.RouteId == routeId).Identity;
    }
}
