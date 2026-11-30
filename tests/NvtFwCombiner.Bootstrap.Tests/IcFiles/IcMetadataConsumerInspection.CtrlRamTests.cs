// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Includes the certified and input-only cases referenced by existing report metadata tests.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{
    /// <summary>Four allowed-difference CtrlRAM cases and one input-only case execute the same metadata consumers.</summary>
    [Theory]
    [InlineData("nt51926-fw200-single-auto-prj-597-20260718", "ic/nt51926.yaml", "nt51926-ctrlram-fw200-full-flash-256k-ctrlram-replace-ic-count1", false)]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717", "ic/nt51950.yaml", "nt51950-ctrlram-fw200-single-full-flash-ctrlram-replace", false)]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718", "ic/nt51951.yaml", "nt51951-ctrlram-fw200-single-full-flash-ctrlram-replace", false)]
    [InlineData("nt51951-fw200-cascade2-auto-prj-599-20260731", "ic/nt51951.yaml", "nt51951-ctrlram-fw200-single-full-flash-ctrlram-replace", false)]
    [InlineData("nt51927-2chip-self-20260705", "ic/nt51927.yaml", "nt51927-ctrlram-fw132-twochip-full-flash-ctrlram-replace", true)]
    public void ReportMetadataEvidenceComparesCompleteReferenceInspection(
        string caseId, string file, string layoutId, bool inputOnly)
    {
        (string File, string Layout, string Family, string Map, int Pins) row = Assert.Single(
            IcMetadataComparisonInventory.Rows(), candidate => candidate.File == file && candidate.Layout == layoutId);
        FirmwareFamilyResolutionDefinition product = fixture.Families[row.Family];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == row.Map);
        IcMetadataProjection projection = fixture.Project(file, layoutId);
        JsonElement goldenCase = inputOnly
            ? CanonicalGoldenTestData.LoadDirectEvidenceCase("ctrlram-replace", caseId)
            : CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        FirmwareArtifactPayload[] artifacts = ReferenceArtifacts(goldenCase, caseId, inputOnly);
        TopologySelection? topology = IcMetadataComparisonFixture.MapTopology(map);
        ResolvedMetadataPlan expectedPlan = IcMetadataComparisonFixture.ConsumerPlan(map, map.Applicability.MemberIds[0],
            product.GetStructuresForMap(row.Map), topology);
        ResolvedMetadataPlan actualPlan = IcMetadataComparisonFixture.ConsumerPlan(map, map.Applicability.MemberIds[0],
            projection.Structures, topology, projection.Bindings);

        MetadataInspectionSnapshot expected = FirmwareMetadataInspector.Inspect(expectedPlan, artifacts);
        MetadataInspectionSnapshot actual = FirmwareMetadataInspector.Inspect(actualPlan, artifacts);

        EqualSnapshots(expected, actual);
        Assert.Equal(product.GetStructuresForMap(row.Map).Count, actual.Results.Count);
        Assert.Contains(actual.Results, static result => result.State == MetadataInspectionState.Value);
        output.WriteLine($"{caseId}: metadata-only reference inspection; disposition={CanonicalGoldenTestData.TestDisposition(goldenCase).Kind}; " +
            "this does not authorize a CtrlRAM route, topology, source envelope or output parity.");
    }

    private static FirmwareArtifactPayload[] ReferenceArtifacts(JsonElement goldenCase, string caseId, bool inputOnly)
    {
        CanonicalGoldenTestDisposition disposition = CanonicalGoldenTestData.TestDisposition(goldenCase);
        Assert.Equal(inputOnly, disposition.Kind == CanonicalGoldenTestDispositionKind.InputOnlyEvidence);
        string referenceId = disposition.Kind switch
        {
            CanonicalGoldenTestDispositionKind.DirectFullOutput or CanonicalGoldenTestDispositionKind.AllowedByteDifference => "expected-output",
            CanonicalGoldenTestDispositionKind.InputOnlyEvidence => "reference-base",
            CanonicalGoldenTestDispositionKind.ArtifactIntegrityRouteBlocked or CanonicalGoldenTestDispositionKind.FactScopedAlias =>
                throw new InvalidDataException($"Case '{caseId}' has no admitted metadata reference artifact: {disposition.Kind}."),
            _ => throw new InvalidDataException($"Unsupported metadata evidence disposition: {disposition.Kind}."),
        };
        List<FirmwareArtifactPayload> artifacts = [];
        foreach (JsonElement artifact in goldenCase.GetProperty("artifacts").EnumerateArray()
                     .Where(artifact => artifact.GetProperty("role").GetString() == "input" ||
                         artifact.GetProperty("artifactId").GetString() == referenceId))
        {
            string artifactId = artifact.GetProperty("artifactId").GetString() ?? throw new InvalidDataException("Missing artifact id.");
            artifacts.Add(new FirmwareArtifactPayload(artifactId == referenceId ? "reference-base" : artifactId,
                IcMetadataComparisonFixture.ReadArtifact(artifact, caseId)));
        }

        return [.. artifacts];
    }
}
