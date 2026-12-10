// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Generates and checks the declared current V2 executable-plan bindings.</summary>
public sealed class IcPublishedPlanFingerprintTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    /// <summary>Prints every executable pin after its existing product or independent-rule comparison.</summary>
    [Fact]
    public void GeneratePublishedV2PlanFingerprintRows()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = CapturePublishedPlanFingerprints(IcRuleRouteComparisonFixture.LoadRoutes());

        Assert.Equal(94, rows.Select(static row => row.RouteId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(113, rows.Length);
        Assert.All(rows, row =>
        {
            output.WriteLine(JsonSerializer.Serialize(row));
            Assert.NotNull(row.V2PlanFingerprint);
        });
    }

    /// <summary>Every declaration pins its V2 product or the exact adopted overlay template; ungenerated declarations fail.</summary>
    [Fact]
    public void EveryDeclaredPlanFingerprintEqualsCurrentV2Product()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = CapturePublishedPlanFingerprints(IcRuleRouteComparisonFixture.LoadRoutes());

        Assert.Equal(113, rows.Length);
        Assert.All(rows, row =>
        {
            IcPublishedRoute route = Assert.Single(products.Catalog.PublishedRoutes, route => route.RouteId == row.RouteId);
            IcCatalogSelectionDeclaration selection = route.Publication.Selections[row.SelectionIndex];
            Assert.NotNull(row.V2PlanFingerprint);
            Assert.Equal(row.PublishedPlanFingerprint ?? row.V2PlanFingerprint, selection.V2PlanFingerprint);
        });
    }

    /// <summary>Regenerates both DP states through the existing comparer without changing any remaining AB plan pin.</summary>
    [Theory]
    [InlineData("route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps")]
    [InlineData("route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps")]
    [InlineData("route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k")]
    public void RetainedAbPlansKeepPublishedFingerprints(string routeId)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        IcRuleInventoryRoute inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), route => route.RouteId == routeId);
        IcPublishedRoute published = Assert.Single(products.Catalog.PublishedRoutes, route => route.RouteId == routeId);

        ImmutableArray<PublishedPlanFingerprintRow> rows = CapturePublishedPlanFingerprints([inventory]);

        Assert.Equal(2, rows.Length);
        Assert.All(rows, row =>
        {
            output.WriteLine(JsonSerializer.Serialize(row));
            Assert.Equal("PASS", row.Status);
            Assert.NotNull(row.V2PlanFingerprint);
            Assert.Equal(published.Publication.Selections[row.SelectionIndex].V2PlanFingerprint, row.V2PlanFingerprint);
        });
    }

    private ImmutableArray<PublishedPlanFingerprintRow> CapturePublishedPlanFingerprints(IEnumerable<IcRuleInventoryRoute> routes)
    {
        using IcRuleRouteComparisonTests comparison = new(output, products);
        ImmutableArray<PublishedPlanFingerprintRow>.Builder rows = ImmutableArray.CreateBuilder<PublishedPlanFingerprintRow>();
        foreach (IcRuleInventoryRoute route in routes)
        {
            CapabilityRouteIdentity identity = products.Policy.Routes.First(row => row.Identity.RouteId == route.RouteId).Identity;
            for (int index = 0; index < route.Selections.Length; index++)
            {
                IcRuleInventorySelection selection = route.Selections[index];
                IcRuleRouteComparisonTests.IcRuleRouteComparisonResult result;
                try
                {
                    result = comparison.CompareSelection(products.Catalog, identity, route, selection, bindPublishedTemplate: true);
                }
                catch (Exception error) when (error is InvalidDataException or InvalidOperationException or
                    ArgumentException or KeyNotFoundException or OverflowException or IcBindingException)
                {
                    // Preserve every row and fail generation rather than manufacture an unavailable digest.
                    result = new IcRuleRouteComparisonTests.IcRuleRouteComparisonResult("BLOCKED", false, error.Message);
                }
                rows.Add(new PublishedPlanFingerprintRow(route.RouteId, index, selection.File, selection.Binding,
                    selection.Layout, selection.Plan, result.V2PlanFingerprint, result.PublishedPlanFingerprint, result.Status, result.Detail));
            }
        }
        return rows.ToImmutable();
    }

    private sealed record PublishedPlanFingerprintRow(string RouteId, int SelectionIndex, string File,
        string Binding, string Layout, string Plan, string? V2PlanFingerprint, string? PublishedPlanFingerprint, string Status, string Detail);
}
