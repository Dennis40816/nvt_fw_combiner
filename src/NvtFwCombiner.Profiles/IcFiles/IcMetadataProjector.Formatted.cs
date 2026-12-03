// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    // CommonFirmwareVersion owns the three ordered components and formatting.
    // This preparation contract retains checked references, never a decoder.
    private static IcMetadataProjection ProjectFormatted(Reader source, string id, bool required)
    {
        if (source.String("target") != "common-firmware-version" || source.String("decoder") != "common-fw-version")
        {
            throw Error(source.Node, IcFileErrorCode.InvalidField, "projection.target");
        }

        string[] references = [.. source.List("from-fields").Select(Text)];
        if (references.Length != 3 || references.Distinct(StringComparer.Ordinal).Count() != references.Length)
        {
            throw Error(source.Node, IcFileErrorCode.InvalidField, "from-fields");
        }

        IcMetadataFieldTarget[] targets = [.. references.Select(reference =>
        {
            string[] parts = reference.Split('.');
            return parts is [string structure, string field] && structure.Length > 0 && field.Length > 0
                ? new IcMetadataFieldTarget(structure, new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, field))
                : throw Error(source.Node, IcFileErrorCode.InvalidField, "from-fields");
        })];
        source.Finish();
        return new IcMetadataProjection([], [], [], [])
        {
            FormattedProjections = [new IcCommonFirmwareVersionProjection(id, targets[0], targets[1], targets[2])],
            RequiredStructureIds = required ? [.. targets.Select(static target => target.StructureId).Distinct(StringComparer.Ordinal)] : [],
        };
    }

    private static void ValidateFormattedTargets(IcLayout layout, List<FirmwareMetadataStructure> structures,
        List<IcCommonFirmwareVersionProjection> projections, List<IcFileError> errors)
    {
        foreach (IcCommonFirmwareVersionProjection projection in projections)
        {
            IcMetadataFieldTarget[] targets = [projection.Major, projection.Minor, projection.Additional];
            foreach (IcMetadataFieldTarget target in targets)
            {
                if (!structures.Any(structure => structure.StructureId == target.StructureId &&
                    structure.Fields.Any(field => field.FieldId == target.Reference.TargetId &&
                        field.Encoding == FirmwareMetadataEncoding.UnsignedInteger && field.WidthBytes == 1)))
                {
                    errors.Add(new IcFileError(IcFileErrorCode.DanglingReference,
                        layout.Fields.First(field => field.Id == projection.Id).Resolved.Declaration.Mark,
                        "projection.target", projection.Id));
                }
            }
        }
    }
}

internal sealed record IcMetadataFieldTarget(string StructureId, FirmwareMetadataReferenceTarget Reference);

internal sealed record IcCommonFirmwareVersionProjection(
    string Id, IcMetadataFieldTarget Major, IcMetadataFieldTarget Minor, IcMetadataFieldTarget Additional);
