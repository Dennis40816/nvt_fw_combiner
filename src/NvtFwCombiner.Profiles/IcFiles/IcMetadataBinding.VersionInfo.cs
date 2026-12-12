// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataBinding
{
    internal static YamlMapping VersionFormat(string id, YamlNode source,
        IReadOnlyDictionary<string, YamlMapping> definitions)
    {
        if (!definitions.TryGetValue(id, out YamlMapping? format))
        {
            throw Error(source, IcFileErrorCode.DanglingReference, id);
        }

        // DecodeDpRegion owns the supported Reg16-18 interpretation. This
        // admission checks compatibility; it never calculates a version value.
        YamlMapping fields = Map(Required(format, "fields"));
        return Integer(Required(format, "length")) == 3 && fields.Entries.Length == 3 &&
            VersionParts(fields, "major", [(1, "7:0")]) &&
            VersionParts(fields, "minor", [(2, "7:4")]) &&
            VersionParts(fields, "jira", [(0, "7:0"), (2, "3:0")])
            ? format
            : throw Error(format, IcFileErrorCode.InvalidField, "version-info.format.decoder");
    }

    private static bool VersionParts(YamlNode fields, string name, (long Byte, string Bits)[] expected)
    {
        ImmutableArray<YamlNode> parts = Items(fields, name);
        return parts.Length == expected.Length && parts.Select((part, index) =>
            Integer(Required(part, "byte")) == expected[index].Byte && Text(part, "bits") == expected[index].Bits).All(static match => match);
    }

    private static YamlMapping ExpandVersionFormat(YamlMapping definition,
        IReadOnlyDictionary<string, YamlMapping> definitions)
    {
        if (OptionalText(definition, "format") is not { } formatId)
        {
            return definition;
        }

        YamlMapping format = VersionFormat(formatId, definition, definitions);
        YamlNode fields = Required(format, "fields");
        (string Id, YamlNode Part)[] components =
        [
            (DpcmiMetadataContract.JiraLowFieldId, Items(fields, "jira")[0]),
            (DpcmiMetadataContract.MajorVersionFieldId, Items(fields, "major")[0]),
            (DpcmiMetadataContract.MinorVersionFieldId, Items(fields, "minor")[0]),
            (DpcmiMetadataContract.JiraHighFieldId, Items(fields, "jira")[1]),
        ];
        YamlMapping expanded = definition with { Entries = [.. definition.Entries.Where(static entry => entry.Key.Text != "format")] };
        return Set(expanded, "fields", new YamlSequence([.. components.Select(component => VersionComponent(component.Id, component.Part))], definition.Mark));
    }

    private static YamlMapping VersionComponent(string id, YamlNode part)
    {
        long start = Integer(Required(part, "byte"));
        string[] bits = Text(part, "bits").Split(':');
        int high = int.Parse(bits[0], System.Globalization.CultureInfo.InvariantCulture);
        int low = int.Parse(bits[1], System.Globalization.CultureInfo.InvariantCulture);
        YamlMapping field = VersionRecord(part, ("kind", VersionText("scalar", part)), ("id", VersionText(id, part)),
            ("at", VersionRecord(part, ("space", VersionText("$self", part)),
                ("start", VersionHex(start, part)), ("end", VersionHex(start + 1, part)))),
            ("decoder", VersionText("u8le", part)), ("required", new YamlScalar(YamlScalarKind.Boolean, "false", part.Mark)));
        return high == 7 && low == 0 ? field : Set(field, "bits", new YamlSequence(
            [VersionRecord(part, ("bit-offset", new YamlScalar(YamlScalarKind.Integer, low.ToString(System.Globalization.CultureInfo.InvariantCulture), part.Mark)),
                ("bit-length", new YamlScalar(YamlScalarKind.Integer, (high - low + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), part.Mark)))], part.Mark));
    }

    internal static YamlMapping VersionRecord(YamlNode source, params (string Key, YamlNode Value)[] entries)
    {
        return new YamlMapping([.. entries.Select(entry => new YamlEntry(VersionText(entry.Key, source), entry.Value))], source.Mark);
    }

    internal static YamlScalar VersionText(string text, YamlNode source)
    {
        return new YamlScalar(YamlScalarKind.String, text, source.Mark);
    }

    internal static YamlScalar VersionHex(long value, YamlNode source)
    {
        return VersionText(FormattableString.Invariant($"0x{value:X}"), source);
    }
}
