// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the source producer rather than treating plan equality as complete composition parity.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {

        /// <summary>Changing a request-owned initializer cannot reuse the canonical executable-plan pin.</summary>
        [Theory]
        [InlineData(8, 0x00)]
        [InlineData(4, 0xA5)]
        [InlineData(4, 0xFF)]
        public void ChangedLogicalPlanCannotReuseCanonicalBinding(int capacity, byte fillByte)
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(capacity, fillByte),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping]);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileLogicalOutput(identity, declaration, request)).Refusal;

            Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
                Assert.IsType<IcPublishedPlanRefusal>(refusal.PlanBindingRefusal).Kind);
        }

        /// <summary>A declaration from another source cannot be admitted through a matching route name.</summary>
        [Fact]
        public void ForeignLogicalDeclarationIsRefusedBeforeCompilation()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
            IcCatalogSelectionDeclaration foreign = Assert.Single(row.Publication.Selections) with { SourcePath = "ic/foreign.yaml" };
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(4),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)],
                [GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))]);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileLogicalOutput(identity, foreign, request)).Refusal;

            Assert.Equal("Dynamic.ExactPublishedSelection", refusal.Fact);
        }
    }

}
