// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcReload;

// This projects the loader's reference vocabulary. It is not an execution or
// file-identity owner. Edges are source paths and are independent of file names.
internal sealed record IcDependencyGraph(ImmutableDictionary<string, ImmutableHashSet<string>> Uses)
{
    internal static IcDependencyGraph Build(
        ImmutableDictionary<string, YamlMapping> documents, IcDependencyGraph? previous,
        ImmutableHashSet<string> changed)
    {
        Dictionary<(string Kind, string Id), string> ids = [];
        foreach ((string path, YamlMapping document) in documents)
        {
            string[] kinds = ["definition", "rule", "tool"];
            foreach (string kind in kinds)
            {
                if (OptionalText(document, kind) is { } id)
                {
                    ids.Add((kind, id), path);
                }
            }

            if (path.StartsWith("tools/", StringComparison.Ordinal))
            {
                foreach (YamlNode invocation in Items(document, "invocations"))
                {
                    if (!ids.TryAdd(("run", Text(invocation, "id")), path))
                    {
                        throw Error(invocation, IcFileErrorCode.DuplicateId, Text(invocation, "id"));
                    }
                }
            }
            if (path.StartsWith("catalog/", StringComparison.Ordinal))
            {
                foreach (YamlNode route in Items(document, "routes"))
                {
                    ids.Add(("published-route", Text(route, "route-id")), path);
                }
                foreach (YamlNode vendor in Items(document, "vendors"))
                {
                    ids.Add(("vendor", Text(vendor, "id")), path);
                }
            }
        }

        ImmutableDictionary<string, ImmutableHashSet<string>>.Builder edges =
            ImmutableDictionary.CreateBuilder<string, ImmutableHashSet<string>>(StringComparer.Ordinal);
        foreach ((string path, YamlMapping document) in documents)
        {
            if (previous is not null && !changed.Contains(path) && previous.Uses.TryGetValue(path, out ImmutableHashSet<string>? old))
            {
                edges.Add(path, old);
                continue;
            }

            ImmutableHashSet<string>.Builder uses = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
            foreach ((string kind, YamlScalar reference) in References(path, document))
            {
                string target = (kind == "file" ? documents.ContainsKey(reference.Text) ? reference.Text : null
                    : ids.GetValueOrDefault((kind, reference.Text)))
                    ?? throw Error(reference, IcFileErrorCode.DanglingReference, reference.Text);
                if (target != path)
                {
                    _ = uses.Add(target);
                }
            }

            edges.Add(path, uses.ToImmutable());
        }

        return new IcDependencyGraph(edges.ToImmutable());
    }

    // Exact source-file reference vocabulary of fmt's ic_files_refs.json.
    // Local bank/recompute rule ids are not global rule-file dependencies.
    private static ImmutableArray<(string Kind, YamlScalar Reference)> References(string path, YamlMapping document)
    {
        List<(string Kind, YamlScalar Reference)> references = [];
        if (path.StartsWith("ic/", StringComparison.Ordinal))
        {
            references.AddRange(Items(document, "rules").Select(static binding =>
                ("rule", (YamlScalar)Required(binding, "rule"))));
            if (Optional(document, "version-info") is { } versionInfo)
            {
                references.AddRange(Map(Required(versionInfo, "dp")).Entries.Select(static entry =>
                    ("definition", (YamlScalar)Required(entry.Value, "format"))));
            }
            foreach (YamlNode layout in Items(document, "layouts"))
            {
                // BindIc has already expanded and admitted version references through
                // ExpandLayout. The dependency graph tracks explicit source edges only.
                references.AddRange(Items(layout, "fields").SelectMany(static field =>
                    OptionalReference(field, "definition", "definition")));
                references.AddRange(Items(layout, "include").Select(static include =>
                    ("file", (YamlScalar)Required(include, "file"))));
                references.AddRange(Items(layout, "integrity").SelectMany(static integrity => OptionalReference(integrity, "run", "run")));
                references.AddRange(Items(layout, "bank-processing").SelectMany(static bank => OptionalReference(bank, "finalize", "run")));
                if (Optional(layout, "recompute") is { } recompute)
                {
                    references.AddRange(OptionalReference(recompute, "run", "run"));
                }
            }
        }
        else if (path.StartsWith("catalog/", StringComparison.Ordinal))
        {
            foreach (YamlNode capability in Items(document, "vendor-capabilities"))
            {
                references.Add(("file", (YamlScalar)Required(capability, "method-table")));
                references.Add(("run", (YamlScalar)Required(capability, "run")));
                references.Add(("vendor", (YamlScalar)Required(capability, "vendor")));
                references.AddRange(Items(capability, "route-refs").Select(static route => ("published-route", (YamlScalar)route)));
            }
            foreach (YamlNode selection in Items(document, "routes").SelectMany(static route => Items(route, "selections")))
            {
                references.Add(("file", (YamlScalar)Required(selection, "file")));
                references.Add(("rule", (YamlScalar)Required(selection, "rule")));
            }
        }
        else
        {
            if (path.StartsWith("definitions/", StringComparison.Ordinal))
            {
                references.AddRange(OptionalReference(document, "format", "definition"));
            }
            string[] keys = path.StartsWith("parts/", StringComparison.Ordinal) ? ["definition", "run"]
                : path.StartsWith("rules/", StringComparison.Ordinal) || path.StartsWith("tools/", StringComparison.Ordinal) ? ["run"] : [];
            references.AddRange(Walk(document).OfType<YamlMapping>().SelectMany(static mapping => mapping.Entries)
                .Where(entry => keys.Contains(entry.Key.Text)).Select(static entry => (entry.Key.Text, (YamlScalar)entry.Value)));
            if (path.StartsWith("tools/", StringComparison.Ordinal))
            {
                foreach (YamlNode invocation in Items(document, "invocations"))
                {
                    references.AddRange(OptionalReference(invocation, "tool", "tool"));
                    references.AddRange(OptionalReference(invocation, "file", "file"));
                }
            }
        }

        return [.. references];
    }

    private static ImmutableArray<(string Kind, YamlScalar Reference)> OptionalReference(YamlNode node, string key, string kind)
    {
        return Optional(node, key) is YamlScalar scalar ? [(kind, scalar)] : [];
    }

    internal ImmutableHashSet<string> Closure(string path)
    {
        ImmutableHashSet<string>.Builder closure = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        Stack<string> pending = new([path]);
        while (pending.TryPop(out string? current))
        {
            if (closure.Add(current) && Uses.TryGetValue(current, out ImmutableHashSet<string>? dependencies))
            {
                foreach (string dependency in dependencies)
                {
                    pending.Push(dependency);
                }
            }
        }

        return closure.ToImmutable();
    }

    internal ImmutableHashSet<string> AffectedIcPaths(ImmutableHashSet<string> changed)
    {
        return Uses.Keys.Where(static path => path.StartsWith("ic/", StringComparison.Ordinal))
            .Where(path => Closure(path).Overlaps(changed)).ToImmutableHashSet(StringComparer.Ordinal);
    }
}
