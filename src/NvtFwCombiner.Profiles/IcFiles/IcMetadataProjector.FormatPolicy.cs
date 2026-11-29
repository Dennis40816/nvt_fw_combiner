// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    internal static IcFileResult<FirmwareAbFormatPolicy> ProjectFormatPolicy(YamlNode declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        return Attempt(declaration, () =>
        {
            Reader source = new(declaration);
            string scopeId = source.String("id");
            string[] primaries = [.. source.List("primaries").Select(Text)];
            if (primaries.Length != 2 || primaries[0] == primaries[1])
            {
                throw Error(declaration, IcFileErrorCode.InvalidField, "primaries");
            }

            string field = source.String("field");
            string relation = source.String("complement");
            Reader common = new(source.Get("default-format"));
            string commonId = common.String("id");
            string commonLabel = common.String("label");
            common.Finish();
            FirmwareAbFormatDefinition[] formats = [.. source.List("formats").Select(node =>
            {
                Reader format = new(node);
                string id = format.String("id");
                string label = format.String("label");
                byte[] values = [.. Items(format.Get("bytes")).Select(value => checked((byte)Integer(value)))];
                format.Finish();
                return new FirmwareAbFormatDefinition(id, label, values);
            })];
            // No IC/member/map relation is inferred from the scope or file name.
            FirmwareAbFormatVariant[] variants = [.. Items(source.Get("variants")).Select(node =>
            {
                Reader variant = new(node);
                FirmwareAbFormatVariant value = new(variant.String("member"), variant.String("format"), variant.String("map"));
                variant.Finish();
                return value;
            })];
            source.Finish();
            return new FirmwareAbFormatPolicy(scopeId, commonId, commonLabel, formats,
                new FirmwareAbPrimaryBindings(primaries[0], primaries[1], field, relation), variants);
        });
    }
}
