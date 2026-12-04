// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;

namespace NvtFwCombiner.Profiles.IcReload;

internal enum IcValueOriginKind { BuiltIn, UserFile, Override }

internal sealed record IcValueOrigin(
    IcValueOriginKind Kind, string SourcePath, IcTreeSourceIdentity? BuiltInIdentity = null);

internal sealed record IcSnapshotUnit(
    string IcId, string SourcePath, IcRuleCatalog Catalog,
    ImmutableDictionary<string, IcValueOrigin> SourceOrigins,
    ImmutableDictionary<string, IcValueOrigin> ValueOrigins,
    ImmutableArray<IcOverrideReportEntry> Overrides, ImmutableArray<IcChangeIssue> Notices)
{
    // This is a necessary restriction, never a support or Golden certification.
    internal bool IsUserModified => SourceOrigins.Values.Any(static value => value.Kind != IcValueOriginKind.BuiltIn) ||
        !Overrides.IsEmpty;

    internal IcFacts Facts => Catalog.Ics[SourcePath];
}

// Source text and formatter-generated H3 stamps are supplied by the host. This
// pure layer never opens a path, watches files, or computes another file identity.
internal sealed record IcTreeSnapshot(
    ImmutableDictionary<string, string> BuiltInSources,
    ImmutableDictionary<string, string> UserSources,
    ImmutableDictionary<string, string> BuiltInUnitHashes,
    ImmutableDictionary<string, YamlMapping> Documents,
    IcRuleCatalog SourceCatalog,
    IcDependencyGraph Dependencies,
    ImmutableDictionary<string, IcOverrideDocument> OverrideDocuments,
    ImmutableDictionary<string, IcSnapshotUnit> Units)
{
    internal IcTreeSourceIdentity? BuiltInIdentity { get; init; }
}

// Null text deletes only a user file, revealing the packed built-in source again.
internal sealed record IcUserFileChange(string Path, string? Text);

internal sealed record IcTreeUpdateResult(
    IcTreeSnapshot? Snapshot, ImmutableArray<IcChangeIssue> Issues,
    ImmutableArray<string> RecomputedIcPaths, ImmutableArray<string> ParsedSourcePaths)
{
    internal bool Succeeded => Snapshot is not null && Issues.All(static issue => issue.IsNotice);
}
