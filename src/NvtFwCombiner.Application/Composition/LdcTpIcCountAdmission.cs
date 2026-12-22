// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Admits the one observed TP IC count that selects the profile's optional LDC windows.</summary>
public static class LdcTpIcCountAdmission
{
    /// <summary>
    /// Reads the canonical FWConfig Backup <c>u8Chip_Num</c> of every TP input of the workflow and
    /// refuses an unreadable or unsupported count, or AB TP inputs that declare different counts.
    /// A compile that has not captured every TP input yet (route recognition, classification, partial selection)
    /// returns no issue and count 0: the count stays undecided and the caller keeps the declared plan.
    /// TP is a required input, so every build compiles again with the TP bytes and passes this admission.
    /// </summary>
    public static CompositionIssue? Assess(string workflowId,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical,
        IReadOnlyList<FirmwareArtifactPayload> artifacts, out long count)
    {
        ArgumentNullException.ThrowIfNull(physical);
        ArgumentNullException.ThrowIfNull(artifacts);
        bool ab = workflowId == ExperienceIds.AbMerge;
        (string StructureId, string SlotId)[] sources = ab
            ? [("tp-a-fwconfig-backup", CompositionAddressSpaceIds.TpAInput), ("tp-b-fwconfig-backup", CompositionAddressSpaceIds.TpBInput)]
            : [(FirmwareConfigGeneralParametersContract.StructureId, CompositionAddressSpaceIds.TpInput)];
        count = 0;
        if (!sources.All(source => artifacts.Any(artifact => artifact.ArtifactId == source.SlotId)))
        {
            return null;
        }
        long[] counts = [.. sources.Select(source => Read(physical, artifacts, source.StructureId, source.SlotId))];
        for (int index = 0; index < sources.Length; index++)
        {
            if (counts[index] == 0)
            {
                return ab
                    ? new CompositionIssue("AB_LDC_TP_IC_COUNT_UNREADABLE",
                        $"Selected LDC requires a readable {sources[index].SlotId} observed-ic-count of 1 or 2.", sources[index].SlotId)
                    : new CompositionIssue("STANDARD_LDC_TP_IC_COUNT_UNREADABLE",
                        "Selected LDC requires a readable TP observed-ic-count of 1 or 2.", CompositionAddressSpaceIds.TpInput);
            }
        }
        if (counts.Distinct().Count() != 1)
        {
            return new CompositionIssue("AB_LDC_TP_IC_COUNT_MISMATCH",
                $"Selected LDC requires TP-A and TP-B to declare the same IC count, but TP-A declares {counts[0]} and TP-B declares {counts[1]}.",
                CompositionAddressSpaceIds.TpBInput);
        }
        count = counts[0];
        return null;
    }

    private static long Read(FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical,
        IReadOnlyList<FirmwareArtifactPayload> artifacts, string structureId, string slotId)
    {
        FirmwareMetadataStructure? structure = physical.ImageMap.MetadataSetBindings
            .Where(binding => binding.EffectiveKey.MemberId == physical.MemberId)
            .SelectMany(static binding => binding.Value.Structures)
            .FirstOrDefault(item => item.StructureId == structureId && item.ArtifactBindingId == slotId);
        FirmwareMetadataStructureResolution? resolution = structure is null ? null
            : FirmwareFamilyResolutionDefinition.ResolvePhysicalMetadataStructure(physical.ImageMap, structure,
                new FirmwareMapResolutionInputs(physical.MemberId, physical.ModeId, physical.CapacityBytes,
                    physical.TopologySelection, artifacts));
        FirmwareDecodedMetadataFact? fact = resolution?.Resolved?.DecodedStructure.Facts
            .FirstOrDefault(static item => item.FieldId == FirmwareConfigGeneralParametersContract.ObservedIcCount);
        return fact?.Value is { Kind: FirmwareMetadataValueKind.UnsignedInteger, UnsignedIntegerValue: 1 or 2 } value
            ? checked((long)value.UnsignedIntegerValue.Value) : 0;
    }
}
