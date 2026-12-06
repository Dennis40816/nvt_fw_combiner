// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

internal static partial class AbMergeFormatAdmission
{
    private static CompiledInputArtifactInspectionFinding PrimaryFinding(
        CompositionIssue issue, FirmwareMetadataStructureResolution primary, string fieldId)
    {
        FirmwareResolvedMetadataStructure resolved = primary.Resolved!;
        FirmwareMetadataField field = resolved.StructureDefinition.Fields.Single(candidate => candidate.FieldId == fieldId);
        string source = resolved.ArtifactIdentity.ArtifactId;
        ByteRange range = new(checked(resolved.LocatorOutcome.ResolvedRange.Range.Start + field.Range.Start), field.Range.Length);
        return CompiledInputArtifactInspectionFinding.FromIssue(issue, source, source,
            new InputDiagnosticEvidence(source, null, null, range, null));
    }
}
