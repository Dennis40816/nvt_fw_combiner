// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceRefusal? ValidateDeclaredAssociation()
    {
        if (!_runtimePublications.IsDefault)
        {
            return null;
        }
        ImmutableArray<IcPublishedRoute> routes = _catalog.Value.Require().PublishedRoutes;
        bool complete = routes.Length == _policy.Value.Routes.Count && routes.All(route =>
            _policy.Value.Routes.Any(policy => route.RouteId == policy.Identity.RouteId &&
                route.Publication.Axes == new IcCatalogRouteAxes(policy.Identity.IcId, policy.Identity.WorkflowId,
                    policy.Identity.IcCountVariant, policy.Identity.MapVariant)));
        return complete ? null : new BuiltInFirmwareSourceRefusal(
            BuiltInFirmwareSourceRefusalKind.SelectionRejected, "Routes.CanonicalAssociation");
    }

    private string? MissingSelectionDiscriminator(CapabilityRouteIdentity identity)
    {
        IcPublishedRoute? route = _catalog.Value.Require().PublishedRoutes.FirstOrDefault(row => row.RouteId == identity.RouteId);
        return route is { Publication.Selections.Length: > 1, DiscriminatorFacts.IsEmpty: true }
            ? $"Routes[{identity.RouteId}].SelectionDiscriminator[" + string.Join(", ",
                route.Publication.Selections.Select(static selection => selection.BindingId + "/" + selection.LayoutId)) + "]"
            : null;
    }
}
