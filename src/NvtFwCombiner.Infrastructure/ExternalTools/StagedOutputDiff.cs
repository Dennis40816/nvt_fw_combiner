// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

/// <summary>Compares staged bytes and includes any added or removed tail in the final changed range.</summary>
internal static class StagedOutputDiff
{
    internal static IReadOnlyList<ByteRange> FindChangedRanges(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after)
    {
        int sharedLength = Math.Min(before.Length, after.Length);
        IReadOnlyList<ByteRange> changed = ByteDiff.FindChangedRanges(before[..sharedLength], after[..sharedLength]);
        if (before.Length == after.Length)
        {
            return changed;
        }

        List<ByteRange> ranges = [.. changed];
        ByteRange tail = new(sharedLength, Math.Abs((long)after.Length - before.Length));
        if (ranges.Count > 0 && ranges[^1].EndExclusive == tail.Start)
        {
            ranges[^1] = ByteRange.FromStartEndExclusive(ranges[^1].Start, tail.EndExclusive);
        }
        else
        {
            ranges.Add(tail);
        }

        return ranges;
    }
}
