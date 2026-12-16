// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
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

        /// <summary>Requiring an A-bank delivery still refuses a map without its declared geometry.</summary>
        [Fact]
        public void RequiredAdditionalDeliveryWithoutGeometryFailsClosed()
        {
            IcFileResult<CompiledComposition> result = Comparison.ProjectAbDeliveryComposition(
                "NT51950", "nt51950-ab-merge-512k-ab-merge-banks", additionalDeliveryKinds: default);

            IcFileError error = Assert.IsType<IcFileResult<CompiledComposition>.Failure>(result).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
            Assert.Equal("Profile.Ab/AdditionalDeliveries", error.Subject);
        }

        /// <summary>In-memory opt-in compiles the complete declared A bank without enabling any IC file.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x40000)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x80000)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x80000)]
        public void ExplicitAdditionalDeliveryUsesNamedBank(string ic, string layout, long length)
        {
            IcFileResult<CompiledComposition> result = Comparison.ProjectAbDeliveryComposition(
                ic, layout, additionalDeliveryKinds: [CompiledAdditionalDelivery.AbAFlashCodeKind]);

            CompiledComposition composition = Assert.IsType<IcFileResult<CompiledComposition>.Success>(result).Value;
            CompiledAdditionalDelivery delivery = Assert.Single(composition.V2Details.AdditionalDeliveries);

            Assert.Equal(new ByteRange(0, length), delivery.SourceRange);
            Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, delivery.Kind);
        }
    }

    private IcFileResult<CompiledComposition> ProjectAbDeliveryComposition(
        string ic, string layout, ImmutableArray<string> additionalDeliveryKinds)
    {
        (IcRuleCatalog catalog, IcRuleSelection rule) = EnvelopeSelection(ic, layout);
        (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
        CapabilityRouteIdentity identity = RouteIdentity(route.RouteId);
        IcCatalogSelectionDeclaration declaration = DynamicDeclaration(identity, rule);
        IcPublishedProfile profile = catalog.PublishedRoutes.First(row => row.RouteId == route.RouteId).Profiles[0];
        rule = rule with { Layout = rule.Layout with { AdditionalDeliveryKinds = additionalDeliveryKinds } };
        IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, rule, request)).Value;
        string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, rule);

        return IcContractProjector.ProjectDynamicComposition(catalog, rule, compiled,
            products.DynamicSource.Compilation.ReadRuntimeIdentity(identity, declaration).Require(), profile, mapId, request.Inputs);
    }
}
