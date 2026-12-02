// Copyright (c) 2026. All rights reserved.

using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcPublishedRouteAdmission
{
    private static IcPublishedMetadataBinding ReadMetadataBinding(YamlNode node)
    {
        YamlNode? source = Optional(node, "map-source");
        IcMetadataViewSource? identity = source is not null && OptionalText(source, "family") is { } family &&
            OptionalText(source, "version") is { } version && OptionalText(source, "content-hash") is { } hash
            ? new IcMetadataViewSource(family, version, hash) : null;
        return new IcPublishedMetadataBinding(Text(node, "binding-id"),
            identity, source is null ? null : OptionalText(source, "map"), Optional(node, "target-references") is { } targets
                ? [.. Items(targets).Select(IcFileTreeLoader.ReadTarget)] : default,
            Optional(node, "evidence-refs") is { } evidence ? [.. Items(evidence).Select(Text)] : default)
        {
            SpaceId = OptionalText(node, "space-id"),
            StructureId = OptionalText(node, "structure-id"),
            Purposes = Optional(node, "purposes") is { } purposes ? [.. Items(purposes).Select(Text)] : default,
        };
    }
}
