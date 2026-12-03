// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcReload;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcOverrides;

internal static class IcOverrideApplier
{
    internal static IcTreeUpdateResult Apply(IcTreeSnapshot snapshot, IcFileSource userOverride)
    {
        return !userOverride.Path.Replace('\\', '/').StartsWith("overrides/", StringComparison.Ordinal)
            ? new IcTreeUpdateResult(snapshot,
                [new IcChangeIssue(IcChangeIssueCode.OverrideOutsideUserFolder, new SourceMark(1, 1), userOverride.Path)], [], [])
            : IcTreeReloader.Recompute(snapshot, [new IcUserFileChange(userOverride.Path, userOverride.Text)]);
    }

    internal static IcSnapshotUnit BuildUnit(
        string icId, string path, IcRuleCatalog sourceCatalog,
        ImmutableDictionary<string, YamlMapping> sourceDocuments, IcDependencyGraph dependencies,
        ImmutableDictionary<string, string> userSources, ImmutableDictionary<string, string> baseHashes,
        ImmutableDictionary<string, IcOverrideDocument> overrides, Dictionary<string, string> sourceText,
        IcTreeSourceIdentity? builtInIdentity = null)
    {
        ImmutableDictionary<string, YamlMapping> documents = sourceDocuments;
        YamlMapping expanded = IcFileTreeLoader.ExpandedSnapshotDocument(documents[path], documents);
        documents = documents.SetItem(path, expanded);
        ImmutableHashSet<string>.Builder changed = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        ImmutableArray<IcOverrideReportEntry>.Builder report = ImmutableArray.CreateBuilder<IcOverrideReportEntry>();
        ImmutableArray<IcChangeIssue>.Builder notices = ImmutableArray.CreateBuilder<IcChangeIssue>();
        foreach (IcOverrideDocument document in overrides.Values.OrderBy(static item => item.SourcePath, StringComparer.Ordinal))
        {
            if (!document.Bases.ContainsKey(icId))
            {
                continue;
            }

            ImmutableArray<IcChangeIssue> stale = BaseNotices(document, baseHashes);
            if (!stale.IsEmpty)
            {
                notices.AddRange(stale);
                continue;
            }

            foreach (IcOverrideEntry entry in document.Entries.Where(entry => entry.Target.IcId == icId))
            {
                documents = ApplyEntry(path, documents, entry, document.SourcePath, changed, report);
            }
        }

        IcRuleCatalog catalog = changed.Count == 0
            ? sourceCatalog with { Ics = sourceCatalog.Ics.Where(pair => pair.Key == path).ToImmutableDictionary(StringComparer.Ordinal) }
            : IcFileTreeLoader.BindOverrideUnit(path, documents, sourceCatalog, changed.ToImmutable(), sourceText);
        IcFacts facts = catalog.Ics[path];
        if (facts.IcIds.Length > 1)
        {
            // Narrow IC selection without deleting bindings needed by declared
            // recompute/bank-processing dependencies in a multi-id source.
            facts = facts with { IcIds = [icId] };
            catalog = catalog with { Ics = catalog.Ics.SetItem(path, facts) };
        }

        HashSet<string> ruleIds = [.. facts.Bindings.Values.Select(static binding => binding.RuleId)];
        ImmutableHashSet<string> closure = dependencies.Closure(path);
        HashSet<string> invocationIds = [.. closure.Where(static source => source.StartsWith("tools/", StringComparison.Ordinal))
            .SelectMany(source => Items(documents[source], "invocations")).Select(static invocation => Text(invocation, "id"))];
        catalog = catalog with
        {
            Rules = catalog.Rules.Where(pair => ruleIds.Contains(pair.Key)).ToImmutableDictionary(StringComparer.Ordinal),
            Invocations = catalog.Invocations.Where(pair => invocationIds.Contains(pair.Key)).ToImmutableDictionary(StringComparer.Ordinal),
        };
        ImmutableDictionary<string, IcValueOrigin> origins = closure.ToImmutableDictionary(
            static source => source, source => new IcValueOrigin(userSources.ContainsKey(source)
                ? IcValueOriginKind.UserFile : IcValueOriginKind.BuiltIn, source,
                userSources.ContainsKey(source) ? null : builtInIdentity), StringComparer.Ordinal);
        return new IcSnapshotUnit(icId, path, catalog, origins,
            IcSnapshotProvenance.Values(documents, closure, userSources, builtInIdentity), report.ToImmutable(), notices.ToImmutable());
    }

