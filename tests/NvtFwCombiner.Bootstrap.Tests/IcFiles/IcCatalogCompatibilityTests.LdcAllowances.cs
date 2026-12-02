// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains complete slot arrays and proves the catalog uses the shared exact allowance owner.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Only the two approved paths receive a visible approved-difference disposition.</summary>
    [Fact]
    public void LdcSlotAllowancesRetainValuesAndDoNotOpenPublication()
    {
        IcCatalogProjection projection = Project();

        IcCatalogCompatibilityReport report = IcCatalogCompatibilityComparison.Compare(fixture.Baseline,
            projection, IcCatalogPolicyProjection.Join(projection));

        IcCatalogCompatibilityFact[] approved = [.. report.Facts.Where(static fact =>
            fact.Disposition == IcCatalogComparisonDisposition.ApprovedDifference)];
        Assert.Equal(2, approved.Length);
        Assert.All(approved, static fact =>
        {
            Assert.Equal(["dp-input", "tp-input"], Assert.IsType<string[]>(fact.ProductValue));
            Assert.Equal(["dp-input", "tp-input", "ldc-input"], Assert.IsType<string[]>(fact.IcValue));
            Assert.EndsWith("/input-slots", fact.Path, StringComparison.Ordinal);
        });
        Assert.NotEmpty(report.Pins);
        Assert.False(report.CanSwitch);
    }

    /// <summary>Changing an allowed slot array remains Different through the real catalog comparison caller.</summary>
    [Theory]
    [InlineData("nt51951-standard-merge-512k", "old")]
    [InlineData("nt51951-standard-merge-1024k", "old")]
    [InlineData("nt51951-standard-merge-512k", "new")]
    [InlineData("nt51951-standard-merge-1024k", "new")]
    [InlineData("nt51951-standard-merge-512k", "reordered")]
    [InlineData("nt51951-standard-merge-1024k", "reordered")]
    [InlineData("nt51951-standard-merge-512k", "longer")]
    [InlineData("nt51951-standard-merge-1024k", "longer")]
    public void LdcSlotAllowanceRejectsCatalogValueMutations(string map, string mutation)
    {
        IcCatalogProjection projection = Project();
        IcCatalogRouteFacts route = Assert.Single(projection.Routes, route => route.Axes.MapVariant == map &&
            route.Axes.WorkflowId == "standard-merge");
        IcCatalogSelectedFacts selection = Assert.Single(route.Selections);
        ImmutableArray<IcInput> inputs = mutation switch
        {
            "old" => selection.Inputs,
            "new" => selection.Inputs.SetItem(2, selection.Inputs[2] with { Id = "changed-input" }),
            "reordered" => [selection.Inputs[1], selection.Inputs[0], selection.Inputs[2]],
            "longer" => [.. selection.Inputs, selection.Inputs[2]],
            _ => throw new InvalidOperationException("Unknown slot mutation."),
        };
        IcCatalogProjection changed = projection with
        {
            Routes = projection.Routes.SetItem(projection.Routes.IndexOf(route), route with
            {
                Selections = [selection with { Inputs = inputs }],
            }),
        };
        IcCatalogProductRoute productRoute = Assert.Single(fixture.Baseline.Routes, route => route.Identity.MapVariant == map &&
            route.Identity.WorkflowId == "standard-merge");
        IcCatalogProductProfile profile = Assert.Single(productRoute.Profiles);
        IcCatalogProductBaseline product = mutation == "old" ? fixture.Baseline with
        {
            Routes = fixture.Baseline.Routes.SetItem(fixture.Baseline.Routes.IndexOf(productRoute), productRoute with
            {
                Profiles = [profile with { Inputs = [.. profile.Inputs.Reverse()] }],
            }),
        } : fixture.Baseline;

        IcCatalogCompatibilityReport report = IcCatalogCompatibilityComparison.Compare(product, changed,
            IcCatalogPolicyProjection.Join(projection));

        Assert.Contains(report.Facts, fact => fact.Path.Contains("/" + map + "/input-slots", StringComparison.Ordinal) &&
            fact.Disposition == IcCatalogComparisonDisposition.Different);
        Assert.False(report.CanSwitch);
    }
}
