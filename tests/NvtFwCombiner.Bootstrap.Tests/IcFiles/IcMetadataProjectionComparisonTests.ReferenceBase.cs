// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the published bank-local reads without inventing an AB metadata relocation.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{
    /// <summary>Retains all fourteen reference-base rows, including the A-only selection layouts.</summary>
    public static TheoryData<string, string, string> ReferenceBaseLayoutCases()
    {
        TheoryData<string, string, string> rows = [];
        foreach ((string file, string layout, _, string map, _) in IcMetadataComparisonFixture.ReferenceBaseLayouts())
        {
            rows.Add(file, layout, map);
        }

        Assert.Equal(14, rows.Count);
        return rows;
    }

    /// <summary>Every bank choice behind the fourteen rows participates in publication and byte checks.</summary>
    public static TheoryData<string, string, string> ReferenceBaseBankCases()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, string, string> rows = [];
        foreach ((string file, string layout, _, _, _) in IcMetadataComparisonFixture.ReferenceBaseLayouts())
        {
            (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)[] selections =
                IcMetadataComparisonFixture.ReferenceBaseSelections(catalog, file, layout);
            Assert.NotEmpty(selections);
            foreach ((_, _, IcRuleSelection selection) in selections)
            {
                rows.Add(file, layout, selection.Facts["setting.banks"].Text);
            }
        }

        Assert.Equal(30, rows.Count);
        return rows;
    }

    /// <summary>SVN declarations cannot acquire a bank-local resolution or display requirement.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void PublishedReferenceBaseRowsDoNotRequestV2SvnMetadata(string file, string layoutId, string mapId)
    {
        (IcPublishedRoute publication, _, IcRuleSelection selection) =
            IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layoutId)[0];
        (BankReplaceRouteBinding route, TrustedMapBoundProfileDeclaration local) =
            IcMetadataComparisonFixture.ReferenceBaseLocal(publication.RouteId);
        CompositionProfileDefinition profile = local.ProfileEntry.Profile;
        HashSet<string> required = V2CompositionPreparationService.RequiredResolutionStructures(
            profile.MapBinding.RequiredMetadataStructureIds,
            profile.MetadataBindings.Select(static metadata => metadata.StructureId));
        FirmwareMetadataStructure[] declared = [.. local.ProfileEntry.Family.Family.GetStructuresForMap(local.Map.MapId)];
        FirmwareMetadataStructure[] runtime = [.. declared.Where(structure => required.Contains(structure.StructureId))];

        Assert.Equal(layoutId, selection.Layout.Id);
        Assert.Equal(mapId, route.Definition.Layout.MapId);
        Assert.Empty(profile.MetadataBindings);
        Assert.NotEmpty(required);
        Assert.All(local.Map.Applicability.MetadataPredicates,
            predicate => Assert.Contains(predicate.MetadataStructureId, required));
        Assert.Equal(required.Order(StringComparer.Ordinal), runtime.Select(static structure => structure.StructureId).Order(StringComparer.Ordinal));
        Assert.Contains(declared, IsSvnDefinition);
        Assert.Contains(fixture.Project(file, layoutId).Structures, IsSvnDefinition);
        Assert.DoesNotContain(runtime, IsSvnDefinition);
        Assert.All(runtime, static structure => Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, structure.ArtifactBindingId));
        output.WriteLine($"{file}/{layoutId} | {publication.RouteId} | required={string.Join(",", required.Order(StringComparer.Ordinal))}");
    }

    /// <summary>Removing a consumed structure still produces an exact missing-structure difference.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void ReferenceBaseComparisonDetectsMissingConsumedStructure(string file, string layoutId, string mapId)
    {
        (IcLayout layout, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) =
            ReferenceBaseMetadata(file, layoutId);
        FirmwareMetadataStructure removed = expected[0];

        string[] differences = Measure(layout, expected,
            projection with { Structures = [.. projection.Structures.Where(structure => structure.StructureId != removed.StructureId)] });

        Assert.Contains($"Structures[{removed.StructureId}]: <present> != <absent>", differences);
        output.WriteLine($"{mapId} | removed consumed structure={removed.StructureId}");
    }

    private string[] MeasureLayout(string file, IcLayout layout, FirmwareFamilyResolutionDefinition family, string mapId, int pins)
    {
        if (pins is not (13 or 14 or 16))
        {
            return Measure(layout, family.GetStructuresForMap(mapId));
        }

        (IcLayout local, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, layout.Id);
        // Both scopes must retain exactly the same errors before comparing the consumed structures.
        Assert.Equal(ErrorValues(layout, IcMetadataProjector.Project(layout)), ErrorValues(local, projection));
        return Measure(local, expected, projection);
    }

    private (IcLayout Layout, FirmwareMetadataStructure[] Expected, IcMetadataProjection Projection) ReferenceBaseMetadata(
        string file, string layoutId)
    {
        (IcPublishedRoute route, _, IcRuleSelection outer) =
            IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layoutId)[0];
        (_, TrustedMapBoundProfileDeclaration local) = IcMetadataComparisonFixture.ReferenceBaseLocal(route.RouteId);
        int count = checked((int)IcRuleSelector.ParseInteger(outer.Facts["ic-count"]));
        IcRuleSelection selected = IcRuleCompiler.SelectBankLocal(fixture.Catalog, outer, "a-bank", IcMetadataComparisonFixture.Topology(count));
        IcMetadataProjection projection = IcMetadataProjector.Project(selected.Layout);
        CompositionProfileDefinition profile = local.ProfileEntry.Profile;
        HashSet<string> expectedIds = V2CompositionPreparationService.RequiredResolutionStructures(
            profile.MapBinding.RequiredMetadataStructureIds, profile.MetadataBindings.Select(static binding => binding.StructureId));
        HashSet<string> actualIds = V2CompositionPreparationService.RequiredResolutionStructures(
            projection.RequiredStructureIds, projection.Bindings.Select(static binding => binding.StructureId));
        Assert.NotEmpty(expectedIds);
        Assert.Equal(expectedIds.Order(StringComparer.Ordinal), actualIds.Order(StringComparer.Ordinal));
        Assert.Empty(projection.Bindings);
        FirmwareMetadataStructure[] expected = [.. local.ProfileEntry.Family.Family.GetStructuresForMap(local.Map.MapId)
            .Where(structure => expectedIds.Contains(structure.StructureId))];
        return (selected.Layout, expected,
            projection with { Structures = [.. projection.Structures.Where(structure => actualIds.Contains(structure.StructureId))] });
    }

    private static bool IsSvnDefinition(FirmwareMetadataStructure structure)
    {
        return structure.Definition.DefinitionId == TpSvnMetadataContract.DefinitionId;
    }
}
