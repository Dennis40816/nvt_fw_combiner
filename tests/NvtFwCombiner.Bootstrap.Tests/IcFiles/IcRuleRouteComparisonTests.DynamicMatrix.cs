// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>All canonical dynamic forms exercise complete source materialization using the existing request builders.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {

    }

    private IcCatalogSelectionDeclaration DynamicDeclaration(CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        return row.Publication.Selections.First(declaration => IcRuleRouteComparisonFixture.MatchesSelection(
            declaration, selection.Binding.Id, selection.Layout.Id, selection.Plan.Id, selection.Facts));
    }

}
