// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.FirmwareFamilies;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Measures complete metadata values against the independent product normalizer.</summary>
public sealed partial class IcMetadataProjectionComparisonTests(ITestOutputHelper output, IcMetadataComparisonFixture fixture)
    : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>Discovers one explicit row per layout and product-family/map pair.</summary>
    public static TheoryData<string, string, string, string, int> LayoutCases()
    {
        TheoryData<string, string, string, string, int> rows = [];
        foreach ((string file, string layout, string family, string map, int pins) in IcMetadataComparisonInventory.Rows())
        {
            rows.Add(file, layout, family, map, pins);
        }

        return rows;
    }

    /// <summary>Pins missing facts and all differing values without claiming a parity pass.</summary>
    [Theory]
    [MemberData(nameof(LayoutCases))]
    public void EveryMappedLayoutHasExactDifferencesAndTypedBlockers(string file, string layoutId, string familyPath, string mapId, int pins)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(familyPath);
        ArgumentNullException.ThrowIfNull(mapId);
        IcRuleCatalog catalog = fixture.Catalog;
        IcLayout layout = catalog.Ics[file].Layouts[layoutId];
        FirmwareFamilyResolutionDefinition family = fixture.Families[familyPath];

        string[] measured = MeasureLayout(layout, family, mapId);

        output.WriteLine($"{file}/{layoutId} | {(IsMetadataEqual(measured) ? "EQUAL" : "INCOMPLETE")} | {familyPath}/{mapId}");
        output.WriteLine(string.Join(Environment.NewLine, measured));
        Assert.Equal(IcMetadataComparisonInventory.Expected(pins), measured);
    }

    /// <summary>The comparison inventory covers every physical layout and excludes only declared logical output.</summary>
    [Fact]
    public void InventoryCoversEveryPhysicalLayoutAcrossAllIcFiles()
    {
        IcRuleCatalog catalog = fixture.Catalog;
        (string File, string Layout)[] declared = [.. catalog.Ics.SelectMany(pair => pair.Value.Layouts.Keys
            .Where(static id => id != "logical-output").Select(id => (pair.Key, id)))];
        (string File, string Layout)[] paired = [.. IcMetadataComparisonInventory.Rows().Select(static row => (row.File, row.Layout)).Distinct()];

        Assert.Equal(154, declared.Length);
        Assert.Equal(declared.OrderBy(static row => row.File, StringComparer.Ordinal).ThenBy(static row => row.Layout, StringComparer.Ordinal),
            paired.OrderBy(static row => row.File, StringComparer.Ordinal).ThenBy(static row => row.Layout, StringComparer.Ordinal));
    }

    /// <summary>Removing one structure from a complete comparison cannot masquerade as equality.</summary>
    [Fact]
    public void MissingStructureIsAnExecutableNegativeComparison()
    {
        FirmwareFamilyResolutionDefinition family = fixture.Families["nt51923-standard-merge/families/nt51923-nt51926.json"];
        IcRuleCatalog catalog = fixture.Catalog;
        IcLayout layout = catalog.Ics["ic/nt51923.yaml"].Layouts.Values.First(static layout => layout.Id.StartsWith("nt51923-standard-merge", StringComparison.Ordinal));
        FirmwareMetadataStructure[] expected = [.. family.GetStructuresForMap("nt51923-standard-merge-256k")];

        string[] complete = Measure(layout, expected);
        string[] removed = Measure(layout, expected.Where(static structure => structure.StructureId != "dpcmi"));

        Assert.NotEqual(complete, removed);
        Assert.Contains("Structures[dpcmi]: <absent> != <present>", removed);
    }

    /// <summary>Counts exact metadata equality while retaining unknown integrity as a separate blocker.</summary>
    [Fact]
    public void MetadataEqualRowsRetainOnlyTheUnknownIntegrityBlocker()
    {
        int count = IcMetadataComparisonInventory.Rows().Count(row => IsMetadataEqual(MeasureLayout(
            fixture.Catalog.Ics[row.File].Layouts[row.Layout], fixture.Families[row.Family], row.Map)));

        // The 54 fixed end-flag rows retain explicit locator differences from the frozen JSON declarations.
        Assert.Equal(103, count);
    }

    private static bool IsMetadataEqual(string[] differences)
    {
        return differences.All(static difference => difference == "Error[integrity.header-crc]: MissingFact:integrity.header-crc");
    }

    internal static FirmwareFamilyResolutionDefinition LoadFamily(string relativePath)
    {
        using FileStream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot("profiles", "built-in", relativePath));
        FirmwareFamilyDocument document = JsonSerializer.Deserialize(stream, ProfileBundleSemanticJsonContext.Default.FirmwareFamilyDocument)
            ?? throw new InvalidDataException("Missing family document.");
        if (document.FamilyId == "nt51950-nt51951-dp-perspective")
        {
            // Independent accepted inventory: two Standard templates and the AB cascade memory companion.
            string[] retained = ["nt51950-standard-merge-256k", "nt51950-standard-merge-512k", "nt51951-standard-merge-512k"];
            FirmwareImageMapDocument[] maps = [.. document.ImageMaps.Where(map => retained.Contains(map.MapId, StringComparer.Ordinal))];
            document = document with
            {
                ImageMaps = maps,
                RegionSets = [.. document.RegionSets.Where(set => maps.Any(map => map.RegionSetIds.Contains(set.RegionSetId)))],
                FullImageMetadataViews = [.. (document.FullImageMetadataViews ?? []).Where(view => retained.Contains(view.MapId, StringComparer.Ordinal))],
                FamilyRelationships = [.. (document.FamilyRelationships ?? []).Select(relationship =>
                    relationship is FirmwareSharedFactRelationshipDocument shared ? shared with
                    {
                        Applicability = shared.Applicability with
                        {
                            MapIds = [.. shared.Applicability.MapIds.Where(map => retained.Contains(map, StringComparer.Ordinal))],
                        },
                    } : relationship)],
            };
        }
        // This test normalizes product values. It does not test trusted source
        // identity, bundle admission, or publish a replacement family.
        return FirmwareFamilyResolutionNormalizer.Normalize(document, new string('e', 64), BuiltInCanonicalMetadataDefinitionResolver.Instance);
    }

    private static string[] Measure(IcLayout layout, IEnumerable<FirmwareMetadataStructure> expected,
        IcMetadataProjection? selectedProjection = null)
    {
        IcMetadataProjection projection = selectedProjection ?? IcMetadataProjector.Project(layout);
        if (selectedProjection is not null)
        {
            Assert.Equal<IcFileError>(IcMetadataProjector.Project(layout).Errors, projection.Errors);
        }

        Dictionary<string, FirmwareMetadataStructure> left = expected.ToDictionary(static structure => structure.StructureId, StringComparer.Ordinal);
        Dictionary<string, FirmwareMetadataStructure> right = projection.Structures.ToDictionary(static structure => structure.StructureId, StringComparer.Ordinal);
        List<string> differences = [];
        foreach (string id in left.Keys.Union(right.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (!left.TryGetValue(id, out FirmwareMetadataStructure? product))
            {
                differences.Add($"Structures[{id}]: <absent> != <present>");
            }
            else if (!right.TryGetValue(id, out FirmwareMetadataStructure? projected))
            {
                differences.Add($"Structures[{id}]: <present> != <absent>");
            }
            else
            {
                differences.AddRange(IcMetadataStructuralComparer.Differences(product, projected).Select(path => $"Structures[{id}].{path}"));
            }
        }

        differences.AddRange(ErrorValues(layout, projection));
        return [.. differences.Order(StringComparer.Ordinal)];
    }

    internal static string[] ErrorValues(IcLayout layout, IcMetadataProjection projection)
    {
        List<string> differences = [];
        foreach (IcFileError error in projection.Errors)
        {
            IcLocatedField? owner = layout.Fields.FirstOrDefault(field => field.Resolved.Declaration.Mark == error.Mark ||
                field.Id == error.RelatedSubject || field.Id == error.Subject);
            string id = error.Subject?.StartsWith("integrity.", StringComparison.Ordinal) == true ? error.Subject :
                owner?.Id ?? throw new InvalidDataException($"Unattributed metadata issue: {error}");
            Assert.NotNull(error.SourcePath);
            Assert.True(error.Mark.Line > 0);
            differences.Add($"Error[{id}]: {error.Code}:{error.Subject}");
        }

        return [.. differences.Order(StringComparer.Ordinal)];
    }
}
