// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

public static partial class CompositionEngine
{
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
                byte value = ReadExclusiveMergeContributors(operation, sources, address, contributors);
                conflicts.Observe(address, contributors);
                if (contributors.Count == 1)
                {
                    candidate[checked((int)(address - operation.TargetRange.Start))] = value;
                }
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        ExclusiveMergeOverlapFailure? failure = conflicts.Complete(operation.TargetSpaceId);
        if (failure is not null)
        {
            return new CompositionIssue(CompositionIssueCodes.ExecutionExclusiveMergeOverlap,
                $"Exclusive merge '{operation.OperationId}' has {failure.TotalRangeCount} conflicting ranges in target space '{failure.TargetSpaceId}'.",
                operation.OperationId, exclusiveMergeOverlap: failure);
        }
        foreach (ByteRange range in writeRanges)
        {
            candidate.AsSpan(checked((int)(range.Start - operation.TargetRange.Start)), checked((int)range.Length))
                .CopyTo(target.AsSpan(checked((int)range.Start), checked((int)range.Length)));
        }
        return null;
    }

    private static byte ReadExclusiveMergeContributors(
        CompositionOperation operation, byte[][] sources, long address, List<string> contributors)
    {
        byte value = 0xFF;
        for (int index = 0; index < operation.ExclusiveMergeSlots.Count; index++)
        {
            ExclusiveMergeSlot slot = operation.ExclusiveMergeSlots[index];
            if (!slot.DestinationRange.Contains(address))
            {
                continue;
            }
            long offset = checked(slot.SourceWindow.Start + address - slot.DestinationRange.Start);
            byte current = sources[index][checked((int)offset)];
            if (current != 0xFF)
            {
                contributors.Add(slot.SlotId);
                value = current;
            }
        }
        return value;
    }

    // Per-execution state, never shared across runs. Only retained details allocate range objects.
    private sealed class ExclusiveMergeConflictCollector
    {
        private readonly List<ExclusiveMergeOverlapRange> _ranges = [];
        private readonly List<string> _pendingSlots = [];
        private long _start;
        private long _end;
        private long _total;

        internal void Observe(long address, List<string> slots)
        {
            if (slots.Count >= 2 && _end == address && _pendingSlots.SequenceEqual(slots, StringComparer.Ordinal))
            {
                _end = checked(address + 1);
                return;
            }
            Flush();
            if (slots.Count >= 2)
            {
                _start = address;
                _end = checked(address + 1);
                _pendingSlots.AddRange(slots);
            }
        }

        internal ExclusiveMergeOverlapFailure? Complete(string targetSpaceId)
        {
            Flush();
            return _total == 0 ? null : new ExclusiveMergeOverlapFailure(targetSpaceId, _ranges, _total);
        }

        private void Flush()
        {
            if (_pendingSlots.Count == 0)
            {
                return;
            }
            _total = checked(_total + 1);
            if (_ranges.Count < ExclusiveMergeOverlapFailure.MaximumReportedRanges)
            {
                _ranges.Add(new ExclusiveMergeOverlapRange(ByteRange.FromStartEndExclusive(_start, _end), _pendingSlots));
            }
            _pendingSlots.Clear();
        }
    }
}
