// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the catalog's report bindings against persisted V2 expectations.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Live catalog report bindings cannot redefine both sides of the compatibility check.</summary>
    [Fact]
    public void CatalogReportBindingsMatchFrozenOracle()
    {
        ImmutableArray<IcFrozenGroup> frozen = IcFrozenOracle.Read();

        Assert.All(frozen.SelectMany(static group => group.Routes), route =>
        {
            IcCatalogProductRoute product = fixture.Baseline.Routes.First(item => item.Identity.RouteId == route.RouteId);
            Assert.All(route.Selections, selection => IcFrozenOracle.AssertSame(
                selection.ReportBindings.GetProperty("metadataReports"), IcRuleRouteComparisonTests.ProductReportBindings(product)));
        });
    }
}
