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
        ImmutableArray<PublishedPlanFingerprintRow> rows = [.. PublishedPlanFingerprints.Where(HasFrozenBaseline)];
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
            rows.Where(HasFrozenBaseline).Select(static row =>
                (row.RouteId, row.SelectionIndex, row.Binding, row.Layout, row.Plan, row.OriginalFingerprint)));
    }

    private bool HasFrozenBaseline(PublishedPlanFingerprintRow row)
    {
        return !IcsWithoutV2.Ids.Contains(
            products.Catalog.PublishedRoutes.Single(route => route.RouteId == row.RouteId).Publication.Axes.IcId);
    }

    // Owner-decided plan changes (2026-12-15, ADR 0090: NT51950/NT51951 Standard Merge copies DP and replaces
    // the TP window; the NT51951 256k route was removed by owner decision Q291). The frozen rows stay as captured. Each entry names
    // the frozen value it succeeds and pins the current one independently of the loader, as SourceRebinds does
    // for the frozen V2 policy.
    private static readonly Dictionary<(string RouteId, int SelectionIndex), (string Frozen, string Current)> Successors = new()
    {
        [("route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k", 0)] = (
            "6e425a4e4c2d90f7561a3c9d228e89e5141bd6250c41951274d2ba9a8f4e5cf6",
            "a925d65b4a030998b6f9ef0c6b2f6a5de54bcda6dae93f6c15ba1984269bd148"),
        [("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k", 0)] = (
            "81d6cc6e9e08299149c48a3a68fc7095d8bdc5d016db0bccda044c8e6718578a",
            "4f8af6c8773a3cca71766145a33a1f359d9b087ae3d2c535c4f714ca717ebec8"),
        [("route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k", 0)] = (
            "053fd8bfc69dd3979bf24fb3b4b01a0beff86b745ca2c90fe764f208d0fc38b9",
            "2f147b6cc47e888b9554aa1f5d113b71a62378bfcfadd1ef3ff0958a897aaf7e"),
        [("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", 0)] = (
            "6e425a4e4c2d90f7561a3c9d228e89e5141bd6250c41951274d2ba9a8f4e5cf6",
            "a925d65b4a030998b6f9ef0c6b2f6a5de54bcda6dae93f6c15ba1984269bd148"),
        [("route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k", 1)] = (
            "cc07b82fd8399132f5edb24f1a3530c3dd2d7a11aa34c6ac0e05375b7fc6361f",
            "144f560dfaa600b31cd0d12cf4b5cf126193e201f3b786beb37998b0fcba36b5"),
        [("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", 0)] = (
            "053fd8bfc69dd3979bf24fb3b4b01a0beff86b745ca2c90fe764f208d0fc38b9",
            "2f147b6cc47e888b9554aa1f5d113b71a62378bfcfadd1ef3ff0958a897aaf7e"),
        [("route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k", 1)] = (
            "8aeb0d0702dabb2ffa397c7d5ad01880081a453e303e45da2d2eb3636aa7cc3f",
            "8dc219da03d576a1f4d7bc42c62cc145aa31e40746378c1b7c57e98c3d5550a3"),
    };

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
        Assert.All(Successors, successor => Assert.Equal(successor.Value.Frozen,
            Assert.Single(original, row => (row.RouteId, row.SelectionIndex) == successor.Key).Fingerprint));
        return new FrozenBaseline(original, retired);
    }

    private ImmutableArray<PublishedPlanFingerprintRow> PublishedPlanFingerprints =>
        products.GetOrCompile("published-plan-fingerprints", "ic", CapturePublishedPlanFingerprints);

    private ImmutableArray<PublishedPlanFingerprintRow> CapturePublishedPlanFingerprints()
    {
        ImmutableArray<PublishedPlanFingerprintRow>.Builder rows = ImmutableArray.CreateBuilder<PublishedPlanFingerprintRow>();
        IcRuleCatalog catalog = products.Catalog;
        Assert.Equal(LoadBaseline().InUse.Length, catalog.PublishedRoutes
            .Where(static route => !IcsWithoutV2.Ids.Contains(route.Publication.Axes.IcId))
            .Sum(static route => route.Publication.Selections.Length));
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
            bool general = route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge;
            if (general || (route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge &&
                route.Publication.Axes.IcId is not ("NT51950" or "NT51951")))
            {
                IcRuleCompileRequest request = general
                    ? new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 2)],
                        [IcRuleRouteComparisonTests.GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))], [])
                    : IcBuiltInFirmwarePublication.StaticCompileRequest(selected);
                HashSet<string> active = IcContractProjector.ProjectActiveInputSlotIds(selected, selected.Contract!);
                request = request with
                {
                    Inputs = general ? request.Inputs : [.. request.Inputs.Where(input => selected.Contract!.Bindings.Any(binding =>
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
                Fingerprint = Successors.TryGetValue((row.RouteId, row.SelectionIndex), out (string Frozen, string Current) successor)
                    ? successor.Current
                    : row.Fingerprint,
            })];
    }

    private sealed record PublishedPlanFingerprintRow(string RouteId, int SelectionIndex, string File,
        string Binding, string Layout, string Plan, string? Fingerprint, string? OriginalFingerprint);
}
