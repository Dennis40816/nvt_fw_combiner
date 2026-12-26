using System.Collections.ObjectModel;

namespace NvtFwCombiner.Application.HexEditor;

public sealed partial class RawBinaryEditorSession
{
    private static readonly ReadOnlyCollection<RawBinaryEditorStructuralChange> NoStructuralChanges =
        Array.AsReadOnly<RawBinaryEditorStructuralChange>([]);

    /// <summary>Returns contiguous changed blocks and their current value/structural causes.</summary>
    public IReadOnlyList<RawBinaryEditorChangedRange> GetChangedRanges()
    {
        if (_cachedChangedRanges is null)
        {
            RebuildStructuralChanges(_originalOffsets!, _original!.Length);
            _cachedChangedRanges = BuildChangedRanges(0, _working!.Count);
        }

        return _cachedChangedRanges;
    }

    private ReadOnlyCollection<RawBinaryEditorChangedRange> BuildChangedRanges(int start, int length)
    {
        int endExclusive = checked(start + length);
        IReadOnlyList<RawBinaryEditorChangedRange> previous = _cachedChangedRanges ?? [];
        int first = 0;
        while (first < previous.Count && previous[first].EndExclusive < start)
        {
            first++;
        }

        int after = first;
        while (after < previous.Count && previous[after].Start <= endExclusive)
        {
            after++;
        }

        // Only the two edge blocks can have value runs outside the overwritten bytes.
        RawBinaryEditorChangedRange? left = first < after ? previous[first] : null;
        RawBinaryEditorChangedRange? right = first < after ? previous[after - 1] : null;
        List<RawBinaryEditorValueChange> values = GetValueChanges(
            start, endExclusive, left?.ValueChanges ?? [], right?.ValueChanges ?? []);
        var next = new List<RawBinaryEditorChangedRange>(previous.Count - (after - first) + 2);
        for (int index = 0; index < first; index++)
        {
            next.Add(previous[index]);
        }

        long windowStart = Math.Min(start, left?.Start ?? start);
        long windowEnd = _cachedChangedRanges is null
            ? Math.Max(endExclusive, _original!.Length)
            : Math.Max(endExclusive, right?.EndExclusive ?? endExclusive);
        AppendChangedBlocks(next, values, windowStart, windowEnd);
        for (int index = after; index < previous.Count; index++)
        {
            next.Add(previous[index]);
        }

        return next.AsReadOnly();
    }

    private void AppendChangedBlocks(
        List<RawBinaryEditorChangedRange> blocks,
        List<RawBinaryEditorValueChange> values,
        long windowStart,
        long windowEnd)
    {
        int span = 0;
        while (span < _structuralSpans.Count && _structuralSpans[span].EndExclusive <= windowStart)
        {
            span++;
        }

        int value = 0;
        while (value < values.Count || (span < _structuralSpans.Count && _structuralSpans[span].Start < windowEnd))
        {
            long start = Math.Min(
                value < values.Count ? values[value].Start : windowEnd,
                span < _structuralSpans.Count ? _structuralSpans[span].Start : windowEnd);
            long end = start;
            int firstValue = value;
            int firstSpan = span;
            // Both lists are ordered. A touching run on either axis can extend the same block.
            while (true)
            {
                if (value < values.Count && values[value].Start <= end)
                {
                    end = Math.Max(end, values[value++].EndExclusive);
                }
                else if (span < _structuralSpans.Count && _structuralSpans[span].Start <= end)
                {
                    end = Math.Max(end, _structuralSpans[span++].EndExclusive);
                }
                else
                {
                    break;
                }
            }

            RawBinaryEditorChangeKind kind = value > firstValue
                ? RawBinaryEditorChangeKind.Data
                : RawBinaryEditorChangeKind.None;
            ReadOnlyCollection<RawBinaryEditorStructuralChange> causes = NoStructuralChanges;
            if (span > firstSpan)
            {
                kind |= RawBinaryEditorChangeKind.Structural;
                int firstCause = firstSpan == 0 ? 0 : _structuralSpans[firstSpan - 1].CauseEnd;
                causes = _structuralChanges.GetRange(firstCause, _structuralSpans[span - 1].CauseEnd - firstCause).AsReadOnly();
            }

            blocks.Add(new RawBinaryEditorChangedRange(
                start, end, kind, values.GetRange(firstValue, value - firstValue).AsReadOnly(), causes));
        }
    }

    private static bool IsShifted(int displayAddress, int originalAddress)
    {
        return originalAddress != displayAddress;
    }