    private static ImmutableArray<IcChangeIssue> BaseNotices(
        IcOverrideDocument document, ImmutableDictionary<string, string> baseHashes)
    {
        ImmutableArray<IcChangeIssue>.Builder notices = ImmutableArray.CreateBuilder<IcChangeIssue>();
        foreach ((string id, string expected) in document.Bases.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            if (!baseHashes.TryGetValue(id, out string? actual))
            {
                throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.MissingBaseHash,
                    new SourceMark(1, 1, document.SourcePath), id));
            }

            if (actual != expected)
            {
                notices.Add(new IcChangeIssue(IcChangeIssueCode.BaseChanged,
                    new SourceMark(1, 1, document.SourcePath), id, ExpectedBase: expected, ActualBase: actual));
            }
        }

        return notices.ToImmutable();
    }

    private static ImmutableDictionary<string, YamlMapping> ApplyEntry(
        string icPath, ImmutableDictionary<string, YamlMapping> documents, IcOverrideEntry entry,
        string overridePath, ImmutableHashSet<string>.Builder changed,
        ImmutableArray<IcOverrideReportEntry>.Builder report)
    {
        IcOverrideTarget target = entry.Target;
        YamlMapping document = documents[icPath];
        YamlMapping layout = FindItem(Items(document, "layouts"), target.LayoutId, entry);
        if (target.Kind == IcOverrideTargetKind.Setting)
        {
            return ApplySetting(icPath, documents, entry, overridePath, changed, report);
        }

        string? group = target.Kind switch
        {
            IcOverrideTargetKind.Region => "regions",
            IcOverrideTargetKind.Field => "fields",
            IcOverrideTargetKind.Layout => null,
            IcOverrideTargetKind.Setting => throw new InvalidOperationException("Settings have a separate source declaration."),
            _ => throw new InvalidOperationException("Unknown override target kind."),
        };
        YamlMapping node = group is null ? layout : FindItem(Items(layout, group), target.Id!, entry);
        YamlMapping updated = ReplaceScalar(node, target.Property.Split('.'), 0, entry, overridePath, report);
        YamlMapping updatedLayout = group is null ? updated : ReplaceItem(layout, group, target.Id!, updated);
        documents = documents.SetItem(icPath, ReplaceItem(document, "layouts", target.LayoutId, updatedLayout));
        _ = changed.Add(icPath);
        return documents;
    }

    private static YamlMapping ReplaceScalar(
        YamlMapping node, string[] property, int index, IcOverrideEntry entry,
        string overridePath, ImmutableArray<IcOverrideReportEntry>.Builder report)
    {
        YamlNode value = Optional(node, property[index]) ?? throw Failure(IcChangeIssueCode.ForbiddenTarget, entry);
        if (index < property.Length - 1)
        {
            return IcFileTreeLoader.ReplaceSnapshotValue(node, property[index],
                ReplaceScalar(Map(value), property, index + 1, entry, overridePath, report)) with
            {
                Mark = entry.Mark with { SourcePath = overridePath },
            };
        }

        if (value is not YamlScalar old)
        {
            throw Failure(IcChangeIssueCode.ForbiddenTarget, entry);
        }

        if (old.Kind != entry.Value.Kind)
        {
            throw Failure(IcChangeIssueCode.WrongType, entry);
        }

        YamlScalar replacement = entry.Value with { Mark = entry.Value.Mark with { SourcePath = overridePath } };
        report.Add(new IcOverrideReportEntry(entry.Target, old, replacement, entry.Reason, overridePath));
        return IcFileTreeLoader.ReplaceSnapshotValue(node, property[index], replacement) with { Mark = replacement.Mark };
    }

    private static ImmutableDictionary<string, YamlMapping> ApplySetting(
        string icPath, ImmutableDictionary<string, YamlMapping> documents, IcOverrideEntry entry,
        string overridePath, ImmutableHashSet<string>.Builder changed,
        ImmutableArray<IcOverrideReportEntry>.Builder report)
    {
        YamlMapping ic = documents[icPath];
        List<SettingSite> sites = [];
        foreach (YamlNode binding in Items(ic, "rules"))
        {
            YamlMapping rule = documents.Values.First(node => OptionalText(node, "rule") == Text(binding, "rule"));
            string rulePath = rule.Mark.SourcePath!;
            foreach (YamlNode link in Items(binding, "plan-bindings").Where(link => Text(link, "layout") == entry.Target.LayoutId))
            {
                YamlMapping plan = FindItem(Items(rule, "plans"), Text(link, "plan"), entry);
                string[] groups = ["settings", "option-defaults"];
                foreach (string group in groups)
                {
                    if (Items(plan, group).Any(setting => Text(setting, "id") == entry.Target.Id))
                    {
                        sites.Add(new SettingSite(rulePath, Text(plan, "id"), group));
                    }
                }
            }
        }

        SettingSite[] distinct = [.. sites.Distinct()];
        if (distinct.Length != 1)
        {
            throw Failure(distinct.Length == 0 ? IcChangeIssueCode.UnknownId : IcChangeIssueCode.AmbiguousSetting, entry);
        }

        SettingSite site = distinct[0];
        string ruleId = Text(documents[site.Path], "rule");
        if (Items(ic, "rules").Where(binding => Text(binding, "rule") == ruleId)
            .SelectMany(static binding => Items(binding, "plan-bindings"))
            .Any(link => Text(link, "plan") == site.PlanId && Text(link, "layout") != entry.Target.LayoutId))
        {
            throw Failure(IcChangeIssueCode.AmbiguousSetting, entry);
        }

        YamlMapping rawRule = documents[site.Path];
        YamlMapping rawPlan = FindItem(Items(rawRule, "plans"), site.PlanId, entry);
        YamlMapping rawSetting = FindItem(Items(rawPlan, site.Group), entry.Target.Id!, entry);
        YamlMapping newSetting = ReplaceScalar(rawSetting, ["default"], 0, entry, overridePath, report);
        YamlMapping newPlan = ReplaceItem(rawPlan, site.Group, entry.Target.Id!, newSetting);
        _ = changed.Add(site.Path);
        return documents.SetItem(site.Path, ReplaceItem(rawRule, "plans", site.PlanId, newPlan));
    }

    private static YamlMapping FindItem(ImmutableArray<YamlNode> items, string id, IcOverrideEntry entry)
    {
        return items.FirstOrDefault(item => Text(item, "id") == id) is YamlMapping mapping
            ? mapping : throw Failure(IcChangeIssueCode.UnknownId, entry);
    }

    private static YamlMapping ReplaceItem(YamlMapping node, string group, string id, YamlMapping updated)
    {
        return IcFileTreeLoader.ReplaceSnapshotValue(node, group,
            new YamlSequence([.. Items(node, group).Select(item => Text(item, "id") == id ? updated : item)], node.Mark));
    }

    private static IcChangeException Failure(IcChangeIssueCode code, IcOverrideEntry entry)
    {
        return new IcChangeException(new IcChangeIssue(code, entry.Mark, entry.Target.ToString()));
    }

    private sealed record SettingSite(string Path, string PlanId, string Group);
}
