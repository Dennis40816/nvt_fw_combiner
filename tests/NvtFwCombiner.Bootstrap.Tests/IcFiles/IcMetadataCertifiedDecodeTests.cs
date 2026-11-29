// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;
using ResolvedFirmwareImageMap = NvtFwCombiner.Domain.Firmware.FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reads certified inputs through the existing Application inspector for both metadata sources.</summary>
public sealed class IcMetadataCertifiedDecodeTests(ITestOutputHelper output)
{
    /// <summary>Every decoded field of every matching projected structure agrees on a certified family input.</summary>
    [Theory]
    [InlineData("ic/nt51923.yaml", "nt51923-standard-merge-256k", "nt51923-standard-merge/families/nt51923-nt51926.json", "nt51923-gen-flash", "NT51923")]
    [InlineData("ic/nt51926.yaml", "nt51926-standard-merge-256k", "nt51923-standard-merge/families/nt51923-nt51926.json", "nt51926-gen-flash", "NT51926")]
    [InlineData("ic/nt51927.yaml", "nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash", "nt51927-standard-merge/families/nt51927-nt51928.json", "nt51927-gen-flash", "NT51927")]
    [InlineData("ic/nt51928.yaml", "nt51928-standard-merge-512k", "nt51928-standard-merge/families/nt51927-nt51928-v1.5.json", "nt51928-gen-flash", "NT51928")]
    [InlineData("ic/nt51929.yaml", "nt51929-standard-merge-256k", "nt51929-standard-merge/families/nt51929-nt51932.json", "nt51929-gen-flash", "NT51929")]
    [InlineData("ic/nt51929.yaml", "nt51932-standard-merge-256k", "nt51929-standard-merge/families/nt51929-nt51932.json", "nt51932-gen-flash", "NT51932")]
    [InlineData("ic/nt51950.yaml", "nt51950-standard-merge-256k", "nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json", "51950-dp-256k", "NT51950")]
    [InlineData("ic/nt51951.yaml", "nt51951-standard-merge-512k", "nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json", "51951-dp-512k", "NT51951")]
    public void CertifiedFamilyInputHasEqualDecodedValues(string file, string layoutId, string familyPath, string caseId, string memberId)
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", caseId);
        Assert.Equal(CanonicalGoldenTestDispositionKind.DirectFullOutput, CanonicalGoldenTestData.TestDisposition(goldenCase).Kind);
        FirmwareArtifactPayload[] inputs = ReadInputs(goldenCase, caseId);
        FirmwareFamilyResolutionDefinition product = IcMetadataProjectionComparisonTests.LoadFamily(familyPath);
        string mapId = layoutId == "nt51927-standard-merge-256k-nt51927-standard-merge-gen-flash" ? "nt51927-standard-merge-256k" : layoutId;
        FirmwareImageMap map = Assert.Single(product.ImageMaps, candidate => candidate.MapId == mapId);
        IcLayout layout = IcRuleRouteComparisonFixture.LoadCatalog().Ics[file].Layouts[layoutId];
        IcMetadataProjection projection = IcMetadataProjector.Project(layout);
        Dictionary<string, FirmwareMetadataStructure> expected = product.GetStructuresForMap(mapId)
            .ToDictionary(static structure => structure.StructureId, StringComparer.Ordinal);
        FirmwareMetadataStructure[] selected = [.. projection.Structures.Where(structure => expected.ContainsKey(structure.StructureId) &&
            inputs.Any(input => input.ArtifactId == structure.ArtifactBindingId))];
        Assert.NotEmpty(selected);
        FirmwareMetadataStructure[] originals = [.. selected.Select(structure => expected[structure.StructureId])];

        MetadataInspectionSnapshot baseline = Inspect(map, memberId, originals, inputs);
        MetadataInspectionSnapshot candidate = Inspect(map, memberId, selected, inputs);

