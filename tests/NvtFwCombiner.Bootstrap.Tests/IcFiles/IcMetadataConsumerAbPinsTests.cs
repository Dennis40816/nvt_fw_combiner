// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Diagnoses the twenty-three DP group blockers without changing IC facts or product metadata.</summary>
public sealed class IcMetadataConsumerAbPinsTests(IcMetadataComparisonFixture fixture, ITestOutputHelper output)
    : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>All nine AB Merge and fourteen AB Replace rows stay visible and unskipped.</summary>
    public static TheoryData<string, string, string, string> AbCases()
    {
        TheoryData<string, string, string, string> rows = [];
        foreach ((string file, string layout, string family, string map, _) in IcMetadataComparisonInventory.Rows()
                     .Where(static row => row.Pins is 7 or 10 or 13 or 14 or 16))
        {
            rows.Add(file, layout, family, map);
        }

        return rows;
    }

    /// <summary>IC offsets equal the product physical regions; missing containment and typed group ownership remain separate.</summary>
    [Theory]
    [MemberData(nameof(AbCases))]
    public void EveryAbDpGroupHasCorrectCoordinatesButNoCompleteMetadataOwner(
        string file, string layoutId, string familyPath, string mapId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(layoutId);
        IcLayout layout = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLocatedField field = Assert.Single(layout.Fields, static candidate => candidate.Id == "version-info");
        FirmwareFamilyResolutionDefinition product = fixture.Families[familyPath];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == mapId);
        YamlNode at = Required(field.Resolved.Declaration, "at");
        YamlNode[] locations = [.. Items(at, "locations")];
        string artifact = layoutId.Contains("ab-replace", StringComparison.Ordinal) ? "reference-base" : "dp-ab-input";

        Assert.Equal(2, locations.Length);
        Assert.Equal("group", Text(at, "kind"));
        // A regular layout keeps every DP version inside its declared region. NT51950 and NT51951 have no such region.
        bool strict = file == "ic/nt51929.yaml";
        Assert.All(locations, location => AssertLocation(map, location, artifact, strict));
        Assert.DoesNotContain(product.GetStructuresForMap(mapId), static structure =>
            structure.Definition.DefinitionId == "dpcmi" || structure.ArtifactBindingId is "dp-ab-input" or "reference-base");
        Assert.DoesNotContain(fixture.Project(file, layoutId).Errors,
            static error => error.RelatedSubject == "version-info");
        output.WriteLine($"PINNED {file}/{layoutId}: {field.Resolved.Declaration.Mark}; " +
            $"artifact={artifact}; physical={map.AddressSpaceId}; containment={(strict ? "strict" : "loose")}; " +
            "V2 declares no DP metadata structure. Physical region equality is not metadata consumer parity.");
    }

    /// <summary>Counts all affected row groups without the stale 168-row estimate.</summary>
    [Fact]
    public void AbGroupInventoryHasExactly23Rows()
    {
        Assert.Equal(23, AbCases().Count);
        Assert.Equal(9, IcMetadataComparisonInventory.Rows().Count(static row => row.Pins is 7 or 10));
        Assert.Equal(14, IcMetadataComparisonInventory.Rows().Count(static row => row.Pins is 13 or 14 or 16));
    }

    private static void AssertLocation(FirmwareImageMap map, YamlNode location, string artifact, bool strict)
    {
        string id = Text(location, "id");
        YamlNode at = Required(location, "at");
        IcEndpoint.Absolute endpoint = Assert.IsType<IcEndpoint.Absolute>(IcRuleBinder.Endpoint(at));
        string regionId = id switch
        {
            "dp-a" => "a-cmi-dp-version",
            "dp-b" => "b-cmi-dp-version",
            _ => throw new InvalidDataException("Unexpected AB DP group member."),
        };
        FirmwareRegion region = Assert.Single(map.Regions, candidate => candidate.RegionId == regionId);

        Assert.Equal(artifact, endpoint.Space);
        Assert.Equal("flash", map.AddressSpaceId);
        Assert.Equal(region.Range, endpoint.Range);
        if (strict)
        {
            Assert.Equal(regionId, Text(at, "within"));
        }
        else
        {
            Assert.Null(Optional(at, "within"));
        }
    }
}
