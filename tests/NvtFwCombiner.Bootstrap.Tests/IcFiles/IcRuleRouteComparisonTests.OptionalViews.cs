// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects fixed optional-input state and exact publication fingerprints.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs explicit optional-input selection through the shared fixture.</summary>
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
            CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource)
                .CompileMapBoundPublication(identity, null, [], null, mapId, null, declarationOnly: true).Require();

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
            CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource)
                .CompileMapBoundPublication(identity, null, [], null, mapId, null, declarationOnly: true).Require();

            Assert.Contains(actual.Composition.V2Details.InputContract.Slots, static slot => slot.SlotId == "dp-ab-input");
        }
    }
}
