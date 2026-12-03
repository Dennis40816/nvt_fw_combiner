// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcReload;

internal static class IcTreeReloader
{
    internal static IcTreeUpdateResult Create(
        IEnumerable<IcFileSource> builtInSources, IEnumerable<IcFileSource> userSources,
        ImmutableDictionary<string, string> builtInUnitHashes, IcTreeSourceIdentity? builtInIdentity = null)
    {
        try
        {
            ImmutableDictionary<string, string> builtIn = IcFileTreeLoader.SnapshotSources(builtInSources)
                .ToImmutableDictionary(StringComparer.Ordinal);
            ImmutableDictionary<string, string> user = IcFileTreeLoader.SnapshotSources(userSources)
                .ToImmutableDictionary(StringComparer.Ordinal);
            string? packedOverride = builtIn.Keys.FirstOrDefault(IsOverride);
            if (packedOverride is not null)
            {
                throw Issue(IcChangeIssueCode.OverrideOutsideUserFolder, packedOverride);
            }

            RejectUserSchemas(user.Keys);
            ImmutableHashSet<string> all = builtIn.Keys.Concat(user.Keys).ToImmutableHashSet(StringComparer.Ordinal);
            return Update(null, builtIn, user, builtInUnitHashes.WithComparers(StringComparer.Ordinal), all, builtInIdentity);
        }
        catch (IcChangeException error)
        {
            return Failed(null, error.Issue);
        }
        catch (IcBindingException error)
        {
            return Failed(null, SourceIssue(error.Error));
        }
        catch (JsonException)
        {
            return Failed(null, new IcChangeIssue(IcChangeIssueCode.SourceValidation, new SourceMark(1, 1), "schema"));
        }
    }

    internal static IcTreeUpdateResult Recompute(IcTreeSnapshot previous, IEnumerable<IcUserFileChange> changedFiles)
    {
        try
        {
            IcUserFileChange[] batch = [.. changedFiles];
            // Reuse the loader's sole logical-path admission, including duplicate detection.
            Dictionary<string, string> admitted = IcFileTreeLoader.SnapshotSources(batch.Select(static change =>
                new IcFileSource(change.Path, change.Text ?? string.Empty)));
            RejectUserSchemas(admitted.Keys);
            ImmutableDictionary<string, string>.Builder user = previous.UserSources.ToBuilder();
            foreach (IcUserFileChange change in batch)
            {
                string path = change.Path.Replace('\\', '/');
                if (change.Text is null)
                {
                    _ = user.Remove(path);
                }
                else
                {
                    user[path] = change.Text;
                }
            }

            ImmutableDictionary<string, string> updatedUser = user.ToImmutable();
            ImmutableHashSet<string> changed = admitted.Keys.Where(path =>
                previous.UserSources.ContainsKey(path) != updatedUser.ContainsKey(path) ||
                previous.UserSources.GetValueOrDefault(path) != updatedUser.GetValueOrDefault(path))
                .ToImmutableHashSet(StringComparer.Ordinal);
            return changed.Count == 0 ? new IcTreeUpdateResult(previous, [], [], [])
                : Update(previous, previous.BuiltInSources, updatedUser, previous.BuiltInUnitHashes, changed, previous.BuiltInIdentity);
        }
        catch (IcChangeException error)
        {
            return Failed(previous, error.Issue);
        }
        catch (IcBindingException error)
        {
            return Failed(previous, SourceIssue(error.Error));
        }
        catch (JsonException)
        {
            return Failed(previous, new IcChangeIssue(IcChangeIssueCode.SourceValidation, new SourceMark(1, 1), "schema"));
        }
    }

    private static IcTreeUpdateResult Update(
        IcTreeSnapshot? previous, ImmutableDictionary<string, string> builtIn,
        ImmutableDictionary<string, string> user, ImmutableDictionary<string, string> baseHashes,
        ImmutableHashSet<string> changed, IcTreeSourceIdentity? builtInIdentity)
    {
        Dictionary<string, string> effective = builtIn.SetItems(user)
            .Where(static pair => !IsOverride(pair.Key))
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        ImmutableHashSet<string> changedSources = changed.Where(static path =>
            !IsOverride(path) && !path.StartsWith("schema/", StringComparison.Ordinal)).ToImmutableHashSet(StringComparer.Ordinal);
        ImmutableDictionary<string, YamlMapping> documents = IcFileTreeLoader.ReadSnapshotChanges(effective,
            previous?.Documents ?? [], changedSources);
        ImmutableDictionary<string, IcOverrideDocument> overrides = ReadOverrides(previous, user, builtIn, changed);
        ImmutableHashSet<string> affected = previous is null
            ? documents.Keys.Where(static path => path.StartsWith("ic/", StringComparison.Ordinal)).ToImmutableHashSet(StringComparer.Ordinal)
            : previous.Dependencies.AffectedIcPaths(changedSources);
        // Global root/local-id admission runs before the graph creates its indexes.
        // It binds only affected ICs; the new graph adds any newly introduced users.
        IcRuleCatalog catalog = previous is not null && changedSources.Count == 0 ? previous.SourceCatalog
            : IcFileTreeLoader.BindSnapshotChanges(documents, previous?.SourceCatalog, changedSources, affected);
        IcDependencyGraph graph = previous is not null && changedSources.Count == 0 ? previous.Dependencies
            : IcDependencyGraph.Build(documents, previous?.Dependencies, changedSources);
        ImmutableHashSet<string> newlyAffected = graph.AffectedIcPaths(changedSources).Except(affected);
        if (newlyAffected.Count > 0)
        {
            catalog = IcFileTreeLoader.BindSnapshotChanges(documents, catalog, [], newlyAffected);
            affected = affected.Union(newlyAffected);
        }

        affected = affected.Union(OverrideUsers(previous?.OverrideDocuments, overrides, changed, documents));
        ValidateOverrideIds(overrides, catalog);
        ImmutableDictionary<string, IcSnapshotUnit>.Builder units =
            ImmutableDictionary.CreateBuilder<string, IcSnapshotUnit>(StringComparer.Ordinal);
        foreach ((string path, IcFacts facts) in catalog.Ics.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            foreach (string id in facts.IcIds)
            {
                IcSnapshotUnit unit = previous is not null && !affected.Contains(path) && previous.Units.TryGetValue(id, out IcSnapshotUnit? old)
                    ? old : IcOverrideApplier.BuildUnit(id, path, catalog, documents, graph, user, baseHashes, overrides, effective, builtInIdentity);
                units.Add(id, unit);
            }
        }

        IcTreeSnapshot snapshot = new(builtIn, user, baseHashes, documents, catalog, graph, overrides, units.ToImmutable())
        {
            BuiltInIdentity = builtInIdentity,
        };
        ImmutableArray<IcChangeIssue> notices = [.. snapshot.Units.Values.SelectMany(static unit => unit.Notices)
            .Distinct().OrderBy(static issue => issue.Mark.SourcePath, StringComparer.Ordinal).ThenBy(static issue => issue.Subject, StringComparer.Ordinal)];
        return new IcTreeUpdateResult(snapshot, notices, [.. affected.Order(StringComparer.Ordinal)],
            [.. changed.Where(path => !path.StartsWith("schema/", StringComparison.Ordinal) &&
                (effective.ContainsKey(path) || overrides.ContainsKey(path))).Order(StringComparer.Ordinal)]);
    }

