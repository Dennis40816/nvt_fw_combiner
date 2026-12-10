// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete access contracts independently of source capability identity.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>An exact declaration map retains its own optional inputs instead of using the function-open default.</summary>
        [Theory]
        [InlineData("nt51928-standard-merge-256k", false)]
        [InlineData("nt51928-standard-merge-512k", true)]
        public void ExactMapDeclarationRetainsItsSelectedInputs(string mapId, bool includesLdc)
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route =>
                route.Publication.Axes.IcId == "NT51928" && route.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(row.RouteId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections, item => item.LayoutId == mapId);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            CompiledComposition expected = Comparison.CompileSelectedStandard(identity, selection);

            CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource)
                .CompileMapBoundPublication(identity, null, [], null, mapId, null, declarationOnly: true).Require();

            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Composition.Plan));
            Assert.Equal(mapId, actual.Composition.V2Details.Provenance.PhysicalContext.MapId);
            Assert.Equal(includesLdc, actual.Composition.V2Details.InputContract.Slots.Any(static slot => slot.SlotId == "ldc-input"));
        }

        /// <summary>An explicit AB map still defaults to Normal DP when both optional-input states share that map.</summary>
        [Theory]
        [MemberData(nameof(OptionalInputSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void ExactAbMapDeclarationRetainsNormalDpDefault(string routeId, int selectionIndex)
        {
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(route => route.RouteId == routeId);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[selectionIndex];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, selection);
            IcCatalogSelectionDeclaration normal = Assert.Single(row.Publication.Selections, item =>
                item.BindingId == declaration.BindingId && item.Facts.ContainsKey("dp-ab-input") && !item.Facts.ContainsKey("ldc-input"));
            IcRuleSelection normalSelection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, normal.BindingId, normal.Facts)).Value;
            CompiledComposition expected = Comparison.CompileSelectedAb(identity, normalSelection);

            CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource)
                .CompileMapBoundPublication(identity, null, [], null, mapId, null, declarationOnly: true).Require();

            if (normalSelection.Plan.Initial.Length is { FurthestPlacementEnd: true })
            {
                Comparison.AssertDeclaredNativeAbPlan(normalSelection, expected.Plan, actual.Composition);
            }
            else
            {
                Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Composition.Plan));
            }
            Assert.Contains(actual.Composition.V2Details.InputContract.Slots, static slot => slot.SlotId == "dp-ab-input");
        }

        /// <summary>Present and absent map inputs retain exactly the V2 access requirements and physical views.</summary>
        [Theory]
        [MemberData(nameof(CanonicalMapBoundCompilationSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void MapBoundInputSelectionRetainsCompleteAccessContract(string routeId, int selectionIndex)
        {
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            IcCatalogSelectionDeclaration declaration = Comparison.Products.Catalog.PublishedRoutes.First(row => row.RouteId == routeId)
                .Publication.Selections[selectionIndex];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            (CompiledComposition expected, FirmwareArtifactPayload[] captures) = Comparison.MapBoundCompilationCase(identity, selection);
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical = expected.V2Details.Provenance.ResolvedMap;
            string[] slots = [.. expected.V2Details.InputContract.Slots.Select(static slot => slot.SlotId)];

            Comparison.Products.DynamicSource.CreateDynamicCompiler().Require().Compile(identity, physical.CapacityBytes, captures, slots,
                out CompiledComposition? actual, out _, out IReadOnlyList<CompositionIssue> issues, physical.TopologySelection);

            Assert.Empty(issues);
            Assert.NotNull(actual);
            CompiledRegionAccessContract expectedAccess = expected.V2Details.RegionAccessContract;
            if (selection.Plan.Initial.Length is { FurthestPlacementEnd: true })
            {
                // Native full-file DP/output extents are opaque envelopes. Fixed
                // physical slices and every access requirement remain unchanged.
                expectedAccess = NativeAbAccess(expectedAccess);
            }
            Assert.Null(IcContractStructuralComparer.FirstDifference(expectedAccess,
                actual.V2Details.RegionAccessContract, "RegionAccessContract"));
        }
    }
}
