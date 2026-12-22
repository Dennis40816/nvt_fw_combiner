// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal readonly record struct SourceMark(int Line, int Column, string? SourcePath = null);

internal enum IcFileErrorCode
{
    EmptyDocument,
    InvalidIndentation,
    TabIndentation,
    DuplicateKey,
    AnchorNotAllowed,
    AliasNotAllowed,
    TagNotAllowed,
    MultipleDocuments,
    MultilineScalarNotAllowed,
    UnsupportedSyntax,
    InvalidScalar,
    InvalidFlowSequence,
    NestingTooDeep,
    InvalidHex,
    UnsignedOverflow,
    RangeOverflow,
    EmptyRange,
    EndBeforeStart,
    MissingAddressSpace,
    DuplicateId,
    DanglingReference,
    RegionOutsideLayout,
    RegionOutsideParent,
    RegionPartitionDiscontinuity,
    RegionPartitionIncomplete,
    RegionParentCycle,
    InvalidCondition,
    MissingFact,
    NoVariant,
    AmbiguousVariant,
    UnsupportedStepKind,
    InvalidStepFields,
    InvalidDocument,
    MissingField,
    UnknownField,
    InvalidField,
    UnsupportedPlan,
    InvalidCompilation,
    RuntimeSpecializationNotDeclared,
}

internal sealed record IcFileError(
    IcFileErrorCode Code,
    SourceMark Mark,
    string? Subject = null,
    string? RelatedSubject = null)
{
    internal string? SourcePath => Mark.SourcePath;
    internal IcFileError? ProjectionError { get; init; }
    internal ImmutableArray<CompositionIssue> CompilationIssues { get; init; } = [];
}

internal abstract record IcFileResult<T>
{
    private IcFileResult() { }

    internal sealed record Success(T Value) : IcFileResult<T>;

    internal sealed record Failure(IcFileError Error) : IcFileResult<T>;
}
