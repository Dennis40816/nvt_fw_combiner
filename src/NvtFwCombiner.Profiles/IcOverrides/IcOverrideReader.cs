// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcOverrides;

internal static class IcOverrideReader
{
    internal static IcOverrideDocument Read(string path, string text, string schemaText)
    {
        YamlMapping document = Map(WithSource(Value(RestrictedYamlReader.Read(text)), path));
        IcOverrideValidator.Validate(document, schemaText);
        ImmutableDictionary<string, string>.Builder bases = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        foreach (YamlNode item in Items(document, "base"))
        {
            if (!bases.TryAdd(Text(item, "ic"), Text(item, "sha256")))
            {
                throw Error(item, IcFileErrorCode.DuplicateId, Text(item, "ic"));
            }
        }

        ImmutableArray<IcOverrideEntry>.Builder entries = ImmutableArray.CreateBuilder<IcOverrideEntry>();
        HashSet<IcOverrideTarget> targets = [];
        foreach (YamlNode entry in Items(document, "entries"))
        {
            string? region = OptionalText(entry, "region");
            string? field = OptionalText(entry, "field");
            string? setting = OptionalText(entry, "setting");
            int selectors = (region is null ? 0 : 1) + (field is null ? 0 : 1) + (setting is null ? 0 : 1);
            IcOverrideTargetKind kind = region is not null ? IcOverrideTargetKind.Region : field is not null
                ? IcOverrideTargetKind.Field : setting is not null ? IcOverrideTargetKind.Setting : IcOverrideTargetKind.Layout;
            IcOverrideTarget target = new(Text(entry, "ic"), Text(entry, "layout"), kind,
                region ?? field ?? setting, Text(entry, "property"));
            if (selectors > 1)
            {
                throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.ForbiddenTarget, entry.Mark));
            }

            if (!bases.ContainsKey(target.IcId))
            {
                throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.MissingBaseHash, entry.Mark, target.IcId));
            }

            if (!targets.Add(target))
            {
                throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.DuplicateTarget, entry.Mark, target.ToString()));
            }

            entries.Add(new IcOverrideEntry(target, (YamlScalar)Required(entry, "value"), Text(entry, "reason"), entry.Mark));
        }

        return bases.Keys.Any(id => !entries.Any(entry => entry.Target.IcId == id))
            ? throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.ForbiddenTarget, document.Mark, "unused base"))
            : new IcOverrideDocument(path, 1, bases.ToImmutable(), entries.ToImmutable());
    }
}
