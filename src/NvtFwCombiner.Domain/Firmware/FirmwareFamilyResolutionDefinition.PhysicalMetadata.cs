// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Firmware;

public sealed partial class FirmwareFamilyResolutionDefinition
{
    /// <summary>Decodes an exact canonical map binding without asserting a family identity.</summary>
    public static FirmwareMetadataStructureResolution ResolvePhysicalMetadataStructure(
        FirmwareImageMap map, FirmwareMetadataStructure structure, FirmwareMapResolutionInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(structure);
        ArgumentNullException.ThrowIfNull(inputs);
        if (!map.MetadataSetBindings.Any(binding => binding.EffectiveKey.MemberId == inputs.MemberId &&
            binding.Value.Structures.Any(candidate => ReferenceEquals(candidate, structure))))
        {
            throw new ArgumentException("Metadata resolution requires an exact applicable map structure.", nameof(structure));
        }
        ValidatePhysicalMetadataMap(map);
        return ResolveMetadataStructureCore(map, structure, inputs.Artifacts, inputs.RequestedTopology);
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
