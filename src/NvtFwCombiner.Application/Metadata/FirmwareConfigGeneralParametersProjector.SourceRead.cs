// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Metadata;

public static partial class FirmwareConfigGeneralParametersProjector
{
    private static FirmwareConfigGeneralParametersFacts? ReadFacts(ResolvedMetadataPlan plan,
        ReadOnlyMemory<byte> image, long expectedStructureStart,
        out MetadataPlanEntry? entry, out FirmwareResolvedMetadataStructure? resolved)
    {
        ArgumentNullException.ThrowIfNull(plan);
        entry = null;
        resolved = null;
        MetadataPlanEntry[] entries =
        [
            .. plan.Entries.Select(static item => item.Definition)
                .Where(candidate => StringComparer.Ordinal.Equals(candidate.StructureDefinition.Definition.DefinitionId,
                    FirmwareConfigGeneralParametersContract.StructureId))
                .Take(2),
        ];
        if (entries.Length != 1)
        {
            return null;
        }

        entry = entries[0];
        if (plan.Definition.FullImageContext is { } fullImage)
        {
            if (image.Length != fullImage.View.ImageMap.CapacityBytes) { return null; }
            MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.InspectFullImage(plan,
                new FirmwareArtifactPayload(entry.SpaceId, image.Span));
            resolved = FindSingle(snapshot, entry.BindingId)?.Resolution?.Resolved;
        }
        else
        {
            if (image.Length > entry.ImageMap.CapacityBytes ||
                !StringComparer.Ordinal.Equals(entry.SpaceId, entry.StructureDefinition.ArtifactBindingId))
            {
                return null;
            }
            FirmwareMapResolutionInputs inputs = new FirmwareMapResolutionInputs(entry.MemberId, entry.ModeId,
                entry.ImageMap.CapacityBytes, requestedTopology: entry.IcContext?.TopologySelection,
                [new FirmwareArtifactPayload(entry.SpaceId, image.Span)]);
            resolved = entry.ResolveStructure(inputs).Resolved;
        }
        return resolved is null || resolved.LocatorOutcome.ResolvedRange.Range.Start != expectedStructureStart ||
            !TryProjectDecoded(resolved.DecodedStructure, entry.StructureDefinition, out FirmwareConfigGeneralParametersFacts facts)
            ? null
            : entry.StructureDefinition.Fields.Any(static field =>
                field.FieldId == FirmwareConfigGeneralParametersContract.EventBufferFormatVersion)
                ? facts : facts with { EventBufferFormatVersion = null };
    }
}
