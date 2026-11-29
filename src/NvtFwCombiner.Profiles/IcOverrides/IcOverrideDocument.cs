// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.IcOverrides;

internal enum IcOverrideTargetKind { Layout, Region, Field, Setting }

internal sealed record IcOverrideTarget(
    string IcId, string LayoutId, IcOverrideTargetKind Kind, string? Id, string Property);

internal sealed record IcOverrideEntry(IcOverrideTarget Target, YamlScalar Value, string Reason, SourceMark Mark);

internal sealed record IcOverrideDocument(
    string SourcePath, int SchemaVersion, ImmutableDictionary<string, string> Bases,
    ImmutableArray<IcOverrideEntry> Entries);

internal sealed record IcOverrideReportEntry(
    IcOverrideTarget Target, YamlScalar OldValue, YamlScalar NewValue, string Reason, string SourcePath);

internal enum IcChangeIssueCode
{
    SourceValidation,
    InvalidPath,
    UserSchemaForbidden,
    OverrideOutsideUserFolder,
    UnsupportedSchemaVersion,
    UnknownId,
    WrongType,
    MissingReason,
    ForbiddenTarget,
    DuplicateTarget,
    AmbiguousSetting,
    MissingBaseHash,
    BaseChanged,
}

internal sealed record IcChangeIssue(
    IcChangeIssueCode Code, SourceMark Mark, string? Subject = null,
    IcFileError? SourceError = null, string? ExpectedBase = null, string? ActualBase = null)
{
    internal bool IsNotice => Code == IcChangeIssueCode.BaseChanged;
}

// Only catches user-data admission failures at the snapshot transaction boundary.
internal sealed class IcChangeException(IcChangeIssue issue) : Exception(issue.Code.ToString())
{
    internal IcChangeIssue Issue { get; } = issue;
}
