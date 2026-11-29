// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    private static void AddStructures(IcLocatedField field, ImmutableArray<FirmwareMetadataStructure> projected,
        List<FirmwareMetadataStructure> structures,
        Dictionary<string, (string SourceId, FirmwareMetadataStructureDefinition Definition)> definitions,
        List<IcFileError> errors)
    {
        foreach (FirmwareMetadataStructure structure in projected)
        {
            string definitionId = structure.Definition.DefinitionId;
            string sourceId = field.SourceDefinitionId ?? field.DefinitionId;
            if (definitions.TryGetValue(definitionId, out (string SourceId, FirmwareMetadataStructureDefinition Definition) existing))
            {
                // A per-IC identity cannot conceal a different source shape.
                if (existing.Definition.LengthBytes != structure.LengthBytes || existing.SourceId != sourceId)
                {
                    errors.Add(new IcFileError(IcFileErrorCode.InvalidField, field.Resolved.Declaration.Mark,
                        existing.SourceId != sourceId ? "definition.source" : "definition.length", field.Id));
                    continue;
                }

                structures.Add(new FirmwareMetadataStructure(structure.StructureId, structure.ArtifactBindingId, existing.Definition, structure.Locator));
            }
            else
            {
                definitions.Add(definitionId, (sourceId, structure.Definition));
                structures.Add(structure);
            }
        }
    }

    private static void ValidateSelectedPrerequisites(IcLayout layout, List<FirmwareMetadataStructure> structures, List<IcFileError> errors)
    {
        foreach (FirmwareMetadataStructure structure in structures)
        {
            if (structure.Locator is FirmwareMetadataFieldSelectedLocator selected &&
                !structures.Any(candidate => candidate.StructureId == selected.PrerequisiteStructureId &&
                    candidate.Fields.Any(field => field.FieldId == selected.PrerequisiteFieldId &&
                        field.Encoding == FirmwareMetadataEncoding.UnsignedInteger)))
            {
                errors.Add(new IcFileError(IcFileErrorCode.DanglingReference,
                    layout.Fields.First(field => field.Id == structure.StructureId).Resolved.Declaration.Mark,
                    selected.PrerequisiteStructureId, selected.PrerequisiteFieldId));
            }
        }
    }
}
