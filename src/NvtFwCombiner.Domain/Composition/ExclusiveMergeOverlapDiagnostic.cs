// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

/// <summary>One bounded, ordered diagnostic for one kind of exclusive merge overlap in a target space.</summary>
public sealed class ExclusiveMergeOverlapDiagnostic
{
    /// <summary>Maximum number of maximal overlap ranges retained in one issue.</summary>
    public const int MaximumReportedRanges = 256;

    internal ExclusiveMergeOverlapDiagnostic(string targetSpaceId, IReadOnlyList<ExclusiveMergeOverlapRange> ranges, long totalRangeCount)
    {
        TargetSpaceId = targetSpaceId;
        Ranges = Array.AsReadOnly<ExclusiveMergeOverlapRange>([.. ranges]);
        TotalRangeCount = totalRangeCount;
    }

    /// <summary>Named address space for every reported half-open range and hex-viewer navigation.</summary>
    public string TargetSpaceId { get; }

    /// <summary>First maximal conflict ranges sorted by address, with slot ids in declaration order.</summary>
    public IReadOnlyList<ExclusiveMergeOverlapRange> Ranges { get; }

    /// <summary>Complete number of maximal conflict ranges, including omitted details.</summary>
    public long TotalRangeCount { get; }

    /// <summary>Invariant half-open addresses and ordered source slots for the retained ranges.</summary>
    internal string RangeDetails => string.Join("; ", Ranges.Select(static item =>
        FormattableString.Invariant($"[0x{item.Range.Start:X}, 0x{item.Range.EndExclusive:X}): {string.Join(", ", item.SlotIds)}")));

    /// <summary>Stable message arguments, including the retained addresses and ordered source slots.</summary>
    public IReadOnlyDictionary<string, string> MessageArguments =>
        new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["targetSpaceId"] = TargetSpaceId,
            ["totalRangeCount"] = TotalRangeCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["reportedRangeCount"] = Ranges.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["ranges"] = RangeDetails,
        });

    /// <summary>Whether details were omitted because the diagnostic reached its cap.</summary>
    public bool IsTruncated => TotalRangeCount > Ranges.Count;
}

/// <summary>A maximal half-open range with the same ordered non-empty contributor set at every address.</summary>
public sealed class ExclusiveMergeOverlapRange
{
    internal ExclusiveMergeOverlapRange(ByteRange range, IReadOnlyList<string> slotIds)
    {
        Range = range;
        SlotIds = Array.AsReadOnly<string>([.. slotIds]);
    }

    /// <summary>Half-open range in the diagnostic's named target address space.</summary>
    public ByteRange Range { get; }

    /// <summary>All conflicting slot ids, including equal-valued contributors, in declaration order.</summary>
    public IReadOnlyList<string> SlotIds { get; }
}