        Assert.Equal(baseline.Results.Count, candidate.Results.Count);
        Assert.All(candidate.Results, result => Assert.Equal(MetadataInspectionState.Value, result.State));
        Assert.Equal(Values(baseline), Values(candidate));
        Assert.Equal(Relations(baseline), Relations(candidate));
        output.WriteLine($"{caseId}: compared {candidate.Results.Count} structures; missing/different identities remain blocked by the layout inventory.");
    }

    /// <summary>NT51925 has no certified direct output case; aliases and input-only evidence cannot supply this gate.</summary>
    [Fact]
    public void MissingCertifiedFamilyInputIsAnExplicitEvidenceGap()
    {
        using FileStream stream = File.OpenRead(Path.Combine(CanonicalGoldenTestData.Root, "manifest.json"));
        using JsonDocument manifest = JsonDocument.Parse(stream);
        JsonElement[] cases = [.. manifest.RootElement.GetProperty("cases").EnumerateArray().Select(entry =>
        {
            using FileStream caseStream = File.OpenRead(RepositoryPaths.PathFromRelative(CanonicalGoldenTestData.Root,
                entry.GetProperty("manifestPath").GetString()!));
            using JsonDocument document = JsonDocument.Parse(caseStream);
            return document.RootElement.Clone();
        })];

        Assert.DoesNotContain(cases, static row => row.GetProperty("ic").GetString() == "NT51925" &&
            row.GetProperty("directGolden").GetBoolean() && CanonicalGoldenTestData.TestDisposition(row).Kind is
                CanonicalGoldenTestDispositionKind.DirectFullOutput or CanonicalGoldenTestDispositionKind.AllowedByteDifference);
        output.WriteLine("BLOCKED: NT51925 has no certified direct family input. This assertion records the gap; it is not a decode parity pass.");
    }

    /// <summary>Certified A/B inputs compare both projected backup structures while missing primary locators remain blocked.</summary>
    [Fact]
    public void CertifiedAbBackupsUseTheSameInspectorAndDecodedValues()
    {
        const string caseId = "nt51950-ab-osd-d03t02-20260924";
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("ab-merge", caseId);
        Assert.Equal(CanonicalGoldenTestDispositionKind.DirectFullOutput, CanonicalGoldenTestData.TestDisposition(goldenCase).Kind);
        FirmwareArtifactPayload[] inputs = ReadInputs(goldenCase, caseId);
        FirmwareFamilyResolutionDefinition product = IcMetadataProjectionComparisonTests.LoadFamily("nt51950-ab-merge/families/nt51950-ab-merge.json");
        FirmwareImageMap map = Assert.Single(product.ImageMaps, static map => map.MapId == "nt51950-ab-merge-512k");
        IcLayout layout = IcRuleRouteComparisonFixture.LoadCatalog().Ics["ic/nt51950.yaml"].Layouts["nt51950-ab-merge-512k-ab-merge-banks"];
        IcMetadataProjection projected = IcMetadataProjector.Project(layout);
        FirmwareMetadataStructure[] backups = [.. projected.Structures.Where(static structure => structure.StructureId is "tp-a-fwconfig-backup" or "tp-b-fwconfig-backup")];
        FirmwareMetadataStructure[] originals = [.. product.GetStructuresForMap(map.MapId).Where(static structure => structure.StructureId is "tp-a-fwconfig-backup" or "tp-b-fwconfig-backup")];
        TopologySelection topology = new(1, "1 IC", TopologySelectionSource.Requested, "metadata-test");

        MetadataInspectionSnapshot baseline = Inspect(map, "NT51950", originals, inputs, "ab-merge", topology);
        MetadataInspectionSnapshot candidate = Inspect(map, "NT51950", backups, inputs, "ab-merge", topology);

        Assert.Equal(2, backups.Length);
        Assert.All(candidate.Results, static result => Assert.Equal(MetadataInspectionState.Value, result.State));
        Assert.Equal(Values(baseline), Values(candidate));
        Assert.Equal(Relations(baseline), Relations(candidate));
        Assert.False(projected.IsComplete);
        output.WriteLine("INCOMPLETE: two certified A/B backups compare; unknown integrity remains blocked.");
    }

    /// <summary>Certified Type-AB structures decode identically after declared allowed regions are supplied.</summary>
    [Fact]
    public void CertifiedTypeAbInputDecodesEqualMetadataAfterDeclaredPlacementFacts()
    {
        const string caseId = "nt51929-ab-t05-d06";
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("ab-merge", caseId);
        Assert.Equal(CanonicalGoldenTestDispositionKind.DirectFullOutput, CanonicalGoldenTestData.TestDisposition(goldenCase).Kind);
        FirmwareArtifactPayload[] inputs = ReadInputs(goldenCase, caseId);
        FirmwareFamilyResolutionDefinition product = IcMetadataProjectionComparisonTests.LoadFamily("nt51919-nt51929-nt51932-ab-merge/families/nt51919-nt51929-nt51932-ab-merge.json");
        FirmwareImageMap map = Assert.Single(product.ImageMaps, static map => map.MapId == "nt51929-ab-merge-512k");
        IcLayout layout = IcRuleRouteComparisonFixture.LoadCatalog().Ics["ic/nt51929.yaml"].Layouts["nt51929-ab-merge-512k-ab-merge-ic-count1"];
        IcMetadataProjection projected = IcMetadataProjector.Project(layout);
        TopologySelection topology = new(1, "1 IC", TopologySelectionSource.Requested, "metadata-test");

        MetadataInspectionSnapshot baseline = Inspect(map, "NT51929", [.. product.GetStructuresForMap(map.MapId)], inputs, "ab-merge", topology);

        Assert.Equal(4, baseline.Results.Count);
        Assert.All(baseline.Results, static result => Assert.Equal(MetadataInspectionState.Value, result.State));
        MetadataInspectionSnapshot candidate = Inspect(map, "NT51929", [.. projected.Structures], inputs, "ab-merge", topology);
        Assert.All(candidate.Results, static result => Assert.Equal(MetadataInspectionState.Value, result.State));
        Assert.Equal(Values(baseline), Values(candidate));
        Assert.Equal(Relations(baseline), Relations(candidate));
        Assert.Contains(projected.Errors, static error => error.Code == IcFileErrorCode.MissingField && error.Subject == "at.within");
        Assert.False(projected.IsComplete);
        output.WriteLine("INCOMPLETE: certified Type-AB structures compare; version-info formatted targets and unknown integrity remain blocked.");
    }

    private static FirmwareArtifactPayload[] ReadInputs(JsonElement goldenCase, string caseId)
    {
        return [.. goldenCase.GetProperty("artifacts").EnumerateArray().Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .Select(artifact =>
            {
                using FileStream stream = File.OpenRead(CanonicalGoldenTestData.ArtifactPath(artifact, caseId));
                using MemoryStream memory = new();
                stream.CopyTo(memory);
                return new FirmwareArtifactPayload(artifact.GetProperty("artifactId").GetString()!, memory.ToArray());
            })];
    }

    private static MetadataInspectionSnapshot Inspect(FirmwareImageMap sourceMap, string memberId,
        FirmwareMetadataStructure[] structures, FirmwareArtifactPayload[] inputs, string modeId = "standard-merge", TopologySelection? topology = null)
    {
        // A test-only isolated map exercises exactly these structures through
        // the inspector. It grants no support, topology, or production admission.
        FirmwareMetadataSet set = new("inspection", structures, ["certified-input"]);
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect(sourceMap.MapId, sourceMap.AddressSpaceId,
            sourceMap.Applicability, sourceMap.CoveragePolicy, sourceMap.RegionSets, [set], sourceMap.EvidenceRefs);
        FirmwareFamilyResolutionDefinition family = new("metadata-projection-inspection", "1.0.0", new string('e', 64), [map], [set]);
        FirmwareMapResolutionResult resolution = family.ResolveMap(new FirmwareMapResolutionInputs(memberId, modeId, map.CapacityBytes, topology, inputs));
        ResolvedFirmwareImageMap resolved = Assert.IsType<ResolvedFirmwareImageMap>(resolution.ResolvedMap);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = Assert.Single(map.MetadataSetBindings,
            candidate => candidate.EffectiveKey.MemberId == memberId);
        MetadataPlanEntry[] entries = [.. structures.Select(structure => new MetadataPlanEntry(structure.StructureId,
            structure.ArtifactBindingId, structure.ArtifactBindingId, family, resolved, binding, structure,
            structure.Fields.Select(static field => field.FieldId), [MetadataReferencePurpose.Inspection]))];
        ResolvedMetadataPlan plan = new MetadataPlanDefinition(entries).Resolve(new ResolutionToken("metadata-projection:certified-input"));
        return FirmwareMetadataInspector.Inspect(plan, inputs);
    }

    private static FirmwareDecodedMetadataFact[] Values(MetadataInspectionSnapshot snapshot)
    {
        return [.. snapshot.Results.OrderBy(static result => result.PlanEntry.Definition.StructureDefinition.StructureId, StringComparer.Ordinal)
            .SelectMany(static result => (result.Resolution?.Resolved ?? throw new InvalidDataException("Certified structure did not decode."))
                .DecodedStructure.Facts.OrderBy(static fact => fact.FieldId, StringComparer.Ordinal))];
    }

    private static FirmwareDecodedMetadataRelation[] Relations(MetadataInspectionSnapshot snapshot)
    {
        return [.. snapshot.Results.OrderBy(static result => result.PlanEntry.Definition.StructureDefinition.StructureId, StringComparer.Ordinal)
            .SelectMany(static result => (result.Resolution?.Resolved ?? throw new InvalidDataException("Certified structure did not decode."))
                .DecodedStructure.Relations)];
    }
}
