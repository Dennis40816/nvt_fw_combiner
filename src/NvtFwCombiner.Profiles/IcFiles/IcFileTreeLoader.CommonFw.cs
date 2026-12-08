// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static ImmutableDictionary<string, CommonFirmwareVersion> ReadMinimumCommonFwVersions(YamlNode document)
    {
        ImmutableArray<string> ids = Strings(document, "ic");
        ImmutableDictionary<string, CommonFirmwareVersion>.Builder versions =
            ImmutableDictionary.CreateBuilder<string, CommonFirmwareVersion>(StringComparer.Ordinal);
        if (Optional(document, "minimum-common-fw-version") is { } declarations)
        {
            foreach (YamlEntry entry in Map(declarations).Entries)
            {
                string icId = Text(entry.Key);
                string rawVersion = Text(entry.Value);
                if (!ids.Contains(icId, StringComparer.Ordinal) ||
                    rawVersion.Length != rawVersion.Trim().Length ||
                    !CommonFirmwareVersion.TryParse(rawVersion, out CommonFirmwareVersion version) ||
                    version < CommonFirmwareVersion.MinimumSupported)
                {
                    throw Error(entry.Value, IcFileErrorCode.InvalidField, "minimum-common-fw-version");
                }

                versions.Add(icId, version);
            }
        }

        foreach (string icId in ids)
        {
            CommonFirmwareVersion minimum = versions.GetValueOrDefault(icId, CommonFirmwareVersion.MinimumSupported);
            CommonFirmwareVersion[] starts = [.. Items(document, "rules")
                .Where(binding => Strings(binding, "ic-refs").Contains(icId, StringComparer.Ordinal))
                .SelectMany(Walk).OfType<YamlMapping>()
                .Where(static node => OptionalText(node, "fact") == "fields.common-fw-version" &&
                    OptionalText(node, "kind") == "interval" && Optional(node, "at-least") is not null)
                .Select(static node => CommonFirmwareVersion.TryParse(Text(node, "at-least"), out CommonFirmwareVersion start)
                    ? start : throw Error(node, IcFileErrorCode.InvalidField, "minimum-common-fw-version.interval"))];
            if (starts.Distinct().Skip(1).Any() && minimum != starts.Min())
            {
                throw Error(document, IcFileErrorCode.InvalidField, "minimum-common-fw-version.interval");
            }
        }

        return versions.ToImmutable();
    }
}
