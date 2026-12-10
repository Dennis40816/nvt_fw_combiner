// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Rejects contradictory map-bound declarations without a V2 fallback.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>A contract cannot publish from an empty set of selections.</summary>
        [Fact]
        public void MapBoundPublicationRejectsMissingSelection()
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] _, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51925");

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                Comparison.Products.DynamicSource.ProjectMapBoundPublication(identity, row.Profiles[0], [], family, Comparison.Products.LoadIcUnitHash(identity.IcId))).Refusal;

            Assert.Equal("Dynamic.MapBound.Selections", refusal.Fact);
        }

        /// <summary>A map-bound request cannot borrow a selection from another source.</summary>
        [Fact]
        public void MapBoundCompilationRejectsForeignSelection()
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] _, FirmwareFamilyResolutionDefinition _) =
                Comparison.MapBoundPublicationCase("NT51925");
            IcCatalogSelectionDeclaration foreign = row.Publication.Selections[0] with { SourcePath = "ic/foreign.yaml" };

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.CompileDynamicRequest(identity, foreign, new IcRuleCompileRequest([], [], []))).Refusal;

            Assert.Equal("Dynamic.ExactPublishedSelection", refusal.Fact);
            Assert.Equal("profile.v2.selection.stale", Assert.Single(refusal.CompilationIssues).Code);
        }

        /// <summary>Neither a missing map nor a foreign extra map can shrink or expand the closed route set.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MapBoundPublicationRejectsMissingOrExtraMap(bool extra)
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] selections, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51925");
            IcRuleSelection[] foreign = Comparison.MapBoundPublicationCase("NT51928").Selections;
            IcRuleSelection[] changed = extra ? [.. selections, foreign[0]] : [selections[0]];

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                Comparison.Products.DynamicSource.ProjectMapBoundPublication(identity, row.Profiles[0], changed, family, Comparison.Products.LoadIcUnitHash(identity.IcId))).Refusal;

            Assert.Equal("Dynamic.MapBound.ClosedMapSet", refusal.Fact);
        }

        /// <summary>Complete group definitions must agree even when a member is not applicable on one map.</summary>
        [Fact]
        public void MapBoundPublicationRejectsGroupDrift()
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] selections, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51928");
            IcViewContract contract = Assert.IsType<IcViewContract>(selections[1].Contract);
            IcRuleSelection[] changed = [selections[0], selections[1] with { Contract = contract with { Groups = [] } }];

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                Comparison.Products.DynamicSource.ProjectMapBoundPublication(identity, row.Profiles[0], changed, family, Comparison.Products.LoadIcUnitHash(identity.IcId))).Refusal;

            Assert.Equal("Dynamic.MapBound.SelectionBindings", refusal.Fact);
        }

        /// <summary>Maps that format to the same count axis must still have one coherent topology requirement.</summary>
        [Fact]
        public void MapBoundPublicationRejectsMixedTopology()
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] selections, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51928");
            identity = new CapabilityRouteIdentity(identity.IcId, identity.WorkflowId, "1-ic", identity.MapVariant);
            IcPublishedProfile profile = row.Profiles[0] with { IcNumberInputMode = IcNumberInputMode.SingleSelector };
            FirmwareImageMap original = family.ImageMaps.First(map => map.MapId ==
                IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, selections[1]));
            FirmwareMapApplicability applicability = new(original.Applicability.MemberIds, original.Applicability.ModeIds,
                TopologyRequirement.RequireSingleChip(), original.CapacityBytes,
                original.Applicability.CommonFirmwareCategoryIds, original.Applicability.MetadataPredicates,
                original.Applicability.CommonFirmwareVersionFrom);
            FirmwareImageMap changed = new(original.MapId, original.AddressSpaceId, applicability, original.CoveragePolicy,
                RebindFacts(original.RegionSetBindings, applicability), RebindFacts(original.MetadataSetBindings, applicability),
                original.EvidenceRefs);
            FirmwareFamilyResolutionDefinition mixed = new(family.FamilyId, family.FamilyVersion, family.FamilyContentHash,
                family.ImageMaps.Select(map => map.MapId == changed.MapId ? changed : map), family.MetadataSets,
                family.CapabilityBindings, family.FamilyRelationships, family.AbFormatPolicy);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                Comparison.Products.DynamicSource.ProjectMapBoundPublication(identity, profile, selections, mixed, Comparison.Products.LoadIcUnitHash(identity.IcId))).Refusal;

            Assert.Equal("Dynamic.MapBound.MixedTopology", refusal.Fact);
        }

        /// <summary>A compiled route cannot be admitted by a different profile identity or version.</summary>
        [Theory]
        [InlineData("foreign-profile", "0.4.0")]
        [InlineData("nt51919-ab-merge-alias", "99.0.0")]
        public void MapBoundCompilationRejectsWrongProfileOrVersion(string profileId, string version)
        {
            CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.AbMerge, "selector-free", "nt51919-ab-merge-512k");
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();
            CanonicalCompiledRoute product = new IcBuiltInFirmwareRouteCompilation(Comparison.Products.DynamicSource)
                .CompileMapBoundPublication(identity, null, [], null, null, null, declarationOnly: true).Require();
            CanonicalCapabilityCompilationContract original = publication.CompilationContract;
            CanonicalCapabilityCompilationContract changed = new(profileId, version, original.TrustedDefinitionSha256,
                original.AllowedMapVariantIds, original.CompilerSemanticId, original.SemanticBindingIds)
            {
                IcSourceTree = original.IcSourceTree,
            };

            _ = Assert.Throws<ArgumentException>(() => changed.ValidateCompilation(identity, product.Composition, product.MetadataPlan, null));
        }

        /// <summary>A requested topology cannot override the single-chip AB publication.</summary>
        [Fact]
        public void MapBoundRuntimeRejectsContradictingTopology()
        {
            CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.AbMerge, "1-ic", "nt51950-ab-merge-maps");
            ICanonicalDynamicCompilationAdapter compiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            compiler.Compile(identity, 0x80000, [], ["dp-ab-input", "tp-a-input", "tp-b-input"],
                out CompiledComposition? composition, out NvtFwCombiner.Application.Metadata.MetadataPlanDefinition? metadata,
                out IReadOnlyList<CompositionIssue> issues, new TopologySelection(2, "2 IC", TopologySelectionSource.Requested, "ic-count"));

            Assert.Null(composition);
            Assert.Null(metadata);
            Assert.NotEmpty(issues);
        }

        /// <summary>Foreign input slots cannot enter the AB compiler through an otherwise valid route.</summary>
        [Fact]
        public void MapBoundRuntimeRejectsForeignInputSelection()
        {
            CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.AbMerge, "selector-free", "nt51919-ab-merge-512k");
            ICanonicalDynamicCompilationAdapter compiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            compiler.Compile(identity, 0x80000, [], ["foreign-input"],
                out CompiledComposition? composition, out NvtFwCombiner.Application.Metadata.MetadataPlanDefinition? metadata,
                out IReadOnlyList<CompositionIssue> issues);

            Assert.Null(composition);
            Assert.Null(metadata);
            Assert.Equal("profile.v2.plan.input-selection-invalid", Assert.Single(issues).Code);
        }

        /// <summary>Null and explicit Normal requests both keep the original present-DP plan.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MapBoundRuntimeRetainsNormalDpDefault(bool explicitSelection)
        {
            CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.AbMerge, "selector-free", "nt51919-ab-merge-512k");
            ICanonicalDynamicCompilationAdapter compiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();
            string[]? slots = explicitSelection ? ["dp-ab-input", "tp-a-input", "tp-b-input"] : null;
            BuiltInV2DynamicCompilationAdapter v2 = new();
            v2.Compile(identity, 0x80000, [], slots, out CompiledComposition? expected, out _, out IReadOnlyList<CompositionIssue> expectedIssues);

            compiler.Compile(identity, 0x80000, [], slots,
                out CompiledComposition? composition, out NvtFwCombiner.Application.Metadata.MetadataPlanDefinition? metadata,
                out IReadOnlyList<CompositionIssue> issues);

            Assert.Empty(expectedIssues);
            Assert.Empty(issues);
            Assert.NotNull(expected);
            Assert.NotNull(composition);
            Assert.NotNull(metadata);
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, composition.Plan));
            Assert.Contains(composition.V2Details.InputContract.Slots, static slot => slot.SlotId == "dp-ab-input");
        }
    }

    // A map only admits facts of its own scope, so a changed topology needs rebound facts.
    private static FirmwareMapFactBinding<TFact>[] RebindFacts<TFact>(IReadOnlyList<FirmwareMapFactBinding<TFact>> bindings,
        FirmwareMapApplicability applicability)
        where TFact : class, IFirmwareMapFact
    {
        FirmwareFactApplicability scope = FirmwareFactApplicability.FromMap(applicability);
        return [.. bindings.Select(binding => new FirmwareMapFactBinding<TFact>(scope, new FirmwareFactProvenance(
            binding.EffectiveKey, binding.Value, binding.Provenance.AliasChain.Select(hop => new FirmwareFactAliasHop(
                hop.AliasId, hop.TargetKey, hop.SourceKey, scope, hop.Reason, hop.EvidenceRefs)))))];
    }

    private (CapabilityRouteIdentity Identity, IcPublishedRoute Row, IcRuleSelection[] Selections,
        FirmwareFamilyResolutionDefinition Family) MapBoundPublicationCase(string icId, string workflowId = ExperienceIds.StandardMerge)
    {
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(route => route.Publication.Axes.IcId == icId &&
            route.Publication.Axes.WorkflowId == workflowId);
        CapabilityRouteIdentity identity = products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
        IcRuleSelection[] selections = [.. row.Publication.Selections.Select(declaration =>
            Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(products.Catalog, icId,
                declaration.BindingId, declaration.Facts)).Value)];
        IcMetadataViewSource source = Assert.IsType<IcMetadataViewSource>(row.Profiles[0].MetadataPlan[0].Source);
        FirmwareFamilyResolutionDefinition family = products.DynamicSource.ReadMetadataFamilies().Require().First(item =>
            item.Family.FamilyId == source.FamilyId && item.Family.FamilyVersion == source.FamilyVersion &&
            item.Declaration.SourceContentHash == source.ContentHash).Family;
        return (identity, row, selections, family);
    }

    // The retired Desay binding was the only catalog selection without the optional LDC group.
    // This copy takes the IC file's base contract and declares LDC absent, as that binding did.
    private IcRuleSelection WithoutOptionalLdc(IcRuleSelection selection)
    {
        IcViewContract narrow = products.Catalog.Rules[selection.Binding.RuleId].Contracts["nt51951-ab-merge"];
        Assert.DoesNotContain(narrow.Groups, static group => group.Definition.GroupId == "ldc-selection");
        return selection with
        {
            Binding = selection.Binding with
            {
                Variants = [.. selection.Binding.Variants.Select(variant => variant with
                {
                    Cases = [.. variant.Cases.Select(item => item with
                    {
                        When = new IcWhen([.. item.When.Conditions,
                            new WhenCondition<IcFactValue>.Absent("ldc-input", selection.Binding.Mark)]),
                    })],
                })],
            },
            Contract = narrow,
        };
    }
}
