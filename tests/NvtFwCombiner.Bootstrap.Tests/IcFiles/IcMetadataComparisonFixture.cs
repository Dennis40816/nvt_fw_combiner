// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;
using ResolvedFirmwareImageMap = NvtFwCombiner.Domain.Firmware.FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Reuse IcRuleRouteComparisonFixture's source loader; extend only the xUnit
// lifetime of its immutable snapshots, without a second loader or normalizer.
/// <summary>Shares one immutable source snapshot across the layout comparison cases.</summary>
public sealed partial class IcMetadataComparisonFixture
{
    /// <summary>Loads each catalog and product family once without executing firmware.</summary>
    public IcMetadataComparisonFixture()
    {
        Catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        Families = IcMetadataComparisonInventory.Rows().Select(static row => row.Family).Distinct(StringComparer.Ordinal)
            .ToImmutableDictionary(static path => path, IcMetadataProjectionComparisonTests.LoadFamily, StringComparer.Ordinal);
    }

    internal IcRuleCatalog Catalog { get; }

    internal ImmutableDictionary<string, FirmwareFamilyResolutionDefinition> Families { get; }

    internal IcMetadataProjection Project(string file, string layoutId)
    {
        return IcMetadataProjector.Project(Catalog.Ics[file].Layouts[layoutId]);
    }

