// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Capabilities;

internal sealed record IcPolicyBoundCatalogRoute(
    CapabilityRouteIdentity Identity, IcCatalogRouteFacts Facts, CanonicalCapabilityPolicyRoute Policy)
{
    internal ImmutableArray<IcPublishedPlanBinding> PlanBindings { get; init; } = [];
    internal bool UsesAcceptedPlanIntegrityException => Facts.Selections.Any(static selection =>
        selection.Layout.Integrity.Any(static integrity => integrity.Kind == "unknown")) &&
        Facts.Selections.All(selection => PlanBindings.Any(binding => binding.MatchesExact(Identity.RouteId, selection)));
}

internal sealed record IcCatalogPolicyProjectionResult(
    CanonicalCapabilityPolicySnapshot Policy,
    ImmutableArray<IcPolicyBoundCatalogRoute> Routes, ImmutableArray<IcCatalogIssue> Issues)
{
    internal bool Succeeded => Issues.IsEmpty;
}

// Preparation seam only. No production factory, cache, or caller reads this.
// Decisions retain their original capability fingerprint. A successful route
// association is not definition, compilation, execution, or promotion admission.
// Delete the legacy catalog source when the separately approved switch adopts
// this projection; never run two catalog owners in the product.
internal static class IcCatalogPolicyProjection
{
    internal static IcCatalogPolicyProjectionResult Join(IcCatalogProjection projection)
    {
        return Join(projection, BuiltInCanonicalCapabilityPolicy.Load());
    }

    internal static IcCatalogPolicyProjectionResult Join(
        IcCatalogProjection projection, CanonicalCapabilityPolicySnapshot policy,
        IReadOnlyList<IcPublishedPlanBinding>? admittedPlans = null)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(policy);
        ImmutableArray<IcCatalogIssue>.Builder issues = ImmutableArray.CreateBuilder<IcCatalogIssue>();
        Dictionary<string, CanonicalCapabilityPolicyRoute> policies = new(StringComparer.Ordinal);
        foreach (CanonicalCapabilityPolicyRoute row in policy.Routes)
        {
            if (!policies.TryAdd(row.Identity.RouteId, row))
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.DuplicatePolicy, Axes(row.Identity)));
            }
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        ImmutableArray<IcPolicyBoundCatalogRoute>.Builder routes = ImmutableArray.CreateBuilder<IcPolicyBoundCatalogRoute>();
        foreach (IcCatalogRouteFacts facts in projection.Routes)
        {
            IcCatalogRouteAxes axes = facts.Axes;
            CapabilityRouteIdentity identity;
            try
            {
                identity = new CapabilityRouteIdentity(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
            }
            catch (ArgumentException exception)
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.InvalidRouteAxes, axes, Subject: exception.ParamName));
                continue;
            }

            if (!seen.Add(identity.RouteId))
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.DuplicatePublication, axes));
                continue;
            }

            if (!policies.TryGetValue(identity.RouteId, out CanonicalCapabilityPolicyRoute? row))
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.MissingPolicy, axes));
                continue;
            }

            if (facts.Selections.IsEmpty)
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.MissingSelection, axes));
                continue;
            }

            ImmutableArray<IcPublishedPlanBinding> bindings = admittedPlans is null ? [] :
                [.. admittedPlans.Where(binding => binding.Route.Publication.Axes == facts.Axes &&
                    facts.Selections.Any(selection => binding.Matches(identity.RouteId, selection)))];
            bool exactPlans = facts.Selections.All(selection => bindings.Any(binding => binding.MatchesExact(identity.RouteId, selection)));
            if (row.Publication.Value == CapabilityPublicationStatus.Supported && !exactPlans &&
                facts.Selections.Any(static selection => selection.Layout.Integrity.Any(static integrity => integrity.Kind == "unknown")))
            {
                issues.Add(new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity, axes));
                continue;
            }

            routes.Add(new IcPolicyBoundCatalogRoute(identity, facts, row) { PlanBindings = bindings });
        }

        issues.AddRange(policies.Values.Where(row => !seen.Contains(row.Identity.RouteId))
            .Select(static row => new IcCatalogIssue(IcCatalogIssueCode.PolicyRouteMissing, Axes(row.Identity))));
        return new IcCatalogPolicyProjectionResult(
            policy,
            issues.Count == 0 ? [.. routes.OrderBy(static route => route.Identity.RouteId, StringComparer.Ordinal)] : [],
            issues.ToImmutable());
    }

    private static IcCatalogRouteAxes Axes(CapabilityRouteIdentity identity)
    {
        return new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant);
    }
}
