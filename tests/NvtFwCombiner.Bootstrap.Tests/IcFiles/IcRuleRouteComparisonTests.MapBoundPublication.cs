// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the complete map-bound publication and AB declaration entry points.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Uses the existing canonical classification for every map-bound route.</summary>
    public static TheoryData<string> CanonicalMapBoundRoutes()
    {
        TheoryData<string> cases = [];
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes.Where(static route =>
            (route.Identity.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge) &&
            CanonicalDynamicRouteInventory.IsDynamic(route.Identity)))
        {
            cases.Add(route.Identity.RouteId);
        }
        return cases;
    }

    /// <summary>Compiles every declared Standard map and each explicitly declared common AB map.</summary>
    public static TheoryData<string, int> CanonicalMapBoundCompilationSelections()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, int> cases = [];
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes.Where(static route =>
            (route.Identity.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge) &&
            CanonicalDynamicRouteInventory.IsDynamic(route.Identity)))
        {
            IcPublishedRoute row = catalog.PublishedRoutes.First(row => row.RouteId == route.Identity.RouteId);
            for (int index = 0; index < row.Publication.Selections.Length; index++)
            {
                IcCatalogSelectionDeclaration declaration = row.Publication.Selections[index];
                IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog,
                    route.Identity.IcId, declaration.BindingId, declaration.Facts)).Value;
                string map = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(route.Identity, selection);
                if (route.Identity.WorkflowId != ExperienceIds.AbMerge || IcBuiltInFirmwarePublication.MatchesDeclaredCommonAbFormat(selection, map))
                {
                    cases.Add(route.Identity.RouteId, index);
                }
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Publication census includes exactly the fourteen formerly unavailable map-bound routes.</summary>
        [Fact]
        public void DynamicPublicationIncludesAllMapBoundRoutes()
        {
            Assert.Equal(86, CanonicalDynamicPublicationRoutes().Count);
            Assert.Equal(14, CanonicalMapBoundRoutes().Count);
            Assert.Equal(27, CanonicalMapBoundCompilationSelections().Count);
        }

        /// <summary>AB authoring returns the same unresolved inputs and primary references as V2.</summary>
        [Theory]
        [InlineData("NT51919", "selector-free", "nt51919-ab-merge-512k")]
        [InlineData("NT51929", "selector-free", "nt51929-ab-merge-512k")]
        [InlineData("NT51932", "selector-free", "nt51932-ab-merge-512k")]
        [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps")]
        [InlineData("NT51950", "2-plus-ic", "nt51950-ab-cascade-maps")]
        [InlineData("NT51951", "selector-free", "nt51951-ab-merge-1024k")]
        public void MapBoundAbAuthoringRetainsCompleteDeclarations(string icId, string count, string mapVariant)
        {
            CapabilityRouteIdentity identity = new(icId, ExperienceIds.AbMerge, count, mapVariant);
            BuiltInV2DynamicCompilationAdapter expectedCompiler = new();
            ICanonicalDynamicCompilationAdapter actualCompiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            Assert.True(expectedCompiler.TryGetAbAuthoringDefinition(identity, out CanonicalAbAuthoringDefinition? expected,
                out IReadOnlyList<CompositionIssue> expectedIssues));
            Assert.True(actualCompiler.TryGetAbAuthoringDefinition(identity, out CanonicalAbAuthoringDefinition? actual,
                out IReadOnlyList<CompositionIssue> actualIssues));

            Assert.Empty(expectedIssues);
            Assert.Empty(actualIssues);
            Assert.NotNull(expected);
            Assert.NotNull(actual);
            Assert.Equal(expected.ProfileId, actual.ProfileId);
            Assert.Equal(expected.ProfileVersion, actual.ProfileVersion);
            Assert.Equal(Comparison.Products.LoadIcUnitHash(icId), actual.BundleContentHash);
            Assert.Equal(expected.InputBindings, actual.InputBindings.Where(static binding => binding.SlotId != "ldc-input"));
            Assert.Empty(expected.UnofferedAuxiliaryGroupMemberSlotIds);
            string[] unofferedMembers = [];
            Assert.Equal(unofferedMembers, actual.UnofferedAuxiliaryGroupMemberSlotIds);
            Assert.Equal(expected.TpAInputBinding, actual.TpAInputBinding);
            Assert.Equal(expected.TpBInputBinding, actual.TpBInputBinding);
            Assert.Equal(expected.SelectionGroupMemberSlotIds, actual.SelectionGroupMemberSlotIds.Where(static slot => slot != "ldc-input"));
            Assert.Equal(expected.Family.FamilyId, actual.Family.FamilyId);
            Assert.Equal(expected.Family.FamilyVersion, actual.Family.FamilyVersion);
            Assert.Null(IcContractStructuralComparer.FirstDifference(expected.Family.AbFormatPolicy, actual.Family.AbFormatPolicy, "AbFormatPolicy"));
        }

        /// <summary>Real adapter compilation reaches the common IC compiler instead of the static refusal path.</summary>
        [Theory]
        [MemberData(nameof(CanonicalMapBoundCompilationSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void EveryMapBoundRouteCompilesThroughDynamicAdapter(string routeId, int selectionIndex)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == routeId).Identity;
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(route => route.RouteId == routeId);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[selectionIndex];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(Comparison.Products.Catalog,
                identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            if (identity.IcId == "NT51951" && selection.Plan.Kind == ExperienceIds.StandardMerge && selection.Facts.ContainsKey("ldc-input"))
            {
                _ = Comparison.CompileIndependentPublishedLdc(identity, selection);
                return;
            }
            if (identity.IcId == "NT51951" && selection.Plan.Kind == ExperienceIds.AbMerge && selection.Facts.ContainsKey("ldc-input"))
            {
                _ = Comparison.CompareIndependentAbLdcTemplate(selection,
                    Comparison.LdcCase(LdcAbLayout, true, selection.Facts.ContainsKey("dp-ab-input")).Request);
                return;
            }
            (CompiledComposition expected, FirmwareArtifactPayload[] captures) = Comparison.MapBoundCompilationCase(identity, selection);
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical = expected.V2Details.Provenance.ResolvedMap;
            string[] slots = [.. expected.V2Details.InputContract.Slots.Select(static slot => slot.SlotId)];
            ICanonicalDynamicCompilationAdapter compiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();
            BuiltInV2DynamicCompilationAdapter v2 = new();
            v2.Compile(identity, physical.CapacityBytes, captures, slots, out CompiledComposition? v2Composition,
                out MetadataPlanDefinition? v2Metadata,
                out IReadOnlyList<CompositionIssue> v2Issues, physical.TopologySelection);
            Assert.Empty(v2Issues);
            Assert.NotNull(v2Composition);
            Assert.NotNull(v2Metadata);

            compiler.Compile(identity, physical.CapacityBytes, captures, slots,
                out CompiledComposition? actual, out MetadataPlanDefinition? metadata,
                out IReadOnlyList<CompositionIssue> issues, physical.TopologySelection);

            Assert.Empty(issues);
            Assert.NotNull(actual);
            Assert.NotNull(metadata);
            bool overlay = NeutralPlanComparison.StandardOverlayCapacity(identity.RouteId) is not null;
            if (overlay)
            {
                NeutralPlanComparison.AssertStandardOverlayPlan(expected.Plan, actual.Plan);
            }
            else
            {
                Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            }
            bool exclusive = actual.Plan.OrderedOperations[0].Kind == CompositionOperationKind.ExclusiveMerge;
            IEnumerable<string> reasons = exclusive ? ["Exclusive merge of all selected immutable inputs at their own addresses."]
                : expected.Plan.OrderedOperations.Select(static operation => operation.Reason);
            IEnumerable<int> sequences = exclusive ? [100]
                : expected.Plan.OrderedOperations.Select(static operation => operation.Sequence);
            Assert.Equal(reasons, actual.Plan.OrderedOperations.Select(static operation => operation.Reason));
            Assert.Equal(sequences, actual.Plan.OrderedOperations.Select(static operation => operation.Sequence));
            Comparison.AssertMapBoundContracts(identity, v2Composition, actual, v2Metadata, metadata);
            Assert.Equal(Comparison.Products.LoadIcUnitHash(identity.IcId), actual.V2Details.Provenance.DefinitionContentHash);
            Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract.ValidateCompilation(identity, actual, metadata, null);
        }
    }

    private static FirmwareArtifactPayload[] MapBoundResolutionArtifacts(FirmwareFamilyResolutionDefinition family,
        FirmwareImageMap map, IcRuleSelection selection)
    {
        if (family.CommonFirmwareVersionArtifactBindingId is not { } artifact)
        {
            return [];
        }
        Assert.True(TryBuildReference(family, map, checked((int)map.CapacityBytes), selection.Facts,
            out byte[] bytes, out string blocker, artifact), blocker);
        return [new FirmwareArtifactPayload(artifact, bytes)];
    }
}
