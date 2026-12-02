// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Bootstrap.Tests.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the authoring definition through existing metadata and AB version consumers.</summary>
public sealed class IcVersionFormatDecodeTests(IcMetadataComparisonFixture fixture)
    : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>Named major, minor and Jira parts preserve DecodeDpRegion values, including absent Jira.</summary>
    [Theory]
    [InlineData(0x34, 0x12, 0xA2, 0x234)]
    [InlineData(0x00, 0x12, 0xA0, 0x000)]
    [InlineData(0xFF, 0xFF, 0xFF, 0xFFF)]
    public void ExpandedDefinitionMatchesExistingDpDecoder(byte low, byte major, byte packed, int tracker)
    {
        IcLayout layout = fixture.Catalog.Ics["ic/nt51929.yaml"].Layouts["nt51929-standard-merge-256k"];
        IcLocatedField field = Assert.Single(layout.Fields, static candidate => candidate.Id == "dpcmi");
        IcMetadataProjection projection = Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(
            IcMetadataProjector.ProjectField(layout, field)).Value;
        FirmwareMetadataStructure structure = Assert.Single(projection.Structures);
        FirmwareFamilyResolutionDefinition family = fixture.Families["nt51929-standard-merge/families/nt51929-nt51932.json"];
        FirmwareImageMap map = Assert.Single(family.ImageMaps, static candidate => candidate.MapId == "nt51929-standard-merge-256k");
        ResolvedMetadataPlan plan = IcMetadataComparisonFixture.ConsumerPlan(map, "NT51929", [structure]);
        CompiledComposition composition = BuiltInCompositionTestProfiles.AbMerge(
            "NT51929", "nt51929-ab-merge-512k", 0x80000).Composition;
        FirmwareRegion carrier = Assert.Single(
            CompiledInputArtifactObservationService.GetDeclaredDpVersionCarriers(composition),
            static item => item.Kind == CompiledInputVersionKind.DpA).Region
            ?? throw new InvalidDataException("Missing declared DP carrier.");
        byte[] bytes = new byte[0x80000];
        ReadOnlySpan<byte> registers = [low, major, packed];
        registers.CopyTo(bytes.AsSpan(checked((int)carrier.Range.Start)));

        MetadataInspectionSnapshot inspected = FirmwareMetadataInspector.Inspect(plan,
            [new FirmwareArtifactPayload(structure.ArtifactBindingId, bytes)]);
        CompiledInputVersionObservation observed = CompiledInputArtifactObservationService.DecodeDpRegion(
            composition, CompiledInputVersionKind.DpA, carrier.RegionId, bytes);

        Assert.True(DpcmiMetadataProjector.TryProject(inspected, out DpcmiMetadataFacts facts));
        Assert.Equal((observed.Major, observed.Minor), ((byte?)facts.MajorVersion, (byte?)facts.MinorVersion));
        Assert.Equal((ushort)tracker, facts.JiraNumber);
        Assert.Equal(tracker == 0 ? null : (ushort?)tracker, observed.TrackerId);
        Assert.Equal(observed.TrackerId.HasValue, facts.JiraBadge is not null);
    }
}
