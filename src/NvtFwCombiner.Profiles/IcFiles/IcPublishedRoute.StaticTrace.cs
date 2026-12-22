// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial record IcPublishedProfile
{
    internal IcPublishedStaticTrace? StaticTrace { get; init; }
}

internal sealed record IcPublishedStaticTrace(
    ImmutableArray<IcPublishedOperationTrace> Operations,
    ImmutableArray<IcPublishedValidationTrace> Validations);

internal sealed record IcPublishedOperationTrace(string OperationId, int Sequence, string Reason)
{
    internal ImmutableArray<string> Layouts { get; init; } = [];
}

internal sealed record IcPublishedValidationTrace(string RuleId, string IssueCode, string ViewId)
{
    internal ImmutableArray<string> Layouts { get; init; } = [];
}

internal sealed partial record IcStep
{
    internal int? Sequence { get; init; }
    internal string? Reason { get; init; }
}
