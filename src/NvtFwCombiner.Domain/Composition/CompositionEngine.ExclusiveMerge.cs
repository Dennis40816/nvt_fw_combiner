// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public static partial class CompositionEngine
{
    // Feature: NfcExclusiveMerge
    internal static CompositionIssue? ApplyExclusiveMerge(
        CompositionOperation operation,
        Dictionary<string, byte[]> input,
        Dictionary<string, byte[]> mutableBuffers,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        byte[] target = mutableBuffers[operation.TargetSpaceId];
        byte[] candidate = ReadSlice(target, operation.TargetRange);
        byte[][] sources = [.. operation.ExclusiveMergeSlots.Select(slot =>
            mutableBuffers.TryGetValue(slot.SourceSpaceId, out byte[]? source) ? source : input[slot.SourceSpaceId])];
        ExclusiveMergeConflictCollector conflicts = new();
        ExclusiveMergeConflictCollector equalOverlaps = new();
        List<string> contributors = [];
        IReadOnlyList<ByteRange> writeRanges = operation.DeclaredWriteRanges;
        foreach (ByteRange range in writeRanges)
        {
            for (long address = range.Start; address < range.EndExclusive; address++)
            {
                if ((address & 0xFFF) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                contributors.Clear();
                (byte value, bool differentValues) = ReadExclusiveMergeContributors(operation, sources, address, contributors);
                conflicts.Observe(address, contributors, differentValues);
                equalOverlaps.Observe(address, contributors, !differentValues);
                if (contributors.Count > 0 && !differentValues)
                {
                    candidate[checked((int)(address - operation.TargetRange.Start))] = value;
                }
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        ExclusiveMergeOverlapDiagnostic? failure = conflicts.Complete(operation.TargetSpaceId);
        if (failure is not null)
        {
            return CreateExclusiveMergeIssue(operation, failure, equalValues: false);
        }
        ExclusiveMergeOverlapDiagnostic? warning = equalOverlaps.Complete(operation.TargetSpaceId);
        CompositionIssue? issue = warning is null ? null : CreateExclusiveMergeIssue(operation, warning, equalValues: true);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (ByteRange range in writeRanges)
        {
            candidate.AsSpan(checked((int)(range.Start - operation.TargetRange.Start)), checked((int)range.Length))
                .CopyTo(target.AsSpan(checked((int)range.Start), checked((int)range.Length)));
        }
        return issue;
    }

    private static CompositionIssue CreateExclusiveMergeIssue(
        CompositionOperation operation, ExclusiveMergeOverlapDiagnostic diagnostic, bool equalValues)
    {
        string description = equalValues ? "equal-valued overlapping" : "different-valued conflicting";
        return new CompositionIssue(
            equalValues ? CompositionIssueCodes.ExecutionExclusiveMergeEqualValues : CompositionIssueCodes.ExecutionExclusiveMergeOverlap,
            FormattableString.Invariant($"Exclusive merge '{operation.OperationId}' has {diagnostic.TotalRangeCount} {description} ranges in target space '{diagnostic.TargetSpaceId}': {diagnostic.RangeDetails}. Reported {diagnostic.Ranges.Count}/{diagnostic.TotalRangeCount} ranges."),
            operation.OperationId, equalValues ? CompositionIssueSeverity.Warning : CompositionIssueSeverity.Error,
            diagnostic);
    }

    private static (byte Value, bool DifferentValues) ReadExclusiveMergeContributors(
        CompositionOperation operation, byte[][] sources, long address, List<string> contributors)
    {
        byte value = GeneralMergeOutputInitializer.DefaultFillByte;
        bool differentValues = false;
        for (int index = 0; index < operation.ExclusiveMergeSlots.Count; index++)
        {
            ExclusiveMergeSlot slot = operation.ExclusiveMergeSlots[index];
            if (!slot.DestinationRange.Contains(address))
            {
                continue;
            }
            long offset = checked(slot.SourceWindow.Start + address - slot.DestinationRange.Start);
            byte current = sources[index][checked((int)offset)];
            if (current != GeneralMergeOutputInitializer.DefaultFillByte)
            {
                differentValues |= contributors.Count > 0 && current != value;
                contributors.Add(slot.SlotId);
                value = current;
            }
        }
        return (value, differentValues);
    }

    // Per-execution state, never shared across runs. Only retained details allocate range objects.
    private sealed class ExclusiveMergeConflictCollector
    {
        private readonly List<ExclusiveMergeOverlapRange> _ranges = [];
        private readonly List<string> _pendingSlots = [];
        private long _start;
        private long _end;
        private long _total;

        internal void Observe(long address, List<string> slots, bool applies)
        {
            if (applies && slots.Count >= 2 && _end == address && _pendingSlots.SequenceEqual(slots, StringComparer.Ordinal))
            {
                _end = checked(address + 1);
                return;
            }
            Flush();
            if (applies && slots.Count >= 2)
            {
                _start = address;
                _end = checked(address + 1);
                _pendingSlots.AddRange(slots);
            }
        }

        internal ExclusiveMergeOverlapDiagnostic? Complete(string targetSpaceId)
        {
            Flush();
            return _total == 0 ? null : new ExclusiveMergeOverlapDiagnostic(targetSpaceId, _ranges, _total);
        }

        private void Flush()
        {
            if (_pendingSlots.Count == 0)
            {
                return;
            }
            _total = checked(_total + 1);
            if (_ranges.Count < ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges)
            {
                _ranges.Add(new ExclusiveMergeOverlapRange(ByteRange.FromStartEndExclusive(_start, _end), _pendingSlots));
            }
            _pendingSlots.Clear();
        }
    }
}
