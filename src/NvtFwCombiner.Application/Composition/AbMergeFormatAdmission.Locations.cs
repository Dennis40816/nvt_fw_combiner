// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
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

    private static AbMergeFormatAdmissionResult InvalidPrimary(
        FirmwareMetadataStructureResolution primary, FirmwareAbPrimaryBindings bindings)
    {
        CompositionIssue issue = new(CompositionPlanningIssueCodes.AbFormatPrimaryInvalid,
            "Both TP inputs require valid primary FWConfig bound to these exact input bytes.", operationId: primary.ArtifactBindingId);
        CompiledInputArtifactInspectionFinding finding = CompiledInputArtifactInspectionFinding.FromIssue(
            issue, primary.ArtifactBindingId, primary.ArtifactBindingId);
        FirmwareDecodedMetadataRelation? relation = primary.Resolved?.DecodedStructure.Relations
            .SingleOrDefault(candidate => candidate.RelationId == bindings.RelationId);
        if (relation is { IsSatisfied: false, Kind: FirmwareMetadataFieldRelationKind.BitwiseComplement } &&
            relation.SourceFieldId == FirmwareConfigGeneralParametersContract.TpFirmwareVersion &&
            relation.RelatedFieldId == FirmwareConfigGeneralParametersContract.TpFirmwareVersionComplement &&
            primary.Resolved!.DecodedStructure.TryReadByte(relation.SourceFieldId, out byte version) &&
            primary.Resolved.DecodedStructure.TryReadByte(relation.RelatedFieldId, out byte complement))
        {
            long versionAddress = PrimaryFinding(issue, primary, relation.SourceFieldId).Identity.SourceRange!.Value.Start;
            long complementAddress = PrimaryFinding(issue, primary, relation.RelatedFieldId).Identity.SourceRange!.Value.Start;
            ByteRange range = new(Math.Min(versionAddress, complementAddress), checked(Math.Abs(versionAddress - complementAddress) + 1));
            finding = CompiledInputArtifactInspectionFinding.FromIssue(issue, primary.ArtifactBindingId, primary.ArtifactBindingId,
                new InputDiagnosticEvidence(primary.ArtifactBindingId, null, null, range, null)) with
            { VersionComplement = new(version, complement, versionAddress, complementAddress) };
        }
        return new(null, [issue], [finding]);
    }

}
