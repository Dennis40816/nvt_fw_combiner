// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Metadata;

/// <summary>Projects the profile-selected BKL MCU version from the captured LDC input.</summary>
public static class LdcVersionMetadataProjector
{
    /// <summary>Returns the single decoded version byte, or null when the LDC binding has no value.</summary>
    public static byte? Read(MetadataInspectionSnapshot? snapshot)
    {
        MetadataInspectionResult? result = snapshot?.Results.SingleOrDefault(static result =>
            result.PlanEntry.Definition.SpaceId == CompositionAddressSpaceIds.LdcInput &&
            result.PlanEntry.Definition.StructureDefinition.Definition.DefinitionId == "ldc-version" &&
            result.PlanEntry.Definition.Purposes.Contains(MetadataReferencePurpose.Version));
        FirmwareMetadataValue? value = result is { State: MetadataInspectionState.Value }
            ? result.Resolution?.Resolved?.DecodedStructure.Facts
                .SingleOrDefault(static fact => fact.FieldId == "ldc-version")?.Value
            : null;
        return value is { Kind: FirmwareMetadataValueKind.UnsignedInteger, UnsignedIntegerValue: <= byte.MaxValue }
            ? (byte)value.UnsignedIntegerValue.Value : null;
    }
}
