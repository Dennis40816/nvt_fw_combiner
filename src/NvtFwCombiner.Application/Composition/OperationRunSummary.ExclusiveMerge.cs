// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class OperationRunSummary
{
    internal static OperationRunSummary FromDeclaration(CompositionOperation operation, OperationRunStatus status,
        IReadOnlyList<ExternalProcessInvocation> executedCommands, IReadOnlyList<CompositionIssue>? executionIssues = null)
    {
        ExternalProcessorInvocation? invocation = operation.ExternalProcessorInvocation;
        return new OperationRunSummary(operation.OperationId, operation.Sequence, operation.Kind, status,
            operation.SourceSpaceId, operation.SourceRange, operation.TargetSpaceId, operation.TargetRange,
            operation.OverlapPolicy, invocation?.ProcessorId, invocation?.ToolBindingId,
            invocation?.AllowedReadRanges ?? [], invocation?.AllowedWriteRanges ?? [], operation.Reason,
            operation.Provenance, executedCommands)
        {
            ExclusiveMergeSlots = operation.Kind == CompositionOperationKind.ExclusiveMerge
                ? operation.ExclusiveMergeSlots : null,
            ExclusiveMergeWriteRanges = operation.Kind == CompositionOperationKind.ExclusiveMerge
                ? operation.DeclaredWriteRanges : null,
            Issues = operation.Kind == CompositionOperationKind.ExclusiveMerge
                ? ProjectIssues(operation.OperationId, executionIssues ?? []) : null,
        };
    }

    /// <summary>Canonical ordered exclusive merge slots, absent for older operation kinds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ExclusiveMergeSlot>? ExclusiveMergeSlots { get; internal init; }

    /// <summary>Canonical destination union, never the wider descriptive target envelope.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ByteRange>? ExclusiveMergeWriteRanges { get; internal init; }

    /// <summary>Original execution issues for this exclusive merge, absent when none were emitted.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<CompositionIssue>? Issues { get; internal init; }

    private static ReadOnlyCollection<CompositionIssue>? ProjectIssues(string operationId, IReadOnlyList<CompositionIssue> issues)
    {
        CompositionIssue[] matches = [.. issues.Where(issue => issue.OperationId == operationId)];
        return matches.Length == 0 ? null : Array.AsReadOnly(matches);
    }
}
