// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static ImmutableDictionary<string, IcInvocation> BindInvocations(ImmutableDictionary<string, YamlMapping> documents)
    {
        ImmutableDictionary<string, YamlMapping> tools = documents.Where(static pair => pair.Key.StartsWith("tools/", StringComparison.Ordinal))
            .ToImmutableDictionary(pair => Text(pair.Value, "tool"), static pair => pair.Value, StringComparer.Ordinal);
        foreach (YamlMapping tool in tools.Values)
        {
            _ = Value(IcFileIdIndex.Create(Items(tool, "methods").Select(method =>
                new IdDeclaration("method", Text(method, "method"), method.Mark))));
        }
        YamlNode[] nodes = [.. tools.Values.SelectMany(static tool => Items(tool, "invocations"))];
        _ = Index(nodes);
        ImmutableDictionary<string, IcInvocation>.Builder invocations = ImmutableDictionary.CreateBuilder<string, IcInvocation>(StringComparer.Ordinal);
        foreach (YamlNode node in nodes)
        {
            string id = Text(node, "id");
            if (Text(node, "kind") == "vendor-footer")
            {
                YamlMapping table = Find(documents, Text(node, "file"), node);
                if (OptionalText(table, "tool") != "integrity-methods")
                {
                    throw Error(node, IcFileErrorCode.DanglingReference, "integrity-methods");
                }

                YamlNode method = Items(table, "methods").FirstOrDefault(item => Text(item, "method") == Text(node, "method"))
                    ?? throw Error(node, IcFileErrorCode.DanglingReference, Text(node, "method"));
                invocations.Add(id, new IcFooterInvocation(id, Text(node, "method"), Text(method, "algorithm"),
                    Integer(Required(method, "digest-length")), Text(method, "digest-encoding")));
                continue;
            }

            YamlMapping tool = Find(tools, Text(node, "tool"), node);
            ImmutableDictionary<string, YamlNode> parameters = Index(Items(tool, "parameters"));
            ImmutableArray<IcToolArtifact> artifacts = [.. Items(node, "artifacts").Select(artifact =>
                new IcToolArtifact(Text(artifact, "id"), IcRuleBinder.Endpoint(Required(artifact, "from")), OptionalText(artifact, "basename")))];
            ImmutableArray<IcToolCommand> commands = [.. Items(node, "commands").Select(command =>
                new IcToolCommand(Text(command, "id"), IcRuleBinder.Steps(command, "blocks"), Parameters(command, parameters)))];
            if (commands.Any(command => command.Parameters.ArtifactOrder.Any(artifactId => !artifacts.Any(artifact => artifact.Id == artifactId))))
            {
                throw Error(node, IcFileErrorCode.DanglingReference, "artifact-order");
            }

            invocations.Add(id, new IcExternalInvocation(id, Text(node, "kind"), Text(node, "tool"), Text(node, "invocation"),
                IcRuleBinder.Endpoint(Required(node, "stage")), [.. Items(node, "may-read").Select(IcRuleBinder.Endpoint)],
                [.. Items(node, "may-write").Select(IcRuleBinder.Endpoint)], IcRuleBinder.Steps(node, "pre"), commands, artifacts,
                Optional(node, "placed-write") is { } placed ? Placement(placed) : null,
                new IcToolMetadata(OptionalText(tool, "version"), OptionalText(tool, "architecture"), OptionalText(tool, "platform")))
            {
                StagedSources = [.. Items(node, "staged-sources").Select(binding =>
                    (IcRuleBinder.Endpoint(Required(binding, "from")), IcRuleBinder.Endpoint(Required(binding, "to"))))],
            });
        }

        return invocations.ToImmutable();
    }

    private static IcToolParameters Parameters(YamlNode command, ImmutableDictionary<string, YamlNode> parameters)
    {
        YamlNode refs = Required(command, "parameter-refs");
        Dictionary<string, YamlNode> selected = new(StringComparer.Ordinal);
        foreach (YamlEntry entry in Map(refs).Entries)
        {
            YamlNode parameter = Find(parameters, Text(entry.Value), refs);
            if (OptionalText(parameter, "for-mode") is { } modeScope &&
                (entry.Key.Text != "crc" || modeScope != Text(refs, "mode")))
            {
                throw Error(entry.Value, IcFileErrorCode.InvalidField, "for-mode");
            }

            selected.Add(entry.Key.Text, Required(parameter, entry.Key.Text));
        }

        return new IcToolParameters(Text(selected["family"]), Text(selected["mode"]),
            selected.TryGetValue("crc", out YamlNode? crc) ? Text(crc) : null,
            selected.TryGetValue("artifact-order", out YamlNode? order) ? [.. Items(order).Select(Text)] : [],
            selected.TryGetValue("b-offset", out YamlNode? offset) ? Hex(offset) : null);
    }

    private static IcPlacement Placement(YamlNode node)
    {
        return new IcPlacement(Text(node, "marker"), IcRuleBinder.Endpoint(Required(node, "within")), Hex(Required(node, "length")),
            [.. Items(node, "expected-start").Select(item => new IcExpectedPlacement(Integer(Required(item, "ic-count")),
                IcRuleBinder.Endpoint(Required(item, "at"))))], Text(node, "on-mismatch"));
    }
}
