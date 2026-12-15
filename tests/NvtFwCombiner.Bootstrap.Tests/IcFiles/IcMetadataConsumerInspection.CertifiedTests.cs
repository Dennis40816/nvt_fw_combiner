// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses all ten certified cases from the existing IC metadata decoder comparison.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{
    /// <summary>Eight Standard and two AB cases carry their exact source and map pairs.</summary>
    public static TheoryData<string, string, string> CertifiedCases()
    {
        TheoryData<string, string, string> rows = [];
        rows.Add("nt51923-gen-flash", "ic/nt51923.yaml", "nt51923-standard-merge-256k");
        rows.Add("nt51926-gen-flash", "ic/nt51926.yaml", "nt51926-standard-merge-256k");
        rows.Add("nt51927-gen-flash", "ic/nt51927.yaml", "nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash");
        rows.Add("nt51928-gen-flash", "ic/nt51928.yaml", "nt51928-standard-merge-512k");
        rows.Add("nt51929-gen-flash", "ic/nt51929.yaml", "nt51929-standard-merge-256k");
        rows.Add("nt51932-gen-flash", "ic/nt51929.yaml", "nt51932-standard-merge-256k");
        rows.Add("51950-dp-256k", "ic/nt51950.yaml", "nt51950-standard-merge-256k");
        rows.Add("51951-dp-512k", "ic/nt51951.yaml", "nt51951-standard-merge-512k");
        rows.Add("nt51950-ab-osd-d03t02-20260924", "ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks");
        rows.Add("nt51929-ab-t05-d06", "ic/nt51929.yaml", "nt51929-ab-merge-512k-ab-merge-ic-count1");
        return rows;
    }

    /// <summary>All product-declared structures are inspected, including primary, SVN, formatting and typed targets.</summary>
    [Theory]
    [MemberData(nameof(CertifiedCases))]
    public void CertifiedInputsCompareEveryTypedConsumerResult(string caseId, string file, string layoutId)
    {
        (string familyPath, string mapId) = FindCertifiedPair(file, layoutId);
        FirmwareFamilyResolutionDefinition product = fixture.Families[familyPath];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == mapId);
        IcMetadataProjection projection = fixture.Project(file, layoutId);
        string workflow = map.Applicability.ModeIds.Contains("ab-merge", StringComparer.Ordinal) ? "ab-merge" : "standard-merge";
        FirmwareArtifactPayload[] inputs = IcMetadataComparisonFixture.ReadCertifiedInputs(workflow, caseId);
        string member = map.Applicability.MemberIds[0];
        TopologySelection? topology = IcMetadataComparisonFixture.MapTopology(map);
        ResolvedMetadataPlan expectedPlan = IcMetadataComparisonFixture.ConsumerPlan(map, member,
            product.GetStructuresForMap(mapId), topology);
        ResolvedMetadataPlan actualPlan = IcMetadataComparisonFixture.ConsumerPlan(map, member,
            projection.Structures, topology, projection.Bindings);

        MetadataInspectionSnapshot expected = FirmwareMetadataInspector.Inspect(expectedPlan, inputs);
        MetadataInspectionSnapshot actual = FirmwareMetadataInspector.Inspect(actualPlan, inputs);

        EqualSnapshots(expected, actual);
        IcMetadataComparisonFixture.VerifyCertifiedFields(actualPlan, expected, actual, inputs);
        Assert.Equal(product.GetStructuresForMap(mapId).Count, actual.Results.Count);
        Assert.Contains(actual.Results, static result => result.State == MetadataInspectionState.Value);
        output.WriteLine($"{caseId}: compared {actual.Results.Count} product-declared structures, including non-Value outcomes; " +
            "AB version-info remains separately pinned, and integrity is not admitted.");
    }

    /// <summary>All eight certified flash outputs used by the FWConfig metadata reader exercise the TP consumer too.</summary>
    [Theory]
    [InlineData("nt51923-gen-flash", "ic/nt51923.yaml", "nt51923-standard-merge-256k")]
    [InlineData("nt51926-gen-flash", "ic/nt51926.yaml", "nt51926-standard-merge-256k")]
    [InlineData("nt51927-gen-flash", "ic/nt51927.yaml", "nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash")]
    [InlineData("nt51928-gen-flash", "ic/nt51928.yaml", "nt51928-standard-merge-512k")]
    [InlineData("nt51929-gen-flash", "ic/nt51929.yaml", "nt51929-standard-merge-256k")]
    [InlineData("nt51932-gen-flash", "ic/nt51929.yaml", "nt51932-standard-merge-256k")]
    [InlineData("51950-dp-256k", "ic/nt51950.yaml", "nt51950-standard-merge-256k")]
    [InlineData("51951-dp-512k", "ic/nt51951.yaml", "nt51951-standard-merge-512k")]
    public void CertifiedFlashOutputsCompareTheTpMetadataConsumer(string caseId, string file, string layoutId)
    {
        (string familyPath, string mapId) = FindCertifiedPair(file, layoutId);
        FirmwareFamilyResolutionDefinition product = fixture.Families[familyPath];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == mapId);
        IcMetadataProjection projection = fixture.Project(file, layoutId);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        JsonElement artifact = Assert.Single(goldenCase.GetProperty("artifacts").EnumerateArray(),
            static candidate => candidate.GetProperty("artifactId").GetString() == "expected-output");
        FirmwareArtifactPayload[] inputs = [new("tp-input", IcMetadataComparisonFixture.ReadArtifact(artifact, caseId))];
        ResolvedMetadataPlan expectedPlan = IcMetadataComparisonFixture.ConsumerPlan(map, map.Applicability.MemberIds[0],
            product.GetStructuresForMap(mapId));
        ResolvedMetadataPlan actualPlan = IcMetadataComparisonFixture.ConsumerPlan(map, map.Applicability.MemberIds[0],
            projection.Structures, references: projection.Bindings);

        MetadataInspectionSnapshot expected = FirmwareMetadataInspector.Inspect(expectedPlan, inputs);
        MetadataInspectionSnapshot actual = FirmwareMetadataInspector.Inspect(actualPlan, inputs);

        EqualSnapshots(expected, actual);
        IcMetadataComparisonFixture.VerifyCertifiedFields(actualPlan, expected, actual, inputs);
        Assert.Contains(actual.Results, static result => result.State == MetadataInspectionState.Value);
    }

    private static (string Family, string Map) FindCertifiedPair(string file, string layoutId)
    {
        // NT51928 and NT51927 have two independent product versions in the inventory.
        // The certified NT51928 case uses v1.5; NT51927 keeps the original owner.
        (string File, string Layout, string Family, string Map, int Pins) row = Assert.Single(
            IcMetadataComparisonInventory.Rows(), candidate => candidate.File == file && candidate.Layout == layoutId &&
                (file == "ic/nt51928.yaml"
                    ? candidate.Family.StartsWith("nt51928-standard-merge/", StringComparison.Ordinal)
                    : !candidate.Family.StartsWith("nt51928-standard-merge/", StringComparison.Ordinal)));
        return (row.Family, row.Map);
    }
}
