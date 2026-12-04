// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Covers Standard version edits across the canonical route and count declarations.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates every Standard selection, all bounded counts and two unbounded cascade counts.</summary>
    public static TheoryData<string, string, int> StandardFirmwareVersionSelections()
    {
        TheoryData<string, string, int> rows = [];
        Dictionary<string, CanonicalCtrlRamDefinition> definitions = CtrlRamV2RouteRegistry.All
            .SelectMany(CanonicalDynamicRouteInventory.CreateCtrlRamDefinitions)
            .ToDictionary(static definition => definition.Identity.RouteId, StringComparer.Ordinal);
        IcRuleInventoryRoute[] routes = [.. IcRuleRouteComparisonFixture.LoadRoutes()
            .Where(route => definitions.ContainsKey(route.RouteId))];
        Assert.Equal(52, routes.Length);
        foreach (IcRuleInventoryRoute route in routes)
        {
            CanonicalCtrlRamDefinition definition = definitions[route.RouteId];
            TopologyRequirement topology = definition.Map.Applicability.TopologyRequirement;
            int minimum = Math.Max(definition.Selector.MinimumCount, topology.MinimumChipCount ?? 1);
            int maximum = Math.Min(definition.Selector.MaximumCount,
                topology.MaximumChipCount ?? checked(minimum + 1));
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                for (int count = minimum; count <= maximum; count++)
                {
                    rows.Add(route.RouteId, selection.Binding, count);
                }
            }
        }
        Assert.NotEmpty(rows);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Complete edited plans and admitted runtime bindings equal V2 for every selection.</summary>
        [Theory]
        [MemberData(nameof(StandardFirmwareVersionSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void StandardFirmwareVersionRuntimeKeepsV2PlanAndIntegrity(string routeId, string binding, int count)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            ArgumentNullException.ThrowIfNull(binding);
            (IcRuleInventoryRoute route, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding, count);
            IcRuleInventorySelection seed = SeedSelection(route, binding);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(Comparison.Products.FindCtrlRamDefinition(identity));
            FirmwareRegion source = Assert.Single(definition.Map.Regions, static region => region.RegionId == "fw-config-source");

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, identity, route, rule, fullSources: true,
                firmwareVersionEdit: VersionEdit(source.Range.Start),
                assertCompiled: (request, compiled) => Comparison.AssertStandardVersionRuntimeBinding(identity, seed, rule, request, compiled));

            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{routeId} | {binding} | count={count} | {comparison.Detail}");
        }
    }

    private void AssertStandardVersionRuntimeBinding(CapabilityRouteIdentity identity, IcRuleInventorySelection seed, IcRuleSelection rule,
        IcRuleCompileRequest request, IcCompiledRulePlan compiled)
    {
        IcBuiltInFirmwareSource source = products.DynamicSource;
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = Assert.Single(catalog.PublishedRoutes, row => row.RouteId == identity.RouteId);
        // Runtime counts may select another layout and plan from the same published binding.
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections, candidate =>
            candidate.SourcePath == seed.File && candidate.BindingId == seed.Binding &&
            candidate.LayoutId == seed.Layout && candidate.PlanId == seed.Plan);
        ImmutableDictionary<string, IcFactValue> runtime = rule.Facts.Except(declaration.Facts)
            .Where(pair => pair.Key == "ic-count" || row.RequestFacts.Contains(pair.Key, StringComparer.Ordinal)).ToImmutableDictionary();
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> actual = IcPublishedPlanBinding.Admit(
            row, declaration, catalog, source.Capture.Capture!.Identity, source.ReadRuntimeAuthority(identity).Require(), request, runtime);
        (IcCompiledRulePlan plan, IcPublishedPlanBinding admitted) = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(actual).Value;
        Assert.Equal(IcPublishedPlanBindingKind.Runtime, admitted.Kind);
        Assert.Equal(rule.Facts, admitted.SelectionFacts);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(compiled.Plan), admitted.PlanFingerprint);
        Assert.Empty(NeutralPlanComparison.Compare(compiled.Plan, plan.Plan));
        Assert.Empty(NeutralPlanComparison.CompareValidations(compiled.Validations, plan.Validations));
    }
}
