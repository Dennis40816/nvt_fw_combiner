// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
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
                (row.RouteId, row.SelectionIndex, row.Binding, row.Layout, row.Plan, row.OriginalFingerprint)));
    }

    // The baseline keeps the original 94 routes and 118 plans for good. A plan leaves the in-use list
    // only through an entry in "retired" that names the approval. Never edit or delete an original row.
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
            string? originalFingerprint = declaration.V2PlanFingerprint;
            if (route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge &&
                route.Publication.Axes.IcId is not ("NT51950" or "NT51951"))
            {
                IcRuleCompileRequest request = IcBuiltInFirmwarePublication.StaticCompileRequest(selected);
                HashSet<string> active = IcContractProjector.ProjectActiveInputSlotIds(selected, selected.Contract!);
                request = request with
                {
                    Inputs = [.. request.Inputs.Where(input => selected.Contract!.Bindings.Any(binding =>
                        binding.SourceInput == input.SlotId && active.Contains(binding.Definition.SlotId)))],
                };
                CompositionPlan current = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                    IcRuleCompiler.Compile(catalog, selected, request)).Value.Plan;
                ImageInitialization initial = Assert.Single(current.Initializations);
                Assert.Equal((byte)0xFF, initial.FillByte);
                CompositionPlan previous = new([ImageInitialization.Blank(initial.TargetSpaceId, initial.Capacity, 0)],
                    current.OutputSpaceId, current.AddressSpaces, current.OrderedOperations);
                Assert.Equal(frozen.Fingerprint, CompiledComposition.FingerprintRulePlan(previous));
                Assert.Equal(declaration.V2PlanFingerprint, CompiledComposition.FingerprintRulePlan(current));
                originalFingerprint = frozen.Fingerprint;
            }
            rows.Add(new PublishedPlanFingerprintRow(route.RouteId, frozen.SelectionIndex, declaration.SourcePath,
                declaration.BindingId, declaration.LayoutId, declaration.PlanId, declaration.V2PlanFingerprint,
                originalFingerprint));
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
        string Binding, string Layout, string Plan, string? Fingerprint, string? OriginalFingerprint);
}
