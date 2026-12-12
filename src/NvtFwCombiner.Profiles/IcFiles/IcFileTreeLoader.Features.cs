// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial record IcFacts
{
    internal ImmutableDictionary<string, ImmutableArray<FeatureDefinition>> FeaturesByIc { get; init; } = [];
}

internal static partial class IcFileTreeLoader
{
    internal static ImmutableDictionary<string, IcFacts> BindFeatures(
        ImmutableDictionary<string, IcFacts> ics, ImmutableDictionary<string, YamlMapping> documents)
    {
        if (!documents.TryGetValue("catalog/customizations.yaml", out YamlMapping? table))
        {
            return ics;
        }

        HashSet<string> members = [.. ics.Values.SelectMany(static facts => facts.IcIds)];
        FeatureDefinition[] features = [.. Items(table, "features").Select(row => ReadFeature(row, members))];
        // A single source may declare several ICs. Keep membership specific to each ID.
        return ics.ToImmutableDictionary(static pair => pair.Key, pair => pair.Value with
        {
            FeaturesByIc = pair.Value.IcIds.ToImmutableDictionary(static ic => ic, ic =>
                features.Where(feature => feature.Ics[0] == "*" || feature.Ics.Contains(ic)).ToImmutableArray(),
                StringComparer.Ordinal),
        }, StringComparer.Ordinal);
    }

    private static FeatureDefinition ReadFeature(YamlNode row, HashSet<string> members)
    {
        ImmutableArray<string> ics = Strings(row, "ics");
        foreach (string ic in ics)
        {
            if (ic != "*" && !members.Contains(ic))
            {
                throw Error(row, IcFileErrorCode.DanglingReference, ic);
            }
        }

        YamlNode value = Required(row, "default");
        bool required = value is YamlScalar { Text: "required" };
        ImmutableDictionary<string, bool>.Builder byIc = ImmutableDictionary.CreateBuilder<string, bool>(StringComparer.Ordinal);
        if (Optional(row, "by-ic") is { } overrides)
        {
            // Only optional features take a per-IC default; a required feature stays on everywhere it applies.
            if (required)
            {
                throw Error(overrides, IcFileErrorCode.InvalidField, Text(row, "id"));
            }

            foreach (YamlEntry entry in Map(overrides).Entries)
            {
                string ic = entry.Key.Text;
                bool applies = ics[0] == "*" ? members.Contains(ic) : ics.Contains(ic);
                if (!applies)
                {
                    throw Error(entry.Key, IcFileErrorCode.DanglingReference, ic);
                }
                byIc.Add(ic, Boolean(entry.Value));
            }
        }

        FeatureScope scopes = FeatureScope.None;
        foreach (string scope in Strings(row, "scopes"))
        {
            scopes |= scope switch
            {
                "input" => FeatureScope.Input,
                "plan" => FeatureScope.Plan,
                "flash-output" => FeatureScope.FlashOutput,
                "display" => FeatureScope.Display,
                "settings" => FeatureScope.Settings,
                "naming" => FeatureScope.Naming,
                _ => throw Error(row, IcFileErrorCode.InvalidField, scope),
            };
        }

        return new FeatureDefinition(Text(row, "id"), Text(row, "owner"), scopes, ics,
            required ? null : Boolean(value), byIc.ToImmutable(),
            Optional(row, "footer") is { } footer ? new InxFooterPolicy(
                Boolean(Required(footer, "prompt-each-output")), Boolean(Required(footer, "remember-choice")),
                Boolean(Required(footer, "per-flash-code")), Text(footer, "filename-mark"),
                Boolean(Required(footer, "explicit-cli-option"))) : null);
    }
}
