// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Serialization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class OperationRunSummary
{
    internal static OperationRunSummary FromDeclaration(CompositionOperation operation, OperationRunStatus status,
        IReadOnlyList<ExternalProcessInvocation> executedCommands)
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
        };
    }

    /// <summary>Canonical ordered exclusive merge slots, absent for older operation kinds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ExclusiveMergeSlot>? ExclusiveMergeSlots { get; internal init; }

    /// <summary>Canonical destination union, never the wider descriptive target envelope.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ByteRange>? ExclusiveMergeWriteRanges { get; internal init; }
}
