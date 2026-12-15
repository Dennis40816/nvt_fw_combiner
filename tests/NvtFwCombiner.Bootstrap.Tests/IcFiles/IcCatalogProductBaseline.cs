// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares current IC declarations for source-admission tests without a second product baseline.</summary>
public sealed class IcCatalogBaselineFixture
{
    internal IcRuleCatalog Catalog { get; } = IcRuleRouteComparisonFixture.LoadCatalog();
    internal CanonicalCapabilityPolicySnapshot Policy { get; } = BuiltInCanonicalCapabilityPolicy.Load();
    internal ImmutableArray<IcCatalogRoutePublication> Publications => [.. Catalog.PublishedRoutes.Select(static route => route.Publication)];
}
