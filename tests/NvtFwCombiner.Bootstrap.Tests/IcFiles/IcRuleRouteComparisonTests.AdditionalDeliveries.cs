// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Distinguishes a declared empty AB delivery set from missing required geometry.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>Partial AB declarations materialize the same empty delivery set as V2.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks")]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks")]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks")]
        public void DeclaredEmptyAdditionalDeliveriesMatchV2(string ic, string layout)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            (IcRuleCatalog _, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            CompiledComposition expected = Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), rule,
                checked((int)rule.Layout.Size.Length!.Value));

            CompiledComposition actual = Assert.IsType<IcFileResult<CompiledComposition>.Success>(
                Comparison.ProjectAbDeliveryComposition(ic, layout)).Value;

            Assert.Empty(expected.V2Details.AdditionalDeliveries);
            Assert.Empty(actual.V2Details.AdditionalDeliveries);
        }

        /// <summary>Requiring an A-bank delivery still refuses a map without its declared geometry.</summary>
        [Fact]
        public void RequiredAdditionalDeliveryWithoutGeometryFailsClosed()
        {
            IcFileResult<CompiledComposition> result = Comparison.ProjectAbDeliveryComposition(
                "NT51950", "nt51950-ab-merge-512k-ab-merge-banks", requireDelivery: true);

            IcFileError error = Assert.IsType<IcFileResult<CompiledComposition>.Failure>(result).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
            Assert.Equal("Profile.Ab/AdditionalDeliveries", error.Subject);
        }
    }

    private IcFileResult<CompiledComposition> ProjectAbDeliveryComposition(string ic, string layout, bool requireDelivery = false)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule) = EnvelopeSelection(ic, layout);
        (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        IcCatalogSelectionDeclaration declaration = DynamicDeclaration(identity, rule);
        IcPublishedProfile profile = catalog.PublishedRoutes.First(row => row.RouteId == route.RouteId).Profiles[0];
        rule = requireDelivery ? rule with { Layout = rule.Layout with { AdditionalDeliveryKinds = default } } : rule;
        IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, rule, request)).Value;
        string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, rule);

        return IcContractProjector.ProjectDynamicComposition(catalog, rule, compiled,
            products.DynamicSource.Compilation.ReadRuntimeIdentity(identity, declaration).Require(), profile, mapId, request.Inputs);
    }
}