    private static RawBinaryEditorChangeKind GetChangeKind(
        int displayAddress,
        int originalAddress,
        byte currentValue,
        byte[] originalDocument)
    {
        RawBinaryEditorChangeKind result = RawBinaryEditorChangeKind.None;
        if (originalAddress != InsertedOriginalOffset && originalDocument[originalAddress] != currentValue)
        {
            result |= RawBinaryEditorChangeKind.Data;
        }

        if (IsShifted(displayAddress, originalAddress))
        {
            result |= RawBinaryEditorChangeKind.Structural;
        }

        return result;
    }

    private List<RawBinaryEditorValueChange> GetValueChanges(
        int startIndex,
        int endExclusive,
        IReadOnlyList<RawBinaryEditorValueChange> left,
        IReadOnlyList<RawBinaryEditorValueChange> right)
    {
        byte[] original = _original!;
        List<byte> working = _working!;
        var result = new List<RawBinaryEditorValueChange>();
        int prefix = 0;
        while (prefix < left.Count && left[prefix].EndExclusive < startIndex)
        {
            result.Add(left[prefix++]);
        }

        int? runStart = prefix < left.Count && left[prefix].Start < startIndex
            ? checked((int)left[prefix].Start)
            : null;
        for (int index = startIndex; index < endExclusive; index++)
        {
            RawBinaryEditorChangeKind kind = GetChangeKind(index, GetOriginalOffset(index), working[index], original);
            if ((kind & RawBinaryEditorChangeKind.Data) != 0)
            {
                runStart ??= index;
            }
            else if (runStart is int start)
            {
                result.Add(CreateChange(start, index));
                runStart = null;
            }
        }

        int suffix = 0;
        while (suffix < right.Count && right[suffix].EndExclusive <= endExclusive)
        {
            suffix++;
        }

        if (suffix < right.Count && right[suffix].Start <= endExclusive)
        {
            runStart ??= endExclusive;
            endExclusive = checked((int)right[suffix++].EndExclusive);
        }

        if (runStart is int finalStart)
        {
            result.Add(CreateChange(finalStart, endExclusive));
        }

        while (suffix < right.Count)
        {
            result.Add(right[suffix++]);
        }

        return result;

        RawBinaryEditorValueChange CreateChange(int start, int end)
        {
            return new RawBinaryEditorValueChange(start, end, original[GetOriginalOffset(start)], working[start]);
        }
    }

    private void RebuildStructuralChanges(List<int> originalOffsets, int originalLength)
    {
        _structuralSpans.Clear();
        _structuralChanges.Clear();
        int? spanStart = null;
        int previousSourceAddress = -1;
        int index = 0;
        while (index < originalOffsets.Count)
        {
            int sourceAddress = originalOffsets[index];
            int expectedSourceAddress = previousSourceAddress + 1;
            if (sourceAddress > expectedSourceAddress)
            {
                _structuralChanges.Add(new RawBinaryEditorStructuralChange(
                    RawBinaryEditorStructuralChangeKind.Delete,
                    index,
                    sourceAddress - expectedSourceAddress));
            }

            // A deletion that restores alignment belongs to the span ending at this address.
            if (IsShifted(index, sourceAddress))
            {
                spanStart ??= index;
            }
            else if (spanStart is int start)
            {
                _structuralSpans.Add((start, index, _structuralChanges.Count));
                spanStart = null;
            }

            if (sourceAddress == InsertedOriginalOffset)
            {
                int insertedAt = index;
                while (index < originalOffsets.Count && originalOffsets[index] == InsertedOriginalOffset)
                {
                    index++;
                }

                _structuralChanges.Add(new RawBinaryEditorStructuralChange(
                    RawBinaryEditorStructuralChangeKind.Insert,
                    insertedAt,
                    index - insertedAt));
                continue;
            }

            previousSourceAddress = sourceAddress;
            index++;
        }

        int trailingDeletedCount = originalLength - (previousSourceAddress + 1);
        if (trailingDeletedCount > 0)
        {
            _structuralChanges.Add(new RawBinaryEditorStructuralChange(
                RawBinaryEditorStructuralChangeKind.Delete,
                originalOffsets.Count,
                trailingDeletedCount));
        }

        if (spanStart is not null || originalLength > originalOffsets.Count)
        {
            _structuralSpans.Add((
                spanStart ?? originalOffsets.Count,
                Math.Max(originalLength, originalOffsets.Count),
                _structuralChanges.Count));
        }
    }
}
