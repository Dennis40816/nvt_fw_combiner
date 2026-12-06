// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Generates and checks the declared current V2 executable-plan bindings.</summary>
public sealed class IcPublishedPlanFingerprintTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    /// <summary>Prints all 115 product or approved overlay template fingerprints through their existing comparison owners.</summary>
    [Fact]
    public void GeneratePublishedV2PlanFingerprintRows()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = CapturePublishedPlanFingerprints();

        Assert.Equal(94, rows.Select(static row => row.RouteId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(115, rows.Length);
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
        ImmutableArray<PublishedPlanFingerprintRow> rows = CapturePublishedPlanFingerprints();

        Assert.Equal(115, rows.Length);
        Assert.All(rows, row =>
        {
            IcPublishedRoute route = Assert.Single(products.Catalog.PublishedRoutes, route => route.RouteId == row.RouteId);
            IcCatalogSelectionDeclaration selection = route.Publication.Selections[row.SelectionIndex];
            Assert.NotNull(row.V2PlanFingerprint);
            Assert.Equal(row.PublishedPlanFingerprint ?? row.V2PlanFingerprint, selection.V2PlanFingerprint);
        });
    }

    private ImmutableArray<PublishedPlanFingerprintRow> CapturePublishedPlanFingerprints()
    {
        using IcRuleRouteComparisonTests comparison = new(output, products);
        ImmutableArray<PublishedPlanFingerprintRow>.Builder rows = ImmutableArray.CreateBuilder<PublishedPlanFingerprintRow>();
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes())
        {
            CapabilityRouteIdentity identity = products.Policy.Routes.First(row => row.Identity.RouteId == route.RouteId).Identity;
            for (int index = 0; index < route.Selections.Length; index++)
            {
                IcRuleInventorySelection selection = route.Selections[index];
                IcRuleRouteComparisonTests.IcRuleRouteComparisonResult result;
                try
                {
                    result = route.IcId == "NT51951" && route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal) && selection.Facts.ContainsKey("ldc-input")
                        ? comparison.ComparePublishedLdcAbTemplate(Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                            IcRuleSelector.Select(products.Catalog, route.IcId, selection.Binding, selection.Facts)).Value)
                        : comparison.CompareSelection(products.Catalog, identity, route, selection, bindPublishedTemplate: true);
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
