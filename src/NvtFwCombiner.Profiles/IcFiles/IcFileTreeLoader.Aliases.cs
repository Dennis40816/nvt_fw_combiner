// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    // The source tree owns spelling history. Product identities are restored only
    // at comparison boundaries; executable plans retain their declared IC ids.
    private static ImmutableDictionary<string, string> ReadIdentityAliases(
        YamlNode document, ImmutableDictionary<string, YamlMapping> documents)
    {
        (string Kind, string Id)[] declared = [.. documents.Values.SelectMany(static node => AliasDeclarations(node, "document"))];
        ImmutableDictionary<string, string>.Builder aliases = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        HashSet<string> previous = new(StringComparer.Ordinal);
        foreach (YamlNode alias in Items(document, "aliases"))
        {
            string oldId = Text(alias, "previous-id");
            string currentId = Text(alias, "current-id");
            if (!previous.Add(oldId) || !aliases.TryAdd(currentId, oldId))
            {
                throw Error(alias, IcFileErrorCode.DuplicateId, currentId);
            }
            HashSet<string> kinds = [.. declared.Where(item => item.Id == currentId).Select(static item => item.Kind)];
            if (kinds.Count == 0)
            {
                throw Error(alias, IcFileErrorCode.DanglingReference, currentId);
            }
            if (declared.Any(item => item.Id == oldId && kinds.Contains(item.Kind)))
            {
                throw Error(alias, IcFileErrorCode.DuplicateId, currentId);
            }
        }
        return aliases.ToImmutable();
    }

    private static IEnumerable<(string Kind, string Id)> AliasDeclarations(YamlNode node, string kind)
    {
        if (node is YamlMapping mapping)
        {
            if (OptionalText(node, "id") is { } id)
            {
                yield return (kind, id);
            }
            if (OptionalText(node, "binding-id") is { } binding)
            {
                yield return ("metadata-bindings", binding);
            }
            foreach (YamlEntry entry in mapping.Entries.Where(static entry => entry.Key.Text != "aliases"))
            {
                if (kind == "document" && (entry.Key.Text is "definition" or "part" or "rule"))
                {
                    yield return (entry.Key.Text, Text(entry.Value));
                }
                foreach ((string childKind, string childId) in AliasDeclarations(entry.Value, entry.Key.Text))
                {
                    yield return (childKind, childId);
                }
            }
        }
        else if (node is YamlSequence sequence)
        {
            foreach ((string childKind, string childId) in sequence.Items.SelectMany(item => AliasDeclarations(item, kind)))
            {
                yield return (childKind, childId);
            }
        }
    }
}
