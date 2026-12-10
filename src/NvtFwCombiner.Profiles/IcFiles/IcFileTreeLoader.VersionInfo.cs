// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;
using static NvtFwCombiner.Profiles.IcFiles.IcMetadataBinding;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    // Part declarations reuse the IC schema vocabulary. Resolve only against
    // the host snapshot; schema references never open a file or network URL.
    internal static JsonDocument ReadSourceSchema(string text, IReadOnlyDictionary<string, string> sources)
    {
        JsonObject schema = JsonNode.Parse(text)!.AsObject();
        if (schema["$defs"] is JsonObject definitions)
        {
            foreach ((string key, JsonNode? value) in definitions.ToArray())
            {
                if (value?["$ref"]?.GetValue<string>() is not { } reference || reference.StartsWith('#'))
                {
                    continue;
                }
                string[] parts = reference.Split('#');
                if (parts.Length != 2 || !parts[1].StartsWith("/$defs/", StringComparison.Ordinal) ||
                    !sources.TryGetValue("schema/" + parts[0], out string? ownerText))
                {
                    throw new JsonException("Unsupported source schema reference.");
                }
                JsonNode owner = JsonNode.Parse(ownerText)!;
                definitions[key] = owner["$defs"]?[parts[1][7..]]?.DeepClone()
                    ?? throw new JsonException("Dangling source schema reference.");
            }
        }
        return JsonDocument.Parse(schema.ToJsonString());
    }

    private static void CheckVersionDeclarations(YamlNode document, ImmutableDictionary<string, YamlMapping> documents)
    {
        if (Optional(document, "version-info") is { } info)
        {
            foreach (YamlEntry source in Map(Required(info, "dp")).Entries)
            {
                _ = VersionLength(source.Value, documents);
            }
        }
    }

    private static YamlMapping ExpandVersionInfo(YamlMapping layout, YamlNode document,
        ImmutableDictionary<string, YamlMapping> documents)
    {
        YamlMapping expanded = ExpandVersionRegions(layout, layout, document, documents);
        return Set(expanded, "fields", new YamlSequence([.. Items(expanded, "fields").Select(field =>
            ExpandVersionField(Map(field), expanded, document, documents))], layout.Mark));
    }

    private static YamlMapping ExpandVersionRegions(YamlMapping source, YamlNode layout, YamlNode document,
        ImmutableDictionary<string, YamlMapping> documents)
    {
        ImmutableArray<YamlNode> regions = Items(source, "regions");
        return Set(source, "regions", new YamlSequence([.. regions.Select(region =>
        {
            if (OptionalText(region, "range-from") is not { } reference)
            {
                return region;
            }
            (YamlMapping declaration, string bank) = VersionDeclaration(reference, document, region);
            YamlNode position = VersionBank(declaration, bank, layout, null);
            if (position is not YamlScalar)
            {
                throw Error(position, IcFileErrorCode.InvalidField, "range-from.position");
            }
            string space = Text(region, "space");
            ByteRange range = Value(HexRangeParser.FromStartLength(space, Text(position),
                Text(VersionHex(VersionLength(declaration, documents), region)), region.Mark));
            long start = range.Start;
            long end = range.EndExclusive;
            string? parent = OptionalText(region, "parent");
            YamlNode[] adjacent = [.. regions.Where(other => OptionalText(other, "range-from") is null &&
                Text(other, "space") == space && OptionalText(other, "parent") == parent)];
            if (!adjacent.Any(other => Hex(Required(other, "end")) == start) ||
                !adjacent.Any(other => Hex(Required(other, "start")) == end))
            {
                throw Error(region, IcFileErrorCode.RegionPartitionDiscontinuity, "range-from.adjacent");
            }
            YamlMapping expanded = Map(region) with { Entries = [.. Map(region).Entries.Where(static entry => entry.Key.Text != "range-from")] };
            return Set(Set(expanded, "start", VersionHex(start, region)), "end", VersionHex(end, region));
        })], source.Mark));
    }

    private static YamlMapping ExpandVersionField(YamlMapping field, YamlMapping layout, YamlNode document,
        ImmutableDictionary<string, YamlMapping> documents)
    {
        if (OptionalText(field, "version") is { } reference)
        {
            string[] parts = reference.Split('.');
            YamlNode at;
            string definition;
            if (parts.Length == 2)
            {
                (YamlMapping declaration, _) = VersionDeclaration(reference, document, field);
                YamlMapping positions = VersionBanks(declaration, layout, null);
                at = VersionRecord(field, ("kind", VersionText("group", field)),
                    ("locations", new YamlSequence([.. positions.Entries.Select(entry => VersionRecord(field,
                        ("id", VersionText("dp-" + entry.Key.Text, field)),
                        ("at", VersionLocation(reference + "." + entry.Key.Text, field, layout, document, documents, null, true))))], field.Mark)));
                definition = "field-version-info-dp-tp";
            }
            else
            {
                at = VersionLocation(reference, field, layout, document, documents, null, false);
                definition = "dpcmi";
            }
            YamlMapping expanded = field with { Entries = [.. field.Entries.Where(static entry => entry.Key.Text is not ("version" or "space" or "region"))] };
            expanded = Set(Set(expanded, "definition", VersionText(definition, field)), "at", at);
            return Optional(expanded, "required") is null
                ? Set(expanded, "required", new YamlScalar(YamlScalarKind.Boolean, "false", field.Mark)) : expanded;
        }

        if (Optional(field, "at") is YamlMapping locator && OptionalText(locator, "kind") == "selected")
        {
            YamlSequence cases = new([.. Items(locator, "cases").Select(branch =>
            {
                YamlNode result = Required(branch, "result");
                return OptionalText(result, "version") is { } version
                    ? Set(Map(branch), "result", VersionLocation(version, result, layout, document, documents,
                        IcRuleRanges.Resolve(VersionRegions(layout), IcRuleBinder.Endpoint(Required(branch, "anchor"))).Range, false))
                    : branch;
            })], locator.Mark);
            return Set(field, "at", Set(Map(locator), "cases", cases));
        }
        return field;
    }

    private static (YamlMapping Declaration, string Bank) VersionDeclaration(string reference, YamlNode document, YamlNode source)
    {
        string[] parts = reference.Split('.');
        if (parts.Length is not (2 or 3) || parts[0] != "dp" ||
            (parts.Length == 3 && parts[2] is not ("a" or "b" or "single")))
        {
            throw Error(source, IcFileErrorCode.InvalidField, "version-info.reference.bank");
        }
        YamlNode? declarations = Optional(document, "version-info");
        YamlNode? dp = declarations is null ? null : Optional(declarations, parts[0]);
        YamlNode declaration = (dp is null ? null : Optional(dp, parts[1])) ??
            throw Error(source, IcFileErrorCode.DanglingReference, reference);
        return (Map(declaration), parts.Length == 3 ? parts[2] : string.Empty);
    }

    private static long VersionLength(YamlNode declaration, ImmutableDictionary<string, YamlMapping> documents)
    {
        return Integer(Required(VersionFormat(Text(declaration, "format"), declaration, ReadDefinitions(documents)), "length"));
    }

    private static ImmutableDictionary<string, YamlMapping> ReadDefinitions(ImmutableDictionary<string, YamlMapping> documents)
    {
        return documents.Where(static pair => pair.Key.StartsWith("definitions/", StringComparison.Ordinal))
            .ToImmutableDictionary(pair => Text(pair.Value, "definition"), static pair => pair.Value, StringComparer.Ordinal);
    }

    private static YamlMapping VersionBanks(YamlNode declaration, YamlNode layout, ByteRange? anchor)
    {
        YamlMapping at = Map(Required(declaration, "at"));
        if (at.Entries.All(static entry => entry.Key.Text is "a" or "b" or "single"))
        {
            return at;
        }
        foreach (YamlEntry entry in at.Entries)
        {
            _ = Hex(entry.Key);
        }
        if (anchor is null)
        {
            string size = Text(layout, "size");
            return Optional(at, size) is { } banks ? Map(banks) : throw Error(at, IcFileErrorCode.DanglingReference, "version-info.capacity");
        }

        ByteRange boundary = anchor.Value;
        YamlMapping[] candidates = [.. at.Entries.Select(static entry => Map(entry.Value)).Where(banks =>
            banks.Entries.Any(entry => entry.Value is YamlScalar &&
                boundary.Start <= Hex(entry.Value) && Hex(entry.Value) < boundary.EndExclusive))];
        return candidates.Length == 1 ? candidates[0] : throw Error(at, IcFileErrorCode.InvalidField, "version-info.capacity.anchor");
    }

    private static YamlNode VersionBank(YamlNode declaration, string bank, YamlNode layout, ByteRange? anchor)
    {
        YamlMapping banks = VersionBanks(declaration, layout, anchor);
        return Optional(banks, bank) ?? throw Error(banks, IcFileErrorCode.DanglingReference, "version-info.bank." + bank);
    }

    private static ImmutableDictionary<string, IcRegion> VersionRegions(YamlNode layout)
    {
        return Items(layout, "regions").Select(IcRuleBinder.Region).ToImmutableDictionary(static region => region.Id, StringComparer.Ordinal);
    }

    private static YamlMapping VersionLocation(string reference, YamlNode use, YamlNode layout, YamlNode document,
        ImmutableDictionary<string, YamlMapping> documents, ByteRange? anchor, bool group)
    {
        (YamlMapping declaration, string bank) = VersionDeclaration(reference, document, use);
        long length = VersionLength(declaration, documents);
        YamlNode position = VersionBank(declaration, bank, layout, anchor);
        string space = Text(use, "space");
        ImmutableDictionary<string, IcRegion> regions = VersionRegions(layout);
        IcEndpoint endpoint = position is YamlScalar
            ? new IcEndpoint.Absolute(space, Value(HexRangeParser.FromStartLength(space, Text(position), Text(VersionHex(length, use)), use.Mark)), use.Mark)
            : new IcEndpoint.Region(space, Text(position, "region"), Hex(Required(position, "offset")), length, use.Mark);
        IcAddressedRange range = IcRuleRanges.Resolve(regions, endpoint);
        ImmutableDictionary<string, IcInput> inputs = Items(layout, "inputs").Select(IcRuleBinder.Input)
            .ToImmutableDictionary(static input => input.Id, StringComparer.Ordinal);
        // Some retained, unbound selected fields have no input in this layout.
        // Do not invent one; enforce every input length that is declared here.
        if (inputs.ContainsKey(space))
        {
            long? templateCapacity = Optional(use, "required") is { } required && !Boolean(required) &&
                Optional(layout, "source-envelope") is { } envelope && OptionalText(envelope, "kind") == "merge" &&
                OptionalText(envelope, "input") == space ? Hex(Required(layout, "size")) : null;
            _ = IcMetadataProjector.CheckInputRange(inputs, range, use, templateCapacity);
        }
        if (anchor is { } boundary && !boundary.Contains(range.Range))
        {
            throw Error(use, IcFileErrorCode.RegionOutsideParent, "version-info.anchor");
        }

        if (OptionalText(use, "region") is { } regionId)
        {
            if (!regions.TryGetValue(regionId, out IcRegion? region) || !region.Range.Contains(range.Range))
            {
                throw Error(use, IcFileErrorCode.RegionOutsideParent, "version-info.region");
            }
            endpoint = new IcEndpoint.Region(space, regionId, checked(range.Range.Start - region.Range.Start), length, use.Mark);
        }
        YamlMapping location = endpoint is IcEndpoint.Region relative
            ? VersionRecord(use, ("space", VersionText(space, use)), ("region", VersionText(relative.RegionId, use)),
                ("offset", VersionHex(relative.Offset, use)), ("length", VersionHex(length, use)))
            : VersionRecord(use, ("space", VersionText(space, use)), ("start", VersionHex(range.Range.Start, use)), ("end", VersionHex(range.Range.EndExclusive, use)));
        if (group && OptionalText(document, "region-containment") != "loose")
        {
            string[] carriers = [.. regions.Values.Where(region => region.Range == range.Range).Select(static region => region.Id)];
            if (carriers.Length != 1)
            {
                throw Error(use, IcFileErrorCode.DanglingReference, "version-info.region");
            }
            location = Set(location, "within", VersionText(carriers[0], use));
        }
        return location;
    }
}
