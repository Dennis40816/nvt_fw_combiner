// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates AB family declarations from the published bank route's metadata requirements.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{
    /// <summary>Retains all fourteen reference-base rows, including the A-only selection layouts.</summary>
    public static TheoryData<string, string, string> ReferenceBaseLayoutCases()
    {
        TheoryData<string, string, string> rows = [];
        foreach ((string file, string layout, _, string map, _) in IcMetadataComparisonInventory.Rows()
                     .Where(static row => row.Pins is 13 or 14 or 16))
        {
            rows.Add(file, layout, map);
        }

        Assert.Equal(14, rows.Count);
        return rows;
    }

    /// <summary>A declared SVN structure does not make it a read required or published by AB Replace.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void PublishedReferenceBaseRowsDoNotRequestV2SvnMetadata(string file, string layoutId, string mapId)
    {
        IcRuleBinding binding = Assert.Single(fixture.Catalog.Ics[file].Bindings.Values,
            candidate => candidate.Plans.Any(plan => plan.LayoutId == layoutId));
        IcPublishedRoute publication = Assert.Single(fixture.Catalog.PublishedRoutes,
            route => route.Publication.Selections.Any(selection =>
                selection.SourcePath == file && selection.BindingId == binding.Id));
        IcCatalogSelectionDeclaration seed = Assert.Single(publication.Publication.Selections,
            selection => selection.SourcePath == file && selection.BindingId == binding.Id);
        string[] bankChoices = ["a", "b", "both"];
        string[] selectedLayouts = [.. bankChoices.Select(banks => Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(fixture.Catalog, publication.Publication.Axes.IcId, binding.Id,
                seed.Facts.SetItem("setting.banks", IcFactValue.String(banks)))).Value.Layout.Id)];
        BankReplaceRouteBinding route = Assert.IsType<BankReplaceRouteBinding>(
            CanonicalDynamicRouteInventory.FindBankReplaceBinding(publication.RouteId));
        BankReferenceDefinitionSource local = route.Definition.Local;
        TrustedMapBoundProfileDeclaration declaration = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId]
            .GetMapBoundDeclaration(local.ProfileId, local.ProfileVersion, local.MemberId,
                ExperienceIds.CtrlRamReplace, local.MapId);
        CompositionProfileDefinition profile = declaration.ProfileEntry.Profile;
        FirmwareMetadataStructure[] declared = [.. declaration.ProfileEntry.Family.Family.GetStructuresForMap(local.MapId)];
        IcMetadataProjection projection = fixture.Project(file, layoutId);

        // This is the preparation owner used before bank-local Replace compilation.
        // The final AB authoring route binds no metadata plan. Do not synthesize
        // an AB read model by rebasing these declarations in the comparison test.
        HashSet<string> required = V2CompositionPreparationService.RequiredResolutionStructures(
            profile.MapBinding.RequiredMetadataStructureIds,
            profile.MetadataBindings.Select(static metadata => metadata.StructureId));
        FirmwareMetadataStructure[] runtime = [.. declared.Where(structure => required.Contains(structure.StructureId))];

        Assert.Contains(layoutId, selectedLayouts);
        Assert.Equal(mapId, route.Definition.Layout.MapId);
        Assert.Equal(publication.RouteId, route.Identity.RouteId);
        Assert.Empty(profile.MetadataBindings);
        Assert.NotEmpty(required);
        Assert.All(declaration.Map.Applicability.MetadataPredicates,
            predicate => Assert.Contains(predicate.MetadataStructureId, required));
        Assert.Equal(required.Order(StringComparer.Ordinal), runtime.Select(static structure => structure.StructureId).Order(StringComparer.Ordinal));
        Assert.Contains(declared, IsSvnDefinition);
        Assert.Contains(projection.Structures, IsSvnDefinition);
        Assert.DoesNotContain(runtime, IsSvnDefinition);
        Assert.All(runtime, static structure => Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, structure.ArtifactBindingId));
        output.WriteLine($"{file}/{layoutId} | {publication.RouteId} | case c: " +
            $"local profile={local.ProfileId}; required={string.Join(",", required.Order(StringComparer.Ordinal))}; " +
            "SVN is declared but is not a local resolution requirement or metadata publication. No runtime parity claim.");
    }

    private static bool IsSvnDefinition(FirmwareMetadataStructure structure)
    {
        return structure.Definition.DefinitionId == TpSvnMetadataContract.DefinitionId;
    }
}
