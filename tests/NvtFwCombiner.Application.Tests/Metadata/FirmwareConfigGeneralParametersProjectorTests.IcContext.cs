// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;

namespace NvtFwCombiner.Application.Tests.Metadata;

/// <summary>Checks the event-buffer observation of an IC entry.</summary>
public sealed partial class FirmwareConfigGeneralParametersProjectorTests
{
    /// <summary>An IC reader publishes the event-buffer byte under its admitted tree identity.</summary>
    [Theory]
    [InlineData(null, 1, 0xA3)]
    [InlineData(FirmwareConfigGeneralParametersContract.EventBufferFormatVersion, 1, null)]
    [InlineData(null, 2, null)]
    public void IcEventBufferObservationRetainsExactSourceIdentity(string? omittedFieldId, int eventFieldWidth, int? expectedValue)
    {
        MetadataInspectionResult inspection = Assert.Single(CreateSnapshot(omittedFieldId, eventFieldWidth: eventFieldWidth).Results);
        MetadataPlanEntry entry = inspection.PlanEntry.Definition;
        ResolvedMetadataPlan plan = new MetadataPlanDefinition([entry], IcMetadataTestEntries.Source(entry.IcContext!))
            .Resolve(new ResolutionToken("synthetic"));
        byte[] image = CreateArtifactBytes(true, 0x10, 1);
        long start = inspection.Resolution?.Resolved?.LocatorOutcome.ResolvedRange.Range.Start ??
            throw new InvalidOperationException("The synthetic observation must resolve.");

        Assert.NotNull(FirmwareConfigGeneralParametersProjector.ReadFacts(plan, image, start, out _, out _));
        CanonicalGeneralParametersObservation observation = Assert.IsType<CanonicalGeneralParametersObservation>(
            FirmwareConfigGeneralParametersProjector.ReadObservation(plan, image, start));
        Assert.Equal((byte?)expectedValue, observation.EventBuffer?.Value);
        Assert.Equal((byte?)expectedValue, observation.Facts.EventBufferFormatVersion);
        if (observation.EventBuffer is { } eventBuffer)
        {
            Assert.Equal(entry.IcContext!.IcIdentity!.Receipt.Tree.TreeDigest,
                eventBuffer.FamilyContentHash);
            Assert.Equal(entry.StructureDefinition.StructureId, eventBuffer.StructureId);
            Assert.Equal(entry.StructureDefinition.Definition.DefinitionId, eventBuffer.DefinitionId);
            Assert.Equal(entry.SpaceId, eventBuffer.ArtifactBindingId);
            // The reported range is the byte the value came from.
            Assert.Equal(1, eventBuffer.FieldRange.Range.Length);
            Assert.Equal(eventBuffer.Value, image[checked((int)eventBuffer.FieldRange.Range.Start)]);
        }
    }
}
