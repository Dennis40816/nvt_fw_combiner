// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Firmware;

public sealed partial class FirmwareFamilyResolutionDefinition
{
    /// <summary>Decodes an exact canonical map binding without asserting a family identity.</summary>
    public static FirmwareMetadataStructureResolution ResolvePhysicalMetadataStructure(
        FirmwareImageMap map, FirmwareMetadataStructure structure, FirmwareMapResolutionInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(structure);
        return ResolvePhysicalMetadataStructures(map, [structure], inputs)[0];
    }

    /// <summary>Checks one physical map and decodes its exact selected structures in request order.</summary>
    public static IReadOnlyList<FirmwareMetadataStructureResolution> ResolvePhysicalMetadataStructures(
        FirmwareImageMap map, IEnumerable<FirmwareMetadataStructure> structures, FirmwareMapResolutionInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(inputs);
        if (!map.Applicability.MemberIds.Contains(inputs.MemberId, StringComparer.Ordinal) ||
            !map.Applicability.ModeIds.Contains(inputs.ModeId, StringComparer.Ordinal) ||
            inputs.CapacityBytes != map.CapacityBytes ||
            !map.Applicability.TopologyRequirement.Matches(inputs.RequestedTopology))
        {
            throw new ArgumentException("Physical metadata inputs must match the declared member, mode, capacity and topology.", nameof(inputs));
        }
        FirmwareMetadataStructure[] selected = [.. structures];
        foreach (FirmwareMetadataStructure structure in selected)
        {
            if (!map.MetadataSetBindings.Any(binding => binding.EffectiveKey.MemberId == inputs.MemberId &&
                binding.Value.Structures.Any(candidate => ReferenceEquals(candidate, structure))))
            {
                throw new ArgumentException("Metadata resolution requires an exact applicable map structure.", nameof(structures));
            }
        }
        ValidatePhysicalMetadataMap(map);
        return ResolveMetadataStructuresCore(map, selected, inputs.Artifacts, inputs);
    }

    /// <summary>Validates canonical metadata locators and prerequisite closure without creating a family identity.</summary>
    public static void ValidatePhysicalMetadataMap(FirmwareImageMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        FirmwareMetadataStructure[] structures = [.. map.MetadataSetBindings
            .GroupBy(static binding => binding.CanonicalFactId, StringComparer.Ordinal)
            .SelectMany(static group => group.First().Value.Structures)
            .OrderBy(static structure => structure.StructureId, StringComparer.Ordinal)];
        ValidateCandidate(map, structures);
        FirmwareNvtEndFlag.RequireConsistentDeclaration(map.MapId, structures);
    }
}
