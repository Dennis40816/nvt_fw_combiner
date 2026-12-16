// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete inspector results and invariant formatted fields by value.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{

    internal static void EqualResolutions(FirmwareMetadataStructureResolution? expected, FirmwareMetadataStructureResolution? actual)
    {
        if (expected is null)
        {
            Assert.Null(actual);
            return;
        }

        Assert.NotNull(actual);
        Assert.Equal((expected.MapId, expected.ArtifactBindingId, expected.MetadataStructureId, expected.Status,
                expected.Failure, expected.ObservedMarkerMatchCount, expected.Prerequisite),
            (actual.MapId, actual.ArtifactBindingId, actual.MetadataStructureId, actual.Status,
                actual.Failure, actual.ObservedMarkerMatchCount, actual.Prerequisite));
        if (expected.Resolved is not { } left)
        {
            Assert.Null(actual.Resolved);
            return;
        }

        FirmwareResolvedMetadataStructure right = Assert.IsType<FirmwareResolvedMetadataStructure>(actual.Resolved);
        Assert.Equal((left.MapId, left.ArtifactIdentity), (right.MapId, right.ArtifactIdentity));
        Assert.Empty(IcMetadataStructuralComparer.Differences(left.StructureDefinition, right.StructureDefinition));
        Assert.Equal((left.LocatorOutcome.LocatorKind, left.LocatorOutcome.ResolvedRange,
                left.LocatorOutcome.MarkerMatchCount, left.LocatorOutcome.SelectedMarkerStart),
            (right.LocatorOutcome.LocatorKind, right.LocatorOutcome.ResolvedRange,
                right.LocatorOutcome.MarkerMatchCount, right.LocatorOutcome.SelectedMarkerStart));
        Assert.Equal((left.DecodedStructure.ArtifactBindingId, left.DecodedStructure.MetadataStructureId),
            (right.DecodedStructure.ArtifactBindingId, right.DecodedStructure.MetadataStructureId));
        Assert.Equal(left.DecodedStructure.Facts, right.DecodedStructure.Facts);
        Assert.Equal(left.DecodedStructure.Relations, right.DecodedStructure.Relations);
        Assert.Equal(left.Fields.Select(static field => (field.Field.FieldId, field.Applicability, field.Value)),
            right.Fields.Select(static field => (field.Field.FieldId, field.Applicability, field.Value)));
    }

}
