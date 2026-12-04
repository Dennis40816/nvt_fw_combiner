// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    internal static Dictionary<string, string> SnapshotSources(IEnumerable<IcFileSource> sources)
    {
        Dictionary<string, string> text = new(StringComparer.Ordinal);
        foreach (IcFileSource source in sources)
        {
            string path = source.Path.Replace('\\', '/');
            if (path.StartsWith('/') || path.Contains(':') ||
                path.Split('/').Any(static part => part is ".." or "." or "") || !text.TryAdd(path, source.Text))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidDocument, new SourceMark(1, 1), path));
            }
        }

        return text;
    }

    internal static ImmutableDictionary<string, YamlMapping> ReadSnapshotChanges(
        Dictionary<string, string> text, ImmutableDictionary<string, YamlMapping> previous,
        ImmutableHashSet<string> changed)
    {
        Dictionary<string, string> selected = text.Where(pair =>
            pair.Key.StartsWith("schema/", StringComparison.Ordinal) || changed.Contains(pair.Key))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        ImmutableDictionary<string, YamlMapping> parsed = ReadDocuments(selected);
        return previous.RemoveRange(changed).SetItems(parsed);
    }

    internal static IcRuleCatalog BindSnapshotChanges(
        ImmutableDictionary<string, YamlMapping> documents, IcRuleCatalog? previous,
        ImmutableHashSet<string> changed, ImmutableHashSet<string> affectedIcPaths)
    {
        CheckLocalDeclarations(documents.Where(pair => changed.Contains(pair.Key))
            .ToImmutableDictionary(StringComparer.Ordinal));
        _ = Value(IcFileIdIndex.Create(documents.SelectMany(static pair => RootDeclarations(pair.Key, pair.Value))));
        ImmutableDictionary<string, IcRule> rules = documents
            .Where(static pair => pair.Key.StartsWith("rules/", StringComparison.Ordinal))
            .Select(pair => previous is not null && !changed.Contains(pair.Key)
                ? previous.Rules[Text(pair.Value, "rule")] : IcRuleBinder.Rule(pair.Value))
            .ToImmutableDictionary(static rule => rule.Id, StringComparer.Ordinal);
        ImmutableDictionary<string, IcInvocation> invocations = previous is null ||
            changed.Any(static path => path.StartsWith("tools/", StringComparison.Ordinal))
            ? BindInvocations(documents) : previous.Invocations;
        foreach (IcRule rule in rules.Values)
        {
            CheckRuleContracts(rule);
        }
        ImmutableDictionary<string, IcFacts>.Builder ics = (previous?.Ics ?? []).ToBuilder();
        foreach (string removed in ics.Keys.Where(path => !documents.ContainsKey(path)).ToArray())
        {
            _ = ics.Remove(removed);
        }

        foreach (string path in affectedIcPaths.Order(StringComparer.Ordinal))
        {
            if (!documents.TryGetValue(path, out YamlMapping? document))
            {
                continue;
            }

            IcFacts facts = BindIc(path, document, documents);
            CheckLinks(facts, document, documents, rules, invocations);
            CheckViewContracts(facts, rules);
            ics[path] = facts;
        }

        return ics.Count == 0
            ? throw new IcBindingException(new IcFileError(IcFileErrorCode.EmptyDocument, new SourceMark(1, 1), "ic"))
            : IcPublishedRouteAdmission.Bind(new IcRuleCatalog(ics.ToImmutable(), rules, invocations), documents);
    }

    private static ImmutableArray<IdDeclaration> RootDeclarations(string path, YamlMapping document)
    {
        if (path.StartsWith("catalog/", StringComparison.Ordinal))
        {
            return [];
        }
        string kind = path.Split('/')[0] switch
        {
            "rules" => "rule",
            "parts" => "part",
            "definitions" => "definition",
            "tools" => "tool",
            "ic" => "ic",
            _ => throw Error(document, IcFileErrorCode.InvalidDocument),
        };
        return kind == "ic"
            ? [.. Strings(document, "ic").Select(id => new IdDeclaration(kind, id, document.Mark))]
            : [new IdDeclaration(kind, Text(document, kind), document.Mark)];
    }

    internal static YamlMapping ExpandedSnapshotDocument(
        YamlMapping document, ImmutableDictionary<string, YamlMapping> documents)
    {
        ImmutableArray<YamlNode> layouts = [.. Items(document, "layouts").Select(layout =>
        {
            YamlMapping expanded = ExpandLayout(layout, documents, document);
            return expanded with { Entries = [.. expanded.Entries.Where(static entry => entry.Key.Text != "include")] };
        })];
        return ReplaceSnapshotValue(document, "layouts", new YamlSequence(layouts, document.Mark));
    }

    internal static YamlMapping ReplaceSnapshotValue(YamlMapping node, string key, YamlNode value)
    {
        return node with
        {
            Entries = [.. node.Entries.Select(entry => entry.Key.Text == key ? entry with { Value = value } : entry)],
        };
    }

    internal static IcRuleCatalog BindOverrideUnit(
        string path, ImmutableDictionary<string, YamlMapping> documents, IcRuleCatalog previous,
        ImmutableHashSet<string> changed, Dictionary<string, string> sourceText)
    {
        foreach (string changedPath in changed)
        {
            string kind = changedPath.StartsWith("ic/", StringComparison.Ordinal) ? "ic" : "rule";
            using JsonDocument schema = JsonDocument.Parse(sourceText[$"schema/{kind}.schema.json"]);
            IcSchemaValidator.Validate(documents[changedPath], schema.RootElement);
        }

        IcRuleCatalog catalog = BindSnapshotChanges(documents, previous, changed, [path]);
        return catalog with { Ics = catalog.Ics.Where(pair => pair.Key == path).ToImmutableDictionary(StringComparer.Ordinal) };
    }
}
