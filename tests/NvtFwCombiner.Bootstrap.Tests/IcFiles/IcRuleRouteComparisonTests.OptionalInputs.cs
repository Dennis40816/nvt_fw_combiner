// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects published optional-input states and their V2 defaults.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets exactly the six AB Merge Dummy DP states.</summary>
    public static TheoryData<string, int> OptionalInputSelections()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, int> rows = [];
        foreach (IcPublishedRoute row in catalog.PublishedRoutes)
        {
            for (int index = 0; index < row.Publication.Selections.Length; index++)
            {
                IcCatalogSelectionDeclaration selection = row.Publication.Selections[index];
                if (row.Publication.Axes.WorkflowId == ExperienceIds.AbMerge && !selection.Facts.ContainsKey("dp-ab-input"))
                {
                    rows.Add(row.RouteId, index);
                }
            }
        }
        Assert.Equal(6, rows.Count);
        return rows;
    }

    /// <summary>Every optional-input state refuses an empty pin and the different present-input pin.</summary>
    [Theory]
    [MemberData(nameof(OptionalInputSelections))]
    public void OptionalInputPlanCannotBorrowPresentPinOrUseEmptyPin(string routeId, int selectionIndex)
    {
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(row => row.RouteId == routeId);
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[selectionIndex];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        CompiledComposition v2 = CompileSelectedAb(identity, selection);
        IcRuleCompileRequest request = new(
            [.. v2.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [],
            IcBuiltInFirmwareRouteCompilation.ResolveMapBoundProcessors(products.Catalog, selection));
        IcCatalogSelectionDeclaration empty = declaration with { V2PlanFingerprint = string.Empty };
        IcPublishedRoute emptyRow = row with { Publication = row.Publication with { Selections = [empty] } };
        IcCatalogSelectionDeclaration wrong = declaration with
        {
            V2PlanFingerprint = row.Publication.Selections.First(present => present.BindingId == declaration.BindingId &&
                present.Facts.ContainsKey("dp-ab-input")).V2PlanFingerprint,
        };
        IcPublishedRoute wrongRow = row with { Publication = row.Publication with { Selections = [wrong] } };

        IcPublishedPlanAdmission emptyAdmission = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
            IcPublishedPlanBinding.CompileMapBound(emptyRow, empty, products.Catalog, selection, request)).Value.Admission;
        IcPublishedPlanAdmission wrongAdmission = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
            IcPublishedPlanBinding.CompileMapBound(wrongRow, wrong, products.Catalog, selection, request)).Value.Admission;

        Assert.Null(emptyAdmission.Binding);
        Assert.Null(wrongAdmission.Binding);
        Assert.Equal(IcPublishedPlanRefusalKind.MissingFingerprint, Assert.IsType<IcPublishedPlanRefusal>(emptyAdmission.Refusal).Kind);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, Assert.IsType<IcPublishedPlanRefusal>(wrongAdmission.Refusal).Kind);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(v2.Plan), Assert.IsType<IcPublishedPlanRefusal>(wrongAdmission.Refusal).Actual);
    }

    /// <summary>AB null still selects DP, and declaration discovery chooses that same single layout.</summary>
    [Theory]
    [MemberData(nameof(OptionalInputSelections))]
    public void MapBoundDefaultDiscoveryMatchesV2(string routeId, int selectionIndex)
    {
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(row => row.RouteId == routeId);
        IcCatalogSelectionDeclaration baseline = row.Publication.Selections[selectionIndex];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, identity.IcId, baseline.BindingId, baseline.Facts)).Value;
        (CompiledComposition shape, FirmwareArtifactPayload[] captures) = MapBoundCompilationCase(identity, selection);
        TopologySelection? topology = shape.V2Details.Provenance.ResolvedMap.TopologySelection;
        BuiltInV2DynamicCompilationAdapter v2 = new();
        ICanonicalDynamicCompilationAdapter ic = products.DynamicSource.CreateDynamicCompiler().Require();
        v2.Compile(identity, null, captures, null, out CompiledComposition? expected, out MetadataPlanDefinition? expectedMetadata,
            out IReadOnlyList<CompositionIssue> expectedIssues, topology);
        ic.Compile(identity, null, captures, null, out CompiledComposition? actual, out MetadataPlanDefinition? actualMetadata,
            out IReadOnlyList<CompositionIssue> actualIssues, topology);

        Assert.Empty(expectedIssues);
        Assert.Equal(expectedIssues.Select(static issue => issue.Code), actualIssues.Select(static issue => issue.Code));
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.NotNull(expectedMetadata);
        Assert.NotNull(actualMetadata);
        AssertMapBoundContracts(identity, expected, actual, expectedMetadata, actualMetadata);
        CanonicalCompiledRoute declaration = new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
            .CompileMapBoundPublication(identity, null, [], null, null, null, declarationOnly: true).Require();
        Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, declaration.Composition.Plan));
        Assert.Contains(declaration.Composition.V2Details.InputContract.Slots, static slot => slot.SlotId == "dp-ab-input");
    }

    /// <summary>Omitted inputs retain the V2 request's exact unknown-slot rejection code on all six states.</summary>
    [Theory]
    [MemberData(nameof(OptionalInputSelections))]
    public void OptionalInputRequestRejectsForeignSlotLikeV2(string routeId, int selectionIndex)
    {
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        IcCatalogSelectionDeclaration declaration = products.Catalog.PublishedRoutes.First(row => row.RouteId == routeId)
            .Publication.Selections[selectionIndex];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        (CompiledComposition shape, FirmwareArtifactPayload[] captures) = MapBoundCompilationCase(identity, selection);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical = shape.V2Details.Provenance.ResolvedMap;
        BuiltInV2DynamicCompilationAdapter v2 = new();
        ICanonicalDynamicCompilationAdapter ic = products.DynamicSource.CreateDynamicCompiler().Require();
        v2.Compile(identity, physical.CapacityBytes, captures, ["foreign-input"], out CompiledComposition? expected, out _,
            out IReadOnlyList<CompositionIssue> expectedIssues, physical.TopologySelection);
        ic.Compile(identity, physical.CapacityBytes, captures, ["foreign-input"], out CompiledComposition? actual, out _,
            out IReadOnlyList<CompositionIssue> actualIssues, physical.TopologySelection);

        Assert.Null(expected);
        Assert.Null(actual);
        Assert.NotEmpty(expectedIssues);
        Assert.Equal(expectedIssues.Select(static issue => issue.Code), actualIssues.Select(static issue => issue.Code));
    }

    private (CompiledComposition Composition, FirmwareArtifactPayload[] Captures) MapBoundCompilationCase(
        CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        CompiledComposition composition = identity.WorkflowId == ExperienceIds.StandardMerge
            ? CompileSelectedStandard(identity, selection) : CompileSelectedAb(identity, selection);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical = composition.V2Details.Provenance.ResolvedMap;
        FirmwareFamilyResolutionDefinition family = products.DynamicSource.ReadMetadataFamilies().Require().First(item =>
            item.Family.FamilyId == physical.FamilyId && item.Family.FamilyVersion == physical.FamilyVersion).Family;
        return (composition, MapBoundResolutionArtifacts(family, physical.ImageMap, selection));
    }

    private void AssertMapBoundContracts(CapabilityRouteIdentity identity, CompiledComposition expected, CompiledComposition actual,
        MetadataPlanDefinition expectedMetadata, MetadataPlanDefinition actualMetadata)
    {
        string capability = products.Policy.Routes.First(route => route.Identity == identity).CapabilityFingerprint;
        IcCompilationIdentity source = Assert.IsType<IcCompilationIdentity>(actual.V2Details.Provenance.IcIdentity);
        IcRuleInventoryRoute inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), candidate => candidate.RouteId == identity.RouteId);
        string[] slots = [.. actual.V2Details.InputContract.Slots.Select(static slot => slot.SlotId)];
        IcRuleInventorySelection selection = Assert.Single(inventory.Selections, candidate =>
            candidate.Binding == source.BindingId && candidate.Layout == source.LayoutId && candidate.Plan == source.PlanId &&
            IcContractProjector.MatchesMapInputSelection(Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                products.Catalog, identity.IcId, candidate.Binding, candidate.Facts)).Value, slots, out _));
        string key = IcRuleRouteComparisonFixture.SelectionKey(inventory, selection);
        List<PlanDifference> differences = CompositionDifferences(expected.BindCapabilityFingerprint(capability), actual);
        Assert.True(MatchesExpectedDifferences(key, [.. differences]), key + " | " + string.Join("; ", differences));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(IcStaticRoutePublicationTests.MetadataValues(expectedMetadata),
            IcStaticRoutePublicationTests.MetadataValues(actualMetadata), "Metadata.Entries"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedMetadata.ReportProjections, actualMetadata.ReportProjections, "Metadata.ReportProjections"));
        Assert.Equal(expectedMetadata.SourceIdentity?.ProfileId, actualMetadata.SourceIdentity?.ProfileId);
        Assert.Equal(expectedMetadata.SourceIdentity?.ProfileVersion, actualMetadata.SourceIdentity?.ProfileVersion);
        Assert.Equal(products.LoadIcUnitHash(identity.IcId), actualMetadata.SourceIdentity?.TrustedDefinitionSha256);
        Assert.NotNull(actualMetadata.SourceIdentity?.IcIdentity);
        Assert.All(expectedMetadata.Entries.Zip(actualMetadata.Entries), static entries =>
            Assert.Empty(IcMetadataStructuralComparer.Differences(entries.First.StructureDefinition, entries.Second.StructureDefinition)));
    }
}
