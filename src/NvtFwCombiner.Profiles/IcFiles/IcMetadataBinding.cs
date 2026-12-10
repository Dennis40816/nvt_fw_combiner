// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataBinding
{
    internal static IcLocatedField Locate(YamlNode placement, IReadOnlyDictionary<string, YamlMapping> definitions)
    {
        string id = Text(placement, "id");
        string definitionId = Text(placement, "definition");
        if (!definitions.TryGetValue(definitionId, out YamlMapping? definition))
        {
            throw Error(placement, IcFileErrorCode.DanglingReference, definitionId);
        }

        definition = ExpandVersionFormat(definition, definitions);
        YamlMapping resolved = (YamlMapping)RebindSelf(new YamlMapping(
            [.. definition.Entries.Where(static entry => entry.Key.Text is not ("definition" or "schema-version" or "aliases"))],
            placement.Mark), id);
        string[] placementKeys = ["id", "required", "bindings", "map-selection"];
        if (Optional(placement, "definition-id") is not null && Text(resolved, "kind") != "structure")
        {
            throw Error(placement, IcFileErrorCode.InvalidField, "definition-id");
        }

        foreach (string key in placementKeys)
        {
            if (Optional(placement, key) is { } value)
            {
                resolved = Set(resolved, key, value);
            }
        }

        YamlNode at = Required(placement, "at");
        if (Text(resolved, "kind") == "group")
        {
            if (at is not YamlMapping || OptionalText(at, "kind") != "group")
            {
                throw Error(at, IcFileErrorCode.InvalidField, "at");
            }

            ImmutableDictionary<string, YamlNode> fields = Index(Items(resolved, "fields"));
            Dictionary<string, YamlNode> located = new(StringComparer.Ordinal);
            foreach (YamlNode location in Items(at, "locations"))
            {
                string childId = Text(location, "id");
                if (!fields.TryGetValue(childId, out YamlNode? child))
                {
                    throw Error(location, IcFileErrorCode.DanglingReference, childId);
                }

                located.Add(childId, Set(Map(child), "at", Required(location, "at")));
            }

            resolved = Set(resolved, "fields", new YamlSequence([.. Items(resolved, "fields").Select(child =>
                located.TryGetValue(Text(child, "id"), out YamlNode? replacement) ? replacement : child)], resolved.Mark));
            resolved = Set(resolved, "at", at);
        }
        else if (at is not YamlScalar { Kind: YamlScalarKind.Null })
        {
            resolved = Set(resolved, "at", at);
        }

        foreach (YamlMapping node in Walk(resolved).OfType<YamlMapping>())
        {
            if (OptionalText(node, "kind") is "scalar" or "structure" &&
                (Optional(node, "at") is null or YamlScalar { Kind: YamlScalarKind.Null }))
            {
                throw Error(node, IcFileErrorCode.MissingField, "at");
            }
        }

        return new IcLocatedField(id, OptionalText(placement, "definition-id") ?? definitionId,
            Boolean(Required(placement, "required")), Field(resolved))
        {
            SourceDefinitionId = definitionId,
        };
    }

    private static YamlNode RebindSelf(YamlNode node, string id)
    {
        return node switch
        {
            YamlScalar => node,
            YamlSequence sequence => sequence with { Items = [.. sequence.Items.Select(item => RebindSelf(item, id))] },
            YamlMapping mapping => mapping with
            {
                Entries = [.. mapping.Entries.Select(entry => entry with
                {
                    Value = entry.Key.Text == "space" && entry.Value is YamlScalar { Text: "$self" } scalar
                        ? scalar with { Text = id } : RebindSelf(entry.Value, id),
                })],
            },
            _ => throw Error(node, IcFileErrorCode.InvalidDocument),
        };
    }

    internal static YamlMapping Set(YamlMapping node, string key, YamlNode value)
    {
        return node with
        {
            Entries = [.. node.Entries.Where(entry => entry.Key.Text != key),
                new YamlEntry(new YamlScalar(YamlScalarKind.String, key, value.Mark), value)],
        };
    }

    private static IcMetadataField Field(YamlNode node)
    {
        return new IcMetadataField(Text(node, "id"), Text(node, "kind"),
            Optional(node, "required") is { } required && Boolean(required),
            Optional(node, "at") is { } at ? Locator(at) : null,
            [.. Items(node, "fields").Select(Field)], Map(node))
        {
            SourceName = OptionalText(node, "source-name"),
        };
    }

    private static IcLocator? Locator(YamlNode node)
    {
        return node is YamlScalar { Kind: YamlScalarKind.Null }
            ? null
            : OptionalText(node, "kind") switch
            {
                null => new IcLocator.Range(IcRuleBinder.Endpoint(node), OptionalText(node, "within")),
                "group" => new IcLocator.Group([.. Items(node, "locations").Select(location =>
                    new IcLocatorMember(Text(location, "id"), Locator(Required(location, "at"))))]),
                "marker" => new IcLocator.Marker(Text(node, "space"), IcRuleBinder.Endpoint(Required(node, "search")),
                    Bytes(Required(node, "bytes")), Integer(Required(node, "offset")), Hex(Required(node, "length")),
                    Text(node, "within"), Text(node, "match"), Optional(node, "match-count") is { } count ? Integer(count) : null),
                "selected" => new IcLocator.Selected(Text(node, "space"), Text(node, "from-fields"), Hex(Required(node, "length")),
                    Text(node, "within"), [.. Items(node, "cases").Select(item => new IcLocatorCase(
                        IcRuleBinder.When(Required(item, "when")), IcRuleBinder.Endpoint(Required(item, "anchor")),
                        IcRuleBinder.Endpoint(Required(item, "result"))))]),
                _ => throw Error(node, IcFileErrorCode.InvalidField, "at.kind"),
            };
    }

    private static ImmutableArray<byte> Bytes(YamlNode node)
    {
        try
        {
            return [.. Convert.FromHexString(Text(node))];
        }
        catch (FormatException)
        {
            throw Error(node, IcFileErrorCode.InvalidField, "bytes");
        }
    }
}
