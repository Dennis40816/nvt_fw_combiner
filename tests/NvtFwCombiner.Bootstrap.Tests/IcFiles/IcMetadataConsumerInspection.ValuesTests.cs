// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete inspector results and invariant formatted fields by value.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{
    private static void EqualSnapshots(MetadataInspectionSnapshot expected, MetadataInspectionSnapshot actual)
    {
        Assert.Equal(expected.ResolutionToken, actual.ResolutionToken);
        Assert.Equal(expected.AuthoringRevision, actual.AuthoringRevision);
        Assert.Equal(expected.ArtifactIdentities, actual.ArtifactIdentities);
        Assert.Equal(expected.Results.Count, actual.Results.Count);
        foreach ((MetadataInspectionResult left, MetadataInspectionResult right) in expected.Results.Zip(actual.Results))
        {
            Assert.Equal((left.State, left.Readiness, left.NextAction, left.PlanEntry.State),
                (right.State, right.Readiness, right.NextAction, right.PlanEntry.State));
            EqualEntries(left.PlanEntry.Definition, right.PlanEntry.Definition);
            EqualResolutions(left.Resolution, right.Resolution);
        }

        EqualFormatted(FirmwareMetadataInspectionFormatter.Format(expected), FirmwareMetadataInspectionFormatter.Format(actual));
    }

    private static void EqualEntries(MetadataPlanEntry left, MetadataPlanEntry right)
    {
        Assert.Equal((left.BindingId, left.SpaceId, left.SlotId, left.MemberId),
            (right.BindingId, right.SpaceId, right.SlotId, right.MemberId));
        Assert.Equal((left.FamilyDefinition.FamilyId, left.FamilyDefinition.FamilyVersion, left.FamilyDefinition.FamilyContentHash),
            (right.FamilyDefinition.FamilyId, right.FamilyDefinition.FamilyVersion, right.FamilyDefinition.FamilyContentHash));
        Assert.Equal((left.ImageMap.MapId, left.ImageMap.AddressSpaceId, left.ImageMap.CapacityBytes),
            (right.ImageMap.MapId, right.ImageMap.AddressSpaceId, right.ImageMap.CapacityBytes));
        Assert.Equal((left.ResolvedMap.ModeId, left.ResolvedMap.TopologySelection),
            (right.ResolvedMap.ModeId, right.ResolvedMap.TopologySelection));
        Assert.Equal((left.ResolvedMap.DisplayName, left.ResolvedMap.ResolutionFingerprint,
                left.ResolvedMap.CommonFirmwareVersion, left.ResolvedMap.NvtEndFlagResolution),
            (right.ResolvedMap.DisplayName, right.ResolvedMap.ResolutionFingerprint,
                right.ResolvedMap.CommonFirmwareVersion, right.ResolvedMap.NvtEndFlagResolution));
        Assert.Equal(left.ResolvedMap.ArtifactIdentities, right.ResolvedMap.ArtifactIdentities);
        Assert.Equal(left.TargetReferences, right.TargetReferences);
        Assert.Equal(left.FieldIds, right.FieldIds);
        Assert.Equal(left.Purposes, right.Purposes);
        Assert.Equal(left.EvidenceRefs, right.EvidenceRefs);
        Assert.Null(left.FullImageContext);
        Assert.Null(right.FullImageContext);
        Assert.Null(left.FullImageBinding);
        Assert.Null(right.FullImageBinding);
        Assert.Empty(IcMetadataStructuralComparer.Differences(left.StructureDefinition, right.StructureDefinition));
        Assert.Equal(left.MetadataSetBinding.EffectiveKey, right.MetadataSetBinding.EffectiveKey);
        Assert.Equal(left.MetadataSetBinding.DirectSourceKey, right.MetadataSetBinding.DirectSourceKey);
        Assert.Equal(left.MetadataSetBinding.Value.MetadataSetId, right.MetadataSetBinding.Value.MetadataSetId);
        Assert.Equal(left.MetadataSetBinding.Value.EvidenceRefs, right.MetadataSetBinding.Value.EvidenceRefs);
    }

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

    private static void EqualFormatted(FormattedMetadataInspectionSnapshot expected, FormattedMetadataInspectionSnapshot actual)
    {
        Assert.Equal((expected.ResolutionToken, expected.AuthoringRevision), (actual.ResolutionToken, actual.AuthoringRevision));
        Assert.Equal(expected.Structures.Count, actual.Structures.Count);
        foreach ((FormattedMetadataStructure left, FormattedMetadataStructure right) in expected.Structures.Zip(actual.Structures))
        {
            Assert.Equal((left.BindingId, left.MapId, left.ArtifactBindingId, left.StructureId, left.State,
                    left.Readiness, left.Failure, left.ArtifactIdentity, left.AddressedRange),
                (right.BindingId, right.MapId, right.ArtifactBindingId, right.StructureId, right.State,
                    right.Readiness, right.Failure, right.ArtifactIdentity, right.AddressedRange));
            Assert.Equal(left.Fields, right.Fields);
        }
    }
}
