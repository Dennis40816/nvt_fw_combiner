// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcReload;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcOverrides;

/// <summary>Checks runtime dependency projection against the independently generated fmt lock.</summary>
public sealed class IcDependencyProjectionTests
{
    /// <summary>The runtime source-file edges match fmt's declared uses without recomputing another hash.</summary>
    [Fact]
    public void CanonicalSourceDependenciesMatchTheFormatterLock()
    {
        Dictionary<string, string> text = IcFileTreeLoader.SnapshotSources(IcFileTreeLoaderTests.Snapshot());
        ImmutableHashSet<string> changed = text.Keys.ToImmutableHashSet(StringComparer.Ordinal);
        ImmutableDictionary<string, YamlMapping> documents = IcFileTreeLoader.ReadSnapshotChanges(
            text, [], changed);
        IcDependencyGraph graph = IcDependencyGraph.Build(documents, null, changed);
        using StreamReader reader = File.OpenText(RepositoryPaths.FromRepositoryRoot("profiles", "ic-files", "ic-files.lock.yaml"));
        ImmutableArray<YamlNode> rows = IcDocument.Items(IcFileAssertions.Success(RestrictedYamlReader.Read(reader.ReadToEnd())));

        Assert.Equal<string>(rows.Select(static row => IcDocument.Text(row, "path")).Order(StringComparer.Ordinal),
            graph.Uses.Keys.Order(StringComparer.Ordinal));
        Assert.All(rows, row => Assert.Equal<string>(IcDocument.Strings(row, "uses"),
            graph.Uses[IcDocument.Text(row, "path")].Order(StringComparer.Ordinal)));
    }
}
