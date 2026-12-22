// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses formal runtime witnesses for public metadata and naming comparisons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets retained physical routes from the existing witness owner, without another route inventory.</summary>
    public static TheoryData<string> MetadataNamingFormalRoutes =>
        [.. CanonicalFormalRouteRuntimeFixtureCatalog.Create().Select(static fixture => fixture.RouteId)];

}
