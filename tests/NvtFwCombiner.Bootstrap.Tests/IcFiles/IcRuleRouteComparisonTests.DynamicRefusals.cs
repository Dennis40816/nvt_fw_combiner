// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves canonical refusal codes before materialization or metadata admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {

        /// <summary>A foreign declaration remains stale even when its other selection fields match.</summary>
        [Fact]
        public void ForeignDeclarationKeepsSelectionStaleCode()
        {
            (CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long _) = Comparison.DynamicRefusalCase(ExperienceIds.CtrlRamReplace);
            IcRuleCompileRequest request = new([], [], []);

            BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileDynamicRequest(identity, declaration with { SourcePath = "ic/foreign.yaml" }, request)).Refusal;

            Assert.Equal("Dynamic.ExactPublishedSelection", actual.Fact);
            Assert.Equal("profile.v2.selection.stale", Assert.Single(actual.CompilationIssues).Code);
        }

        /// <summary>An IC logical contract cannot replace its required family declaration with a binding string.</summary>
        [Fact]
        public void MissingLogicalFamilyHasTypedRefusalCode()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            long capacity = checked((long)Assert.IsType<IcFileResult<ulong>.Success>(HexRangeParser.ParseUnsigned(
                declaration.Facts["setting.requested-output-length"].Text, new SourceMark(1, 1))).Value);
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(capacity),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)],
                [GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))]);
            CompiledComposition composition = Comparison.Products.DynamicSource.Compilation.CompileLogicalOutput(identity, declaration, request).Require();
            CanonicalCapabilityCompilationContract contract = new(composition.V2Details.ProfileId, composition.V2Details.ProfileVersion,
                composition.V2Details.Provenance.DefinitionContentHash, ["generic"], CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
                ["family:synthetic-family"], allowsLogicalOutput: true)
            {
                IcSourceTree = composition.V2Details.Provenance.IcIdentity?.Receipt.Tree,
            };

            CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
                contract.ValidateCompilation(identity, composition, MetadataPlanDefinition.Empty, null));

            Assert.Equal("capability.logical-family-binding.missing", refusal.Code);
        }
    }

    private (CapabilityRouteIdentity Identity, IcCatalogSelectionDeclaration Declaration, long Capacity) DynamicRefusalCase(string workflow)
    {
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(route => route.Publication.Axes.WorkflowId == workflow && route.Profiles.Length == 1);
        CapabilityRouteIdentity identity = products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        long capacity = products.Catalog.Ics[declaration.SourcePath].Layouts[declaration.LayoutId].Size.Length ??
            throw new InvalidOperationException("The refusal case must declare its physical capacity.");
        return (identity, declaration, capacity);
    }

}
