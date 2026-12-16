// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks IC declaration pins against the independently frozen plan baseline.</summary>
public sealed class IcPublishedPlanFingerprintTests(ITestOutputHelper output, IcRuleComparisonProducts products)
{
    /// <summary>Prints every current IC declaration pin without claiming a fresh runtime execution.</summary>
    [Fact]
    public void PrintPublishedPlanFingerprintRows()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = PublishedPlanFingerprints;
        FrozenPlan[] inUse = LoadBaseline().InUse;

        Assert.Equal(inUse.Select(static plan => plan.RouteId).Distinct(StringComparer.Ordinal).Count(),
            rows.Select(static row => row.RouteId).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(inUse.Length, rows.Length);
        Assert.All(rows, row =>
        {
            output.WriteLine(JsonSerializer.Serialize(row));
            Assert.False(string.IsNullOrWhiteSpace(row.Fingerprint));
        });
    }

    /// <summary>Every selected IC declaration retains its exact stored binding, layout, plan and fingerprint.</summary>
    [Fact]
    public void EveryDeclaredPlanFingerprintEqualsStoredBaseline()
    {
        ImmutableArray<PublishedPlanFingerprintRow> rows = PublishedPlanFingerprints;

        Assert.All(rows, row =>
        {
            IcPublishedRoute route = Assert.Single(products.Catalog.PublishedRoutes, route => route.RouteId == row.RouteId);
            IcCatalogSelectionDeclaration selection = route.Publication.Selections[row.SelectionIndex];
            Assert.Equal(row.Fingerprint, selection.V2PlanFingerprint);
        });

        Assert.Equal(LoadBaseline().InUse.Select(static row =>
                (row.RouteId, row.SelectionIndex, row.Binding, row.Layout, row.Plan, row.Fingerprint)),
            rows.Select(static row =>
                (row.RouteId, row.SelectionIndex, row.Binding, row.Layout, row.Plan, row.Fingerprint)));
    }

    // The baseline keeps the original 94 routes and 118 plans for good. A plan leaves the in-use list
    // only through an entry in "retired" that names the approval. Never delete an original row.
    // The owner decision of 2026-12-15 permits regenerating the NT51950/NT51951 Standard Merge
    // fingerprints for absolute DP and replace TP/LDC. The NT51951 256k route was removed by owner decision Q291.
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
        products.GetOrCompile("published-plan-fingerprints", "ic", CapturePublishedPlanFingerprints);

    private ImmutableArray<PublishedPlanFingerprintRow> CapturePublishedPlanFingerprints()
    {
        ImmutableArray<PublishedPlanFingerprintRow>.Builder rows = ImmutableArray.CreateBuilder<PublishedPlanFingerprintRow>();
        IcRuleCatalog catalog = products.Catalog;
        Assert.Equal(LoadBaseline().InUse.Length, catalog.PublishedRoutes.Sum(static route => route.Publication.Selections.Length));
        foreach (FrozenPlan frozen in LoadBaseline().InUse)
        {
            IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, route => route.RouteId == frozen.RouteId);
            IcCatalogSelectionDeclaration declaration = route.Publication.Selections[frozen.SelectionIndex];
            IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                catalog, route.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
            Assert.Equal(frozen.Binding, selected.Binding.Id);
            Assert.Equal(frozen.Layout, selected.Layout.Id);
            Assert.Equal(frozen.Plan, selected.Plan.Id);
            rows.Add(new PublishedPlanFingerprintRow(route.RouteId, frozen.SelectionIndex, declaration.SourcePath,
                declaration.BindingId, declaration.LayoutId, declaration.PlanId, declaration.V2PlanFingerprint));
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
        string Binding, string Layout, string Plan, string? Fingerprint);
}