    private static ImmutableDictionary<string, IcOverrideDocument> ReadOverrides(
        IcTreeSnapshot? previous, ImmutableDictionary<string, string> user,
        ImmutableDictionary<string, string> builtIn, ImmutableHashSet<string> changed)
    {
        ImmutableDictionary<string, IcOverrideDocument>.Builder documents =
            ImmutableDictionary.CreateBuilder<string, IcOverrideDocument>(StringComparer.Ordinal);
        foreach ((string path, string text) in user.Where(static pair => IsOverride(pair.Key)).OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            if (!path.EndsWith(".yaml", StringComparison.Ordinal) && !path.EndsWith(".yml", StringComparison.Ordinal))
            {
                throw Issue(IcChangeIssueCode.InvalidPath, path);
            }

            if (!builtIn.TryGetValue("schema/override.schema.json", out string? schema))
            {
                throw Issue(IcChangeIssueCode.SourceValidation, "schema/override.schema.json");
            }

            IcOverrideDocument document = previous is not null && !changed.Contains(path) &&
                previous.OverrideDocuments.TryGetValue(path, out IcOverrideDocument? old)
                ? old : IcOverrideReader.Read(path, text, schema);
            documents.Add(path, document);
        }

        HashSet<IcOverrideTarget> targets = [];
        foreach (IcOverrideEntry entry in documents.Values.SelectMany(static document => document.Entries))
        {
            if (!targets.Add(entry.Target))
            {
                throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.DuplicateTarget, entry.Mark, entry.Target.ToString()));
            }
        }

        return documents.ToImmutable();
    }

    private static ImmutableHashSet<string> OverrideUsers(
        ImmutableDictionary<string, IcOverrideDocument>? previous,
        ImmutableDictionary<string, IcOverrideDocument> current, ImmutableHashSet<string> changed,
        ImmutableDictionary<string, YamlMapping> documents)
    {
        HashSet<string> ids = [.. (previous ?? []).Concat(current)
            .Where(pair => changed.Contains(pair.Key)).SelectMany(static pair => pair.Value.Bases.Keys)];
        return documents.Where(pair => pair.Key.StartsWith("ic/", StringComparison.Ordinal) &&
            Strings(pair.Value, "ic").Any(ids.Contains)).Select(static pair => pair.Key).ToImmutableHashSet(StringComparer.Ordinal);
    }

    private static void ValidateOverrideIds(ImmutableDictionary<string, IcOverrideDocument> overrides, IcRuleCatalog catalog)
    {
        HashSet<string> ids = [.. catalog.Ics.Values.SelectMany(static ic => ic.IcIds)];
        foreach (IcOverrideDocument document in overrides.Values)
        {
            string? missing = document.Bases.Keys.FirstOrDefault(id => !ids.Contains(id));
            if (missing is not null)
            {
                throw Issue(IcChangeIssueCode.UnknownId, document.SourcePath, missing);
            }
        }
    }

    private static void RejectUserSchemas(IEnumerable<string> paths)
    {
        string? schema = paths.FirstOrDefault(static path => path.StartsWith("schema/", StringComparison.Ordinal));
        if (schema is not null)
        {
            throw Issue(IcChangeIssueCode.UserSchemaForbidden, schema);
        }
    }

    private static bool IsOverride(string path)
    {
        return path.StartsWith("overrides/", StringComparison.Ordinal);
    }

    private static IcChangeException Issue(IcChangeIssueCode code, string path, string? subject = null)
    {
        return new IcChangeException(new IcChangeIssue(code, new SourceMark(1, 1, path), subject ?? path));
    }

    private static IcChangeIssue SourceIssue(IcFileError error)
    {
        return new IcChangeIssue(IcChangeIssueCode.SourceValidation, error.Mark, error.Subject, error);
    }

    private static IcTreeUpdateResult Failed(IcTreeSnapshot? previous, IcChangeIssue issue)
    {
        return new IcTreeUpdateResult(previous, [issue], [], []);
    }
}
