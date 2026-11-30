// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json.Nodes;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcReload;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcOverrides;

internal static class IcOverrideTestData
{
    // Synthetic host-provided formatter identities, not Golden or support evidence.
    internal static string BaseHash => new('a', 64);

    internal static ImmutableDictionary<string, string> Bases => new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["A"] = BaseHash,
        ["B"] = BaseHash,
        ["C"] = BaseHash,
    }.ToImmutableDictionary(StringComparer.Ordinal);

    internal static IcTreeSnapshot Snapshot(params IcFileSource[] user)
    {
        IcTreeUpdateResult result = IcTreeReloader.Create(Sources(), user, Bases);
        Assert.True(result.Succeeded, string.Join(";", result.Issues));
        return Assert.IsType<IcTreeSnapshot>(result.Snapshot);
    }

    internal static IcFileSource[] Sources()
    {
        List<IcFileSource> sources = [];
        string[] kinds = ["ic", "part", "definition", "rule", "tool", "override"];
        foreach (string kind in kinds)
        {
            string relative = $"schema/{kind}.schema.json";
            using StreamReader reader = File.OpenText(RepositoryPaths.FromRepositoryRoot("profiles", "ic-files", relative));
            sources.Add(new IcFileSource(relative, reader.ReadToEnd()));
        }

        sources.AddRange([new IcFileSource("ic/a.yaml", Ic("A", true)), new IcFileSource("ic/b.yaml", Ic("B", true)),
            new IcFileSource("ic/c.yaml", Ic("C", false)), new IcFileSource("parts/common.yaml", Part),
            new IcFileSource("definitions/word.yaml", Definition), new IcFileSource("rules/merge.yaml", Rule)]);
        return [.. sources];
    }

    internal static string Ic(string id, bool shared)
    {
        string region = shared ? "[]" : "[{\"id\":\"code\",\"space\":\"output-image\",\"start\":\"0x0\",\"end\":\"0x10\",\"access\":\"read-only\"}]";
        string include = shared ? "[{\"file\":\"parts/common.yaml\",\"fact-set\":\"shared\",\"region-refs\":[\"code\"],\"field-refs\":[\"version\"]}]" : "[]";
        return Block($$"""
            schema-version: 1
            ic: ["{{id}}"]
            sizes: ["0x10"]
            layouts:
              -
                id: "main"
                size: "0x10"
                banks: []
                regions: {{region}}
                fields: []
                inputs: []
                checks: []
                integrity: []
                include: {{include}}
            rules:
              -
                id: "merge"
                ic-refs: ["{{id}}"]
                rule: "merge"
                variants: [{"id":"default","cases":[{"when":[{"fact":"ic-count","kind":"equals","equals":1}],"use":"main"}]}]
                plan-bindings: [{"layout":"main","plan":"merge","naming-ref":"output"}]
            """);
    }

    internal const string Definition = """
        schema-version: 1
        definition: "word"
        kind: "scalar"
        decoder: "u8"
        """;

    internal static string Part { get; } = Block("""
        schema-version: 1
        part: "common"
        fact-sets:
          -
            id: "shared"
            regions: [{"id":"code","space":"output-image","start":"0x0","end":"0x10","access":"read-only"}]
            fields: [{"id":"version","definition":"word","at":{"space":"output-image","start":"0x0","end":"0x1"},"required":true}]
        """);

    internal static string Rule { get; } = Block("""
        schema-version: 1
        rule: "merge"
        ic-refs: ["A", "B", "C"]
        naming: [{"id":"output","template":"{ic}.bin","locked":true,"tokens":[{"id":"ic","fact":"compiled-ic","formatter":"lowercase","missing":"reject"}],"rule-id":null,"artifact-type":"unspecified","invalid-characters":"reject"}]
        plans:
          -
            id: "merge"
            kind: "general-merge"
            uses-inputs: []
            initial: {"kind":"blank","fill":"0x0"}
            settings: [{"id":"enabled","type":"boolean","default":false}]
            user-mappings: []
            option-defaults: []
            pre: []
            steps: []
            post: []
        """);

    internal static IcFileSource Override(string entry, string? hash = null, string path = "overrides/custom.yaml")
    {
        return new IcFileSource(path, Block($$"""
            schema-version: 1
            base: [{"ic":"A","sha256":"{{hash ?? BaseHash}}"}]
            entries: [{{entry}}]
            """));
    }

    internal static string RegionEntry(string id = "code", string value = "\"explicit\"", string reason = "\"local requirement\"")
    {
        return $$"""{"ic":"A","layout":"main","region":"{{id}}","property":"access","value":{{value}},"reason":{{reason}}} """.TrimEnd();
    }

    // The restricted reader has no flow mappings, so each JSON value with one is written as block YAML.
    internal static string Block(string text)
    {
        List<string> lines = [];
        foreach (string line in text.Split('\n').Select(static line => line.TrimEnd('\r')))
        {
            int colon = line.IndexOf(": ", StringComparison.Ordinal);
            if (colon < 0 || !line.Contains('{', StringComparison.Ordinal) || line[colon + 2] == '"')
            {
                lines.Add(line);
                continue;
            }

            int indent = line.Length - line.TrimStart().Length;
            Emit(lines, line[indent..colon], JsonNode.Parse(line[(colon + 2)..]), indent);
        }

        return string.Join('\n', lines) + "\n";
    }

    private static void Emit(List<string> lines, string key, JsonNode? value, int indent)
    {
        string prefix = new string(' ', indent) + key + ":";
        if (value is JsonObject mapping)
        {
            lines.Add(prefix);
            EmitMembers(lines, mapping, indent + 2);
        }
        else if (value is JsonArray items && items.Any(static item => item is JsonObject))
        {
            lines.Add(prefix);
            foreach (JsonObject item in items.Cast<JsonObject>())
            {
                lines.Add(new string(' ', indent + 2) + "-");
                EmitMembers(lines, item, indent + 4);
            }
        }
        else
        {
            lines.Add(prefix + " " + (value?.ToJsonString() ?? "null"));
        }
    }

    private static void EmitMembers(List<string> lines, JsonObject mapping, int indent)
    {
        foreach ((string key, JsonNode? value) in mapping)
        {
            Emit(lines, key, value, indent);
        }
    }

    internal static IcTreeSnapshot Success(IcTreeUpdateResult result)
    {
        Assert.True(result.Succeeded, string.Join(";", result.Issues));
        return Assert.IsType<IcTreeSnapshot>(result.Snapshot);
    }
}
