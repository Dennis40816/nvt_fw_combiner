// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Generates and checks the declared current V2 executable-plan bindings.</summary>
public sealed class IcPublishedPlanFingerprintTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    /// <summary>Prints every executable pin after its existing product or independent-rule comparison.</summary>
    [Fact]
    public void GeneratePublishedV2PlanFingerprintRows()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = PublishedPlanFingerprints;
        FrozenPlan[] inUse = LoadBaseline().InUse;

        Assert.Equal(inUse.Select(static plan => plan.RouteId).Distinct(StringComparer.Ordinal).Count(),
            rows.Select(static row => row.RouteId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(inUse.Length, rows.Length);
        Assert.All(rows, row =>
        {
            output.WriteLine(JsonSerializer.Serialize(row));
            Assert.NotNull(row.V2PlanFingerprint);
        });
    }

    /// <summary>Every declaration pins its V2 product or the exact absolute/replace or exclusive template; ungenerated declarations fail.</summary>
    [Fact]
    public void EveryDeclaredPlanFingerprintEqualsCurrentV2Product()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = PublishedPlanFingerprints;

        Assert.All(rows, row =>
        {
            IcPublishedRoute route = Assert.Single(products.Catalog.PublishedRoutes, route => route.RouteId == row.RouteId);
            IcCatalogSelectionDeclaration selection = route.Publication.Selections[row.SelectionIndex];
            Assert.NotNull(row.V2PlanFingerprint);
            Assert.Equal(row.PublishedPlanFingerprint ?? row.V2PlanFingerprint, selection.V2PlanFingerprint);
        });

        Assert.Equal(LoadBaseline().InUse, rows.Select(static row => new FrozenPlan(row.RouteId, row.SelectionIndex,
            row.Binding, row.Layout, row.Plan, row.V2PlanFingerprint, row.Status)));
    }

    // The baseline keeps the original 94 routes and 118 plans for good. A plan leaves the in-use list
    // only through an entry in "retired" that names the approval. Never delete an original row.
    // The owner decision of 2026-12-15 permits regenerating the NT51950/NT51951 Standard Merge
    // fingerprints for absolute DP and replace TP/LDC, with the interim 256k exclusive plan; row identities remain frozen.
    private static FrozenBaseline LoadBaseline()
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(RepositoryPaths.FromRepositoryRoot(
            "tests", "NvtFwCombiner.Bootstrap.Tests", "IcFiles", "IcPublishedPlanFingerprintBaseline.json")));
        FrozenPlan[] original = document.RootElement.GetProperty("rows").Deserialize<FrozenPlan[]>()!;
        RetiredPlan[] retired = [.. document.RootElement.GetProperty("retired").EnumerateArray().Select(static plan =>
            new RetiredPlan(plan.GetProperty("RouteId").GetString()!, plan.GetProperty("SelectionIndex").GetInt32(),
                plan.GetProperty("Approval").GetString() ?? ""))];

        Assert.Equal(94, original.Select(static plan => plan.RouteId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(118, original.Length);
        Assert.Equal(retired.Length, retired.DistinctBy(static plan => (plan.RouteId, plan.SelectionIndex)).Count());
        Assert.All(retired, plan =>
        {
            Assert.False(string.IsNullOrWhiteSpace(plan.Approval));
            _ = Assert.Single(original, row => row.RouteId == plan.RouteId && row.SelectionIndex == plan.SelectionIndex);
        });
        return new FrozenBaseline(original, retired);
    }

    private ImmutableArray<PublishedPlanFingerprintRow> PublishedPlanFingerprints =>
        products.GetOrCompile("published-plan-fingerprints", "v2", CapturePublishedPlanFingerprints);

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

    private sealed record FrozenPlan(string RouteId, int SelectionIndex, string Binding, string Layout,
        string Plan, string? Fingerprint, string Status);

    private sealed record RetiredPlan(string RouteId, int SelectionIndex, string Approval);

    private sealed record FrozenBaseline(FrozenPlan[] Original, RetiredPlan[] Retired)
    {
        public FrozenPlan[] InUse => [.. Original.Where(row => !Retired.Any(plan =>
            plan.RouteId == row.RouteId && plan.SelectionIndex == row.SelectionIndex))
            .Select(row => row with
            {
                RouteId = CanonicalCapabilityCatalogMigrationTests.ProjectFrozenIds(row.RouteId),
                Binding = CanonicalCapabilityCatalogMigrationTests.ProjectFrozenIds(row.Binding),
                Plan = CanonicalCapabilityCatalogMigrationTests.ProjectFrozenIds(row.Plan),
            })];
    }

    private sealed record PublishedPlanFingerprintRow(string RouteId, int SelectionIndex, string File,
        string Binding, string Layout, string Plan, string? V2PlanFingerprint, string? PublishedPlanFingerprint, string Status, string Detail);
}
