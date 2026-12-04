// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank-local requirements and outer declarations consumed by bank admission.</summary>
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

    /// <summary>Compares every structure against the complete V2 map, including unconsumed metadata.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void CompleteReferenceBaseMetadataRetainsExactV2Differences(string file, string layoutId, string mapId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(mapId);
        (_, _, string familyPath, string expectedMap, int pins) = Assert.Single(
            IcMetadataComparisonFixture.ReferenceBaseLayouts(), row => row.File == file && row.Layout == layoutId);
        IcLayout layout = fixture.Catalog.Ics[file].Layouts[layoutId];

        string[] measured = Measure(layout, fixture.Families[familyPath].GetStructuresForMap(mapId));

        Assert.Equal(expectedMap, mapId);
        output.WriteLine($"{file}/{layoutId} | COMPLETE V2 STRUCTURES | {familyPath}/{mapId}");
        output.WriteLine(string.Join(Environment.NewLine, measured));
        Assert.Equal(IcMetadataComparisonInventory.ExpectedCompleteReferenceBase(pins), measured);
    }

    /// <summary>A missing unconsumed SVN remains visible in the complete structure comparison.</summary>
    [Fact]
    public void CompleteReferenceBaseComparisonDetectsMissingUnconsumedSvn()
    {
        (string file, string layoutId, string familyPath, string mapId, _) =
            IcMetadataComparisonFixture.ReferenceBaseLayouts().First(static row => row.Pins == 13);
        IcLayout layout = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcMetadataProjection projection = fixture.Project(file, layoutId);
        FirmwareMetadataStructure removed = Assert.Single(projection.Structures,
            static structure => structure.StructureId == "tp-a-svn");

        string[] differences = Measure(layout, fixture.Families[familyPath].GetStructuresForMap(mapId),
            projection with { Structures = projection.Structures.Remove(removed) });

        Assert.Contains($"Structures[{removed.StructureId}]: <present> != <absent>", differences);
    }

    /// <summary>SVN declarations cannot acquire a bank-local resolution or display requirement.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void PublishedReferenceBaseRowsDoNotRequestV2SvnMetadata(string file, string layoutId, string mapId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(mapId);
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

    /// <summary>A bank route that lost its A and B rows cannot pass the A layout off as its remaining row.</summary>
    [Fact]
    public void ReferenceBaseSelectionRefusesARemainingRowOfAnotherLayout()
    {
        (string file, string layoutId, _, _, _) = IcMetadataComparisonFixture.ReferenceBaseLayouts()
            .First(static row => row.Layout == "nt51950-ab-merge-512k-ab-replace-banks-a");
        (IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleSelection selection) =
            IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layoutId)[0];
        IcCatalogSelectionDeclaration remaining = Assert.Single(route.Publication.Selections,
            candidate => candidate.BindingId == declaration.BindingId && candidate.Facts["setting.banks"].Text == "both");

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(
            () => IcMetadataComparisonFixture.PublishedDeclaration([remaining], selection));
    }

    /// <summary>Removing a consumed structure still produces an exact missing-structure difference.</summary>
    [Theory]
    [MemberData(nameof(ReferenceBaseLayoutCases))]
    public void ReferenceBaseComparisonDetectsMissingConsumedStructure(string file, string layoutId, string mapId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(mapId);
        (IcLayout layout, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) =
            ReferenceBaseMetadata(file, fixture.Catalog.Ics[file].Layouts[layoutId]);
        FirmwareMetadataStructure removed = expected[0];

        string[] differences = Measure(layout, expected,
            projection with { Structures = [.. projection.Structures.Where(structure => structure.StructureId != removed.StructureId)] });

        Assert.Contains($"Structures[{removed.StructureId}]: <present> != <absent>", differences);
        output.WriteLine($"{mapId} | removed consumed structure={removed.StructureId}");
    }

    /// <summary>Both outer Headers remain compared even though neither is a local resolution requirement.</summary>
    [Theory]
    [InlineData("type-ab-tpa-tp-flash-header")]
    [InlineData("type-ab-tpb-tp-flash-header")]
    public void ReferenceBaseComparisonDetectsMissingOuterAddressHeader(string headerId)
    {
        (string file, string layoutId, _, _, _) = IcMetadataComparisonFixture.ReferenceBaseLayouts()
            .First(static row => row.Pins == 16);
        (IcLayout layout, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) =
            ReferenceBaseMetadata(file, fixture.Catalog.Ics[file].Layouts[layoutId]);
        FirmwareMetadataStructure header = Assert.Single(expected, structure => structure.StructureId == headerId);

        string[] differences = Measure(layout, expected, projection with
        {
            Structures = [.. projection.Structures.Where(structure => structure.StructureId != headerId)],
        });

        _ = Assert.IsType<FirmwareTpFlashHeaderDefinition>(header.Definition.TypedDefinition);
        Assert.Contains($"Structures[{headerId}]: <present> != <absent>", differences);
    }

    private string[] MeasureLayout(string file, IcLayout layout, FirmwareFamilyResolutionDefinition family, string mapId, int pins)
    {
        if (pins is not (13 or 14 or 16))
        {
            return Measure(layout, family.GetStructuresForMap(mapId));
        }

        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, layout);
        return Measure(layout, expected, projection);
    }

    private (IcLayout Layout, FirmwareMetadataStructure[] Expected, IcMetadataProjection Projection) ReferenceBaseMetadata(
        string file, IcLayout layout)
    {
        (IcPublishedRoute route, _, IcRuleSelection outer) =
            IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layout.Id)[0];
        (BankReplaceRouteBinding binding, TrustedMapBoundProfileDeclaration local) =
            IcMetadataComparisonFixture.ReferenceBaseLocal(route.RouteId);
        int count = checked((int)IcRuleSelector.ParseInteger(outer.Facts["ic-count"]));
        IcRuleSelection selected = IcRuleCompiler.SelectBankLocal(fixture.Catalog, outer, "a-bank", IcMetadataComparisonFixture.Topology(count));
        IcMetadataProjection outerProjection = IcMetadataProjector.Project(layout);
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
        // Narrow the structures read by publication, retaining errors from both scopes.
        projection = projection with
        {
            Structures = [.. projection.Structures.Where(structure => actualIds.Contains(structure.StructureId))],
            Errors = [.. outerProjection.Errors, .. projection.Errors],
        };
        if (binding.Definition.FinalizationKind == BankReferenceFinalizationKind.RestoreAddresses)
        {
            // Audited read inventory for ValidateBankAddresses. Its private selector
            // cannot be exposed without editing the V2 compiler in this lane.
            const string headerId = "type-ab-tpa-tp-flash-header";
            (_, _, string familyPath, string mapId, _) = Assert.Single(IcMetadataComparisonFixture.ReferenceBaseLayouts(),
                row => row.File == file && row.Layout == layout.Id);
            FirmwareMetadataStructure header = Assert.Single(fixture.Families[familyPath].GetStructuresForMap(mapId),
                static structure => structure.StructureId == headerId);
            (_, FirmwareMetadataStructure bHeader) = DerivedReferenceBaseHeaders(binding, header);
            expected = [.. expected, header, bHeader];
            // Keep every header the IC bank selector can pick, not only the two
            // known ids, so an extra candidate remains a difference. The selector
            // reads every layout field, so metadata membership must not hide one.
            IcMetadataProjection candidates = IcMetadataProjector.Project(layout with { MetadataMembership = null });
            HashSet<string?> selectable = [.. layout.Banks
                .SelectMany(bank => IcRuleCompiler.BankReplaceHeaderCandidates(layout, layout.Regions[bank.Id]))
                .Select(static field => field.Id)];
            IcFileError[] hidden = [.. candidates.Errors.Where(error =>
                selectable.Contains(error.RelatedSubject) && !outerProjection.Errors.Contains(error))];
            projection = projection with
            {
                Structures =
                [
                    .. projection.Structures,
                    .. outerProjection.Structures.Where(IsReferenceBaseHeader),
                    .. candidates.Structures.Where(structure => IsReferenceBaseHeader(structure) &&
                        selectable.Contains(structure.StructureId) &&
                        outerProjection.Structures.All(read => read.StructureId != structure.StructureId)),
                ],
                Errors = [.. projection.Errors, .. hidden],
            };
        }

        return (layout, expected, projection);
    }

    private static bool IsReferenceBaseHeader(FirmwareMetadataStructure structure)
    {
        return structure.ArtifactBindingId == CompositionAddressSpaceIds.ReferenceBase &&
            structure.Definition.TypedDefinition is FirmwareTpFlashHeaderDefinition;
    }

    private static bool IsSvnDefinition(FirmwareMetadataStructure structure)
    {
        return structure.Definition.DefinitionId == TpSvnMetadataContract.DefinitionId;
    }
}
