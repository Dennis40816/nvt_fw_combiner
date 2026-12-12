// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves canonical refusal codes before materialization or metadata admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>A foreign captured reference has the same refusal code as the independent V2 entry point.</summary>
        [Fact]
        public void ChangedReferenceCaptureUsesV2RefusalCode()
        {
            (CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long capacity) = Comparison.DynamicRefusalCase(ExperienceIds.CtrlRamReplace);
            V2RuntimeReferenceReplaceCompileRequest request = new([new V2ExplicitMappingInputBinding("reference-base", "reference-base", capacity)], []);
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("foreign-reference", new byte[checked((int)capacity)])];

            Comparison.AssertCtrlRamRefusalMatchesV2(identity, declaration, request, captures, "profile.v2.runtime-reference-replace.resolution-artifact-invalid");
        }

        /// <summary>A request without its reference binding retains the V2 length-selection refusal.</summary>
        [Fact]
        public void MissingReferenceBindingUsesV2RefusalCode()
        {
            (CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long _) = Comparison.DynamicRefusalCase(ExperienceIds.CtrlRamReplace);
            V2RuntimeReferenceReplaceCompileRequest request = new([new V2ExplicitMappingInputBinding("source-1", "source", 2)], []);

            Comparison.AssertCtrlRamRefusalMatchesV2(identity, declaration, request, [], "profile.v2.runtime-reference-replace.reference-length-invalid");
        }

        /// <summary>General Replace cannot adopt a topology request that V2 refuses.</summary>
        [Fact]
        public void WrongGeneralTopologyUsesV2RefusalCode()
        {
            (CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long capacity) = Comparison.DynamicRefusalCase(ExperienceIds.GeneralReplace);
            GeneralReplaceV2Registration registration = BuiltInV2RegistrationRegistry.GeneralReplaceByIc[identity.IcId];
            V2RuntimeReferenceReplaceCompileRequest request = new([new V2ExplicitMappingInputBinding(
                GeneralReplaceV2Registration.ReferenceAddressSpaceId, registration.ReferenceSlotId, capacity)], []);
            TopologySelection topology = new(2, "two", TopologySelectionSource.Requested, "ic-count");
            V2CompositionPlanCompileResult expected = registration.Bundle.CompileRuntimeReferenceReplace(registration.ProfileId,
                registration.ProfileVersion, identity.IcId, identity.WorkflowId, topology, request);

            BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(identity, declaration, [], request, topology)).Refusal;

            Assert.Equal("profile.v2.runtime-reference-replace.topology-not-admitted", Assert.Single(expected.Issues).Code);
            Assert.Equal(Assert.Single(expected.Issues).Code, Assert.Single(actual.CompilationIssues).Code);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.CompilationIssues, "CompilationIssues"));
        }

        /// <summary>An unsupported General capacity retains the V2 map-selection refusal.</summary>
        [Fact]
        public void WrongGeneralCapacityUsesV2RefusalCode()
        {
            (CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, long capacity) = Comparison.DynamicRefusalCase(ExperienceIds.GeneralReplace);
            V2CompositionPlanCompileResult expected = Comparison.CompileGeneralReplaceProduct(identity.IcId, capacity + 1, [], []);

            BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileGeneralReplace(identity, declaration, capacity + 1, [], [])).Refusal;

            Assert.Equal("profile.v2.compile.map-selection-invalid", Assert.Single(expected.Issues).Code);
            Assert.Equal(Assert.Single(expected.Issues).Code, Assert.Single(actual.CompilationIssues).Code);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.CompilationIssues, "CompilationIssues"));
        }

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
                IcSourceTree = composition.V2Details.Provenance.IcIdentity?.Tree,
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

    private void AssertCtrlRamRefusalMatchesV2(CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration,
        V2RuntimeReferenceReplaceCompileRequest request, FirmwareArtifactPayload[] captures, string code)
    {
        CanonicalCtrlRamDefinition definition = products.FindCtrlRamDefinition(identity) ?? throw new InvalidOperationException("No canonical CtrlRAM definition.");
        TopologySelection topology = new(checked((int)IcRuleSelector.ParseInteger(declaration.Facts["ic-count"])),
            declaration.Facts["ic-count"].Text, TopologySelectionSource.Requested, "ic-count");
        V2CompositionPlanCompileResult expected = BuiltInV2BundleRegistry.All[definition.Route.BundleId].CompileRuntimeReferenceReplace(
            definition.Route.ProfileId, definition.Route.ProfileVersion, identity.IcId, identity.WorkflowId, topology, captures, request);
        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            products.DynamicSource.Compilation.CompileRuntimeReferenceReplace(identity, declaration, captures, request, topology)).Refusal;
        Assert.Equal(code, Assert.Single(expected.Issues).Code);
        Assert.Equal(Assert.Single(expected.Issues).Code, Assert.Single(actual.CompilationIssues).Code);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.CompilationIssues, "CompilationIssues"));
    }
}
