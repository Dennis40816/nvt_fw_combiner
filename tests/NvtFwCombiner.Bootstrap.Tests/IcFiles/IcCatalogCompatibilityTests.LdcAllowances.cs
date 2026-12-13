// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains complete slot arrays and proves the catalog uses the shared exact allowance owner.</summary>
public sealed partial class IcCatalogCompatibilityTests
{
    /// <summary>Only the four approved slot paths receive a visible approved-difference disposition.</summary>
    [Fact]
    public void LdcSlotAllowancesRetainValuesAndDoNotOpenPublication()
    {
        IcCatalogProjection projection = Project();

        IcCatalogCompatibilityReport report = IcCatalogCompatibilityComparison.Compare(fixture.Baseline,
            projection, IcCatalogPolicyProjection.Join(projection));

        IcCatalogCompatibilityFact[] approved = [.. report.Facts.Where(static fact =>
            fact.Disposition == IcCatalogComparisonDisposition.ApprovedDifference)];
        Assert.Equal(4, approved.Length);
        Assert.All(approved, static fact => Assert.EndsWith("/input-slots", fact.Path, StringComparison.Ordinal));
        IcCatalogCompatibilityFact[] standard = [.. approved.Where(static fact =>
            fact.Path.Contains("-standard-merge-", StringComparison.Ordinal))];
        Assert.Equal(3, standard.Length);
        Assert.All(standard, static fact =>
        {
            Assert.Equal(["dp-input", "tp-input"], Assert.IsType<string[]>(fact.ProductValue));
            Assert.Equal(["dp-input", "tp-input", "ldc-input"], Assert.IsType<string[]>(fact.IcValue));
        });
        IcCatalogCompatibilityFact ab = Assert.Single(approved.Except(standard));
        Assert.Contains("/route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k/", ab.Path, StringComparison.Ordinal);
        Assert.Equal(["dp-ab-input", "tp-a-input", "tp-b-input"], Assert.IsType<string[]>(ab.ProductValue));
        Assert.Equal(["dp-ab-input", "tp-a-input", "tp-b-input", "ldc-input"], Assert.IsType<string[]>(ab.IcValue));
        Assert.NotEmpty(report.Pins);
        Assert.False(report.CanSwitch);
    }

    /// <summary>Changing an allowed slot array remains Different through the real catalog comparison caller.</summary>
    [Theory]
    [InlineData("standard-merge", "nt51951-standard-merge-256k", "old")]
    [InlineData("standard-merge", "nt51951-standard-merge-256k", "new")]
    [InlineData("standard-merge", "nt51951-standard-merge-256k", "reordered")]
    [InlineData("standard-merge", "nt51951-standard-merge-256k", "longer")]
    [InlineData("standard-merge", "nt51951-standard-merge-512k", "old")]
    [InlineData("standard-merge", "nt51951-standard-merge-1024k", "old")]
    [InlineData("ab-merge", "nt51951-ab-merge-1024k", "old")]
    [InlineData("standard-merge", "nt51951-standard-merge-512k", "new")]
    [InlineData("standard-merge", "nt51951-standard-merge-1024k", "new")]
    [InlineData("ab-merge", "nt51951-ab-merge-1024k", "new")]
    [InlineData("standard-merge", "nt51951-standard-merge-512k", "reordered")]
    [InlineData("standard-merge", "nt51951-standard-merge-1024k", "reordered")]
    [InlineData("ab-merge", "nt51951-ab-merge-1024k", "reordered")]
    [InlineData("standard-merge", "nt51951-standard-merge-512k", "longer")]
    [InlineData("standard-merge", "nt51951-standard-merge-1024k", "longer")]
    [InlineData("ab-merge", "nt51951-ab-merge-1024k", "longer")]
    public void LdcSlotAllowanceRejectsCatalogValueMutations(string workflow, string map, string mutation)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(mutation);
        IcCatalogProjection projection = Project();
        IcCatalogRouteFacts route = Assert.Single(projection.Routes, route => route.Axes.IcId == "NT51951" &&
            route.Axes.MapVariant == map && route.Axes.WorkflowId == workflow);
        IcCatalogSelectedFacts[] selections = [.. route.Selections.Where(static selection =>
            !selection.Identity.BindingId.Contains("@format=", StringComparison.Ordinal))];
        Assert.Equal(workflow == "ab-merge" ? 4 : 2, selections.Length);
        foreach (IcCatalogSelectedFacts selection in selections)
        {
            ImmutableArray<IcInput> inputs = mutation switch
            {
                "old" => selection.Inputs,
                "new" => selection.Inputs.SetItem(selection.Inputs.Length - 1, selection.Inputs[^1] with { Id = "changed-input" }),
                "reordered" => [selection.Inputs[1], selection.Inputs[0], .. selection.Inputs.Skip(2)],
                "longer" => [.. selection.Inputs, selection.Inputs[^1]],
                _ => throw new InvalidOperationException("Unknown slot mutation."),
            };
            IcCatalogProjection changed = projection with
            {
                Routes = projection.Routes.SetItem(projection.Routes.IndexOf(route), route with
                {
                    Selections = route.Selections.SetItem(route.Selections.IndexOf(selection), selection with { Inputs = inputs }),
                }),
            };
            IcCatalogProductRoute productRoute = Assert.Single(fixture.Baseline.Routes, route => route.Identity.IcId == "NT51951" &&
                route.Identity.MapVariant == map && route.Identity.WorkflowId == workflow);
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

            string changedPath = "/selections/" + selection.Identity.BindingId + "/" + selection.Identity.LayoutId + "/input-slots";
            Assert.Contains(report.Facts, fact => fact.Path.EndsWith(changedPath, StringComparison.Ordinal) &&
                fact.Disposition == IcCatalogComparisonDisposition.Different);
            Assert.False(report.CanSwitch);
        }
    }
}
