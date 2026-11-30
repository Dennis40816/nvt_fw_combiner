// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcReload;

internal static class IcSnapshotProvenance
{
    internal static ImmutableDictionary<string, IcValueOrigin> Values(
        ImmutableDictionary<string, YamlMapping> documents, ImmutableHashSet<string> closure,
        ImmutableDictionary<string, string> userSources, IcTreeSourceIdentity? builtInIdentity = null)
    {
        ImmutableDictionary<string, IcValueOrigin>.Builder values =
            ImmutableDictionary.CreateBuilder<string, IcValueOrigin>(StringComparer.Ordinal);
        foreach (string source in closure)
        {
            Visit(documents[source], source + "#", source, userSources, values, builtInIdentity);
        }

        return values.ToImmutable();
    }

    private static void Visit(
        YamlNode node, string address, string containingSource, ImmutableDictionary<string, string> userSources,
        ImmutableDictionary<string, IcValueOrigin>.Builder values, IcTreeSourceIdentity? builtInIdentity)
    {
        switch (node)
        {
            case YamlScalar:
                string source = node.Mark.SourcePath ?? containingSource;
                IcValueOriginKind kind = source.StartsWith("overrides/", StringComparison.Ordinal)
                    ? IcValueOriginKind.Override : userSources.ContainsKey(source)
                        ? IcValueOriginKind.UserFile : IcValueOriginKind.BuiltIn;
                values.Add(address, new IcValueOrigin(kind, source,
                    kind == IcValueOriginKind.BuiltIn ? builtInIdentity : null));
                break;
            case YamlMapping mapping:
                foreach (YamlEntry entry in mapping.Entries)
                {
                    Visit(entry.Value, address + "/" + Escape(entry.Key.Text), containingSource, userSources, values, builtInIdentity);
                }
                break;
            case YamlSequence sequence:
                for (int index = 0; index < sequence.Items.Length; index++)
                {
                    YamlNode item = sequence.Items[index];
                    string key = item is YamlMapping && OptionalText(item, "id") is { } id
                        ? id : index.ToString(CultureInfo.InvariantCulture);
                    Visit(item, address + "/" + Escape(key), containingSource, userSources, values, builtInIdentity);
                }
                break;
            default:
                throw new InvalidOperationException("Unknown YAML node.");
        }
    }

    private static string Escape(string value)
    {
        return value.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
    }
}