    internal static FirmwareArtifactPayload[] ReadCertifiedInputs(string workflow, string caseId)
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(workflow, caseId);
        Assert.Equal(CanonicalGoldenTestDispositionKind.DirectFullOutput, CanonicalGoldenTestData.TestDisposition(goldenCase).Kind);
        return [.. goldenCase.GetProperty("artifacts").EnumerateArray()
            .Where(static artifact => artifact.GetProperty("role").GetString() == "input")
            .Select(artifact => new FirmwareArtifactPayload(
                artifact.GetProperty("artifactId").GetString() ?? throw new InvalidDataException("Missing artifact id."),
                ReadArtifact(artifact, caseId)))];
    }

    internal static byte[] ReadArtifact(JsonElement artifact, string caseId)
    {
        using FileStream stream = File.OpenRead(CanonicalGoldenTestData.ArtifactPath(artifact, caseId));
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    internal static void VerifyCertifiedFields(ResolvedMetadataPlan plan,
        MetadataInspectionSnapshot expected, MetadataInspectionSnapshot actual,
        IReadOnlyList<FirmwareArtifactPayload> inputs)
    {
        Assert.Equivalent(expected.Notices, actual.Notices, strict: true);
        foreach ((MetadataInspectionResult baseline, MetadataInspectionResult candidate) in expected.Results.Zip(actual.Results))
        {
            if (baseline.Resolution?.Resolved is not { } source) { continue; }
            FirmwareResolvedMetadataStructure projected = Assert.IsType<FirmwareResolvedMetadataStructure>(candidate.Resolution?.Resolved);
            Assert.Equal(source.LocatorOutcome.UsesNvtEndFlagFallback, projected.LocatorOutcome.UsesNvtEndFlagFallback);
            FirmwareArtifactPayload input = Assert.Single(inputs, item => item.Identity == source.ArtifactIdentity);
            if (projected.StructureDefinition.Definition.DefinitionId == FirmwareConfigGeneralParametersContract.StructureId)
            {
                Assert.Same(projected, plan.ReadSource(candidate.PlanEntry.Definition, input.Bytes.ToArray(), actual));
            }
            Assert.Equal(source.StructureDefinition.Fields.Count, projected.DecodedStructure.Facts.Count);
            foreach ((FirmwareMetadataField field, FirmwareDecodedMetadataFact fact) in
                source.StructureDefinition.Fields.Zip(projected.DecodedStructure.Facts))
            {
                int start = checked((int)(source.LocatorOutcome.ResolvedRange.Range.Start + field.Range.Start));
                Assert.Equal(field.FieldId, fact.FieldId);
                Assert.True(field.TryDecode(input.Bytes.Slice(start, field.WidthBytes), out FirmwareMetadataValue? value));
                Assert.Equal(value, fact.Value);
            }
        }
    }

    internal static ResolvedMetadataPlan ConsumerPlan(FirmwareImageMap sourceMap, string memberId,
        IEnumerable<FirmwareMetadataStructure> structures, TopologySelection? topology = null,
        IEnumerable<IcMetadataBindingProjection>? references = null)
    {
        // Compare every retained legacy structure. The inventory pins the exact added LDC declaration;
        // Nt51951LdcVersionTests exercises its selected-byte behavior independently.
        FirmwareMetadataStructure[] selected = [.. structures.Where(structure =>
            !IcMetadataComparisonInventory.HasLdcVersionDifference(sourceMap.MapId) || structure.StructureId != "ldc-version")
            .Select(structure =>
            ApplyFixedEndFlagAmendment(sourceMap, structure))];
        if (selected.Length == 0)
        {
            return MetadataPlanDefinition.Empty.Resolve(new ResolutionToken("metadata-consumer-comparison"));
        }

        FirmwareMetadataSet set = new("consumer-comparison", selected, ["consumer-comparison"]);
        // This shell fixes the map under comparison. It does not test map selection,
        // Common FW slot selection, support, source identity, or execution admission.
        // Locators, field applicability, assertions and prerequisite resolution stay intact.
        FirmwareMapApplicability applicability = new(sourceMap.Applicability.MemberIds,
            sourceMap.Applicability.ModeIds, sourceMap.Applicability.TopologyRequirement, sourceMap.CapacityBytes);
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect(sourceMap.MapId, sourceMap.AddressSpaceId,
            applicability, sourceMap.CoveragePolicy, sourceMap.RegionSets, [set], sourceMap.EvidenceRefs);
        FirmwareFamilyResolutionDefinition family = new("metadata-consumer-comparison", "1.0.0", new string('e', 64), [map], [set]);
        FirmwareMapResolutionInputs inputs = new(memberId, applicability.ModeIds[0], map.CapacityBytes, topology, []);
        FirmwareMapResolutionResult resolution = family.ResolveMapWithinForProfile(inputs,
            new HashSet<string>(StringComparer.Ordinal) { map.MapId }, new HashSet<string>(StringComparer.Ordinal));
        ResolvedFirmwareImageMap resolved = Assert.IsType<ResolvedFirmwareImageMap>(resolution.ResolvedMap);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = Assert.Single(map.MetadataSetBindings,
            candidate => candidate.EffectiveKey.MemberId == memberId);
        IcMetadataBindingProjection[] bindings = references is null ? [] : [.. references];
        MetadataPlanEntry[] entries = [.. selected.Select(structure => new MetadataPlanEntry(structure.StructureId,
            structure.ArtifactBindingId, structure.ArtifactBindingId, family, resolved, binding, structure,
            Targets(structure, bindings), [MetadataReferencePurpose.Inspection, MetadataReferencePurpose.Formatting], []))];
        return new MetadataPlanDefinition(entries).Resolve(new ResolutionToken("metadata-consumer-comparison"));
    }

    // The byte decoder remains independently retained JSON. Only the owner-approved read declaration is amended;
    // EveryMappedLayoutHasExactDifferencesAndTypedBlockers separately pins every old/new locator difference.
    internal static FirmwareMetadataStructure ApplyFixedEndFlagAmendment(
        FirmwareImageMap map, FirmwareMetadataStructure structure)
    {
        long? end = map.Applicability.MemberIds[0] switch
        {
            "NT51917" or "NT51927" or "NT51928" => 0x35000,
            "NT51923" or "NT51926" => 0x3C000,
            _ => null,
        };
        if (end is null || structure.Locator is not FirmwareMarkerRelativeLocator { MarkerBytes.Hex: "004e5654" } marker)
        {
            return structure;
        }
        FirmwareAddressedRange declared = new("flash", new ByteRange(end.Value - 4, 4));
        FirmwareAddressedRange[] permitted = [new FirmwareAddressedRange("flash", new ByteRange(0, end.Value)), declared];
        Assert.Contains(marker.SearchRange, permitted);
        return new FirmwareMetadataStructure(structure.StructureId, structure.ArtifactBindingId, structure.Definition,
            new FirmwareMarkerRelativeLocator(declared, marker.MarkerBytes.Bytes, marker.Selection,
                marker.ResultOffset, marker.AllowedResultRegionId));
    }

    internal static FirmwareMetadataReferenceTarget[] Targets(FirmwareMetadataStructure structure,
        IReadOnlyList<IcMetadataBindingProjection> bindings)
    {
        List<FirmwareMetadataReferenceTarget> targets = [.. structure.Fields.Select(static field =>
            new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, field.FieldId))];
        if (structure.Definition.TypedDefinition is FirmwareTpFlashHeaderDefinition header)
        {
            targets.AddRange(header.Spans.Select(static span => new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Span, span.SpanId)));
            targets.AddRange(header.FieldSeries.Select(static series => new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Series, series.SeriesId)));
            targets.AddRange(header.FieldGroups.Select(static group => new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Group, group.GroupId)));
        }

        targets.AddRange(bindings.Where(binding => binding.StructureId == structure.StructureId).SelectMany(static binding => binding.Targets));
        return [.. targets.Distinct()];
    }

    internal static TopologySelection? MapTopology(FirmwareImageMap map)
    {
        TopologyRequirement requirement = map.Applicability.TopologyRequirement;
        return requirement.Kind switch
        {
            TopologyRequirementKind.None => null,
            TopologyRequirementKind.SingleChip => Topology(1),
            TopologyRequirementKind.Cascade => Topology(requirement.MinimumChipCount ?? 2),
            TopologyRequirementKind.ExactCount => Topology(requirement.ExactChipCount ?? throw new InvalidDataException("Missing exact count.")),
            _ => throw new InvalidDataException("Unknown topology requirement."),
        };
    }

    internal static TopologySelection Topology(int count)
    {
        return new(count, "consumer-comparison", TopologySelectionSource.Requested, "consumer-comparison");
    }

    internal FirmwareFamilyResolutionDefinition FormatFamily(FirmwareAbFormatPolicy? policy)
    {
        FirmwareFamilyResolutionDefinition product = Families["nt51950-ab-merge/families/nt51950-ab-merge.json"];
        // Only the policy is substituted: maps, metadata, relationships and source identity
        // are the product owners. This is a policy consumer test, not IC map publication.
        return new(product.FamilyId, product.FamilyVersion, product.FamilyContentHash,
            product.ImageMaps, product.MetadataSets, product.CapabilityBindings, product.FamilyRelationships, policy);
    }
}
