// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Admits cascade counts through binding conditions without loading the host catalog.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Includes each ordinary cascade publication and the V2 interval boundary requests.</summary>
    public static TheoryData<string, int> CascadeCountCases()
    {
        TheoryData<string, int> cases = [];
        foreach (IcPublishedRoute row in OrdinaryCascadeRows(IcRuleRouteComparisonFixture.LoadCatalog()))
        {
            int published = checked((int)IcRuleSelector.ParseInteger(row.Publication.Selections[0].Facts["ic-count"]));
            cases.Add(row.RouteId, published);
            if (row.Publication.Axes.IcId is "NT51923" or "NT51925" or "NT51926")
            {
                cases.Add(row.RouteId, 3);
            }
            if (row.Publication.Axes.IcId is "NT51923" or "NT51926")
            {
                cases.Add(row.RouteId, 9);
                cases.Add(row.RouteId, byte.MaxValue);
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Both compilers succeed with equal complete plans, validations, naming and processor ranges.</summary>
        [Theory]
        [MemberData(nameof(CascadeCountCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CascadeCountCompilationMatchesV2(string routeId, int count)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcPublishedRoute row = catalog.PublishedRoutes.First(row => row.RouteId == routeId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
                catalog, row, declaration, ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(count)))).Value;
            IcCatalogRouteAxes axes = row.Publication.Axes;
            CapabilityRouteIdentity identity = new(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);

            IcRuleRouteComparisonResult result = Comparison.CompareCtrlRam(catalog, identity,
                new IcRuleInventoryRoute(routeId, axes.IcId, axes.WorkflowId, []), selection,
                assertCompiled: (request, compiled) =>
                {
                    IcTreeSourceIdentity tree = new(new string('a', 64), 1, 1);
                    (IcCompiledRulePlan runtime, IcPublishedPlanBinding binding) = Assert.IsType<
                        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(IcPublishedPlanBinding.Admit(
                            row, declaration, catalog, tree, new IcRuntimePlanAuthority(IcRuntimePlanKind.Reference, tree.TreeDigest, row.RouteId),
                            request, ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(count)))).Value;
                    Assert.Equal(IcPublishedPlanBindingKind.Runtime, binding.Kind);
                    Assert.Empty(NeutralPlanComparison.Compare(compiled.Plan, runtime.Plan));
                    Assert.Equal(selection.Facts, binding.SelectionFacts);
                });

            Comparison.CapturedOutput.WriteLine(result.Detail);
            Assert.True(result.Compared, result.Detail);
            Assert.Equal("PASS", result.Status);
            Assert.Equal(IcFactValue.Integer(count), selection.Facts["ic-count"]);
        }

        /// <summary>No machine-sized upper bound is invented for the two unbounded bindings.</summary>
        [Theory]
        [InlineData("NT51923")]
        [InlineData("NT51926")]
        public void CascadeCountSelectorHasNoSmallUpperBound(string ic)
        {
            IcPublishedRoute row = OrdinaryCascadeRows(Comparison.Products.Catalog).First(row => row.Publication.Axes.IcId == ic);

            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
                Comparison.Products.Catalog, row, row.Publication.Selections[0],
                ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(int.MaxValue)))).Value;

            Assert.Equal(IcFactValue.Integer(int.MaxValue), selection.Facts["ic-count"]);
        }

        /// <summary>Out-of-interval requests preserve the binding selector's complete refusal.</summary>
        [Theory]
        [InlineData("NT51925", 4)]
        [InlineData("NT51917", 4)]
        [InlineData("NT51927", 4)]
        [InlineData("NT51928", 4)]
        [InlineData("NT51950", 3)]
        [InlineData("NT51951", 3)]
        [InlineData("NT51923", 1)]
        [InlineData("NT51926", 1)]
        public void CascadeCountOutsideBindingRetainsCompleteRefusal(string ic, int count)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcPublishedRoute row = OrdinaryCascadeRows(catalog).First(row => row.Publication.Axes.IcId == ic);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ImmutableDictionary<string, IcFactValue> facts = ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(count));
            IcFileError expected = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(IcRuleSelector.Select(
                catalog, ic, declaration.BindingId, declaration.Facts.SetItems(facts))).Error;
            IcTreeSourceIdentity tree = new(new string('a', 64), 1, 1);

            IcFileError actual = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
                IcPublishedPlanBinding.Admit(row, declaration, catalog, tree,
                    new IcRuntimePlanAuthority(IcRuntimePlanKind.Reference, tree.TreeDigest, row.RouteId),
                    new IcRuleCompileRequest([], [], []), facts)).Error;

            Assert.Equal(IcFileErrorCode.NoVariant, expected.Code);
            Assert.Equal(expected, actual);
        }

        /// <summary>Count four retains the exact preexisting source refusal and its complete public issue.</summary>
        [Theory]
        [InlineData("1.4.1")]
        [InlineData("2.0.0")]
        public void CascadeCountNt51925SourceOutsideIntervalKeepsExistingRefusal(string version)
        {
            Assert.True(LegacyCombinerPostbuildCatalog.TrySelectProfileForCommonFwVersion(
                "NT51925", version, out LegacyCombinerPostbuildProfile? profile, out string? error), error);
            LegacyCombinerPostbuildProfile owner = Assert.IsType<LegacyCombinerPostbuildProfile>(profile);
            LegacyCombinerPostbuildCommandPlan plan = owner.ResolvePlan(IcNumberSelection.FromToken("cascade"), 4);
            BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> expected = Comparison.Products.DynamicSource.Missing<BuiltInCtrlRamRoute>(
                $"Dynamic.CtrlRam.BranchProcessorAndCount[NT51925/{owner.ProcessorId}/{plan.Branch}/4]");

            BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute> actual = Comparison.Products.DynamicSource.ReadCtrlRamRoute(plan, 0x30000);

            Assert.Equal(Assert.IsType<BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused>(expected).Refusal,
                Assert.IsType<BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused>(actual).Refusal);
            Assert.Null(IcContractStructuralComparer.FirstDifference(expected.GetIssues(), actual.GetIssues(), "issues"));
        }

        /// <summary>A count without a published selection still reports a failed route association.</summary>
        [Fact]
        public void CascadeCountKeepsAssociationRefusalForUnpublishedCount()
        {
            Assert.True(LegacyCombinerPostbuildCatalog.TrySelectProfileForCommonFwVersion(
                "NT51925", "1.4.1", out LegacyCombinerPostbuildProfile? profile, out string? error), error);
            LegacyCombinerPostbuildCommandPlan plan = Assert.IsType<LegacyCombinerPostbuildProfile>(profile)
                .ResolvePlan(IcNumberSelection.FromToken("cascade"), 3);
            IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance,
                diagnosticPolicy: Comparison.Products.Policy with { Routes = [.. Comparison.Products.Policy.Routes.Skip(1)] });

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInCtrlRamRoute>.Refused>(
                source.ReadCtrlRamRoute(plan, 0x30000)).Refusal;

            Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
            Assert.Equal("Routes.CanonicalAssociation", refusal.Fact);
        }

        /// <summary>A presence condition supplies no interval authority for a new count.</summary>
        [Fact]
        public void CascadeCountRequiresDeclaredBounds()
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcPublishedRoute row = OrdinaryCascadeRows(catalog).First(static row => row.Publication.Axes.IcId == "NT51925");
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            IcFacts ic = catalog.Ics[declaration.SourcePath];
            IcRuleBinding binding = ic.Bindings[declaration.BindingId];
            binding = binding with
            {
                Variants = [new IcVariant("layout", [new IcVariantCase(
                    new IcWhen([new WhenCondition<IcFactValue>.Present("ic-count", binding.Mark)]), declaration.LayoutId)])],
            };
            catalog = catalog with { Ics = catalog.Ics.SetItem(ic.SourcePath, ic with { Bindings = ic.Bindings.SetItem(binding.Id, binding) }) };
            ImmutableDictionary<string, IcFactValue> request = ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(3));
            _ = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                catalog, row.Publication.Axes.IcId, declaration.BindingId, declaration.Facts.SetItems(request)));

            IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(IcRuleSelector.SelectPublished(
                catalog, row, declaration, request)).Error;

            Assert.Equal(new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1, declaration.SourcePath), "profile.v2.selection.stale"), error);
        }
    }

    private static IcPublishedRoute[] OrdinaryCascadeRows(IcRuleCatalog catalog)
    {
        return [.. catalog.PublishedRoutes.Where(static row => row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            row.DynamicPublication is { CompositeProfileId: null } && row.Profiles.Length == 1 &&
            IcRuleSelector.ParseInteger(row.Publication.Selections[0].Facts["ic-count"]) > 1)];
    }
}
