// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Exercises warning conflicts through the same atomic exclusive merge contract.</summary>
public sealed partial class ExclusiveMergeTests
{
    /// <summary>Three equal writers warn in declaration order, including zero-valued data.</summary>
    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)7)]
    public void ThreeEqualWritersWarnInDeclarationOrder(byte value)
    {
        Dictionary<string, byte[]> bytes = new() { ["z"] = [value], ["a"] = [value], ["m"] = [value] };

        CompositionExecutionResult result = Run([Slot("z", 0, 1, 15), Slot("a", 0, 1, 15), Slot("m", 0, 1, 15)], bytes);
        CompositionIssue issue = Assert.Single(result.Issues);
        ExclusiveMergeOverlapDiagnostic overlap = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(issue.ExclusiveMergeOverlap);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeEqualValues, issue.Code);
        Assert.Equal("output", overlap.TargetSpaceId);
        Assert.Equal(new ByteRange(15, 1), Assert.Single(overlap.Ranges).Range);
        Assert.Equal(["z", "a", "m"], overlap.Ranges[0].SlotIds);
        Assert.Equal(Enumerable.Repeat((byte)0, 15).Append(value), result.OutputBytes.ToArray());
    }

    /// <summary>Equal overlaps merge across adjacent byte values when the contributor set is unchanged.</summary>
    [Fact]
    public void EqualOverlapsMergeAcrossValuesWithSameSlots()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2, 0], ["b"] = [1, 2, 0] };

        CompositionExecutionResult result = Run([Slot("a", 0, 3, 2), Slot("b", 0, 3, 2)], bytes);
        ExclusiveMergeOverlapDiagnostic overlap = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(Assert.Single(result.Issues).ExclusiveMergeOverlap);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(new ByteRange(2, 3), Assert.Single(overlap.Ranges).Range);
        Assert.Equal(1, overlap.TotalRangeCount);
        Assert.Equal<byte>([0, 0, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], result.OutputBytes.ToArray());
    }

    /// <summary>Adjacent warnings with different contributor sets retain all ordered slot identities.</summary>
    [Fact]
    public void EqualOverlapsKeepDifferentContributorSetsSeparate()
    {
        Dictionary<string, byte[]> bytes = new() { ["z"] = [1, 2, 0xFF], ["a"] = [1, 2, 3], ["m"] = [0xFF, 2, 3] };

        CompositionExecutionResult result = Run([Slot("z", 0, 3, 0), Slot("a", 0, 3, 0), Slot("m", 0, 3, 0)], bytes);
        ExclusiveMergeOverlapDiagnostic overlap = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(Assert.Single(result.Issues).ExclusiveMergeOverlap);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<ByteRange>([new(0, 1), new(1, 1), new(2, 1)], overlap.Ranges.Select(static item => item.Range));
        Assert.Equal(["z", "a"], overlap.Ranges[0].SlotIds);
        Assert.Equal(["z", "a", "m"], overlap.Ranges[1].SlotIds);
        Assert.Equal(["a", "m"], overlap.Ranges[2].SlotIds);
    }

    /// <summary>Two equal writers cannot hide a third writer with a different value.</summary>
    [Fact]
    public void TwoEqualAndOneDifferentWriterStillFail()
    {
        Dictionary<string, byte[]> bytes = new() { ["z"] = [7], ["a"] = [7], ["m"] = [9] };

        ExclusiveMergeOverlapDiagnostic overlap = Failure(Run([Slot("z", 0, 1, 0), Slot("a", 0, 1, 0), Slot("m", 0, 1, 0)], bytes));

        Assert.Equal(new ByteRange(0, 1), Assert.Single(overlap.Ranges).Range);
        Assert.Equal(["z", "a", "m"], overlap.Ranges[0].SlotIds);
    }

    /// <summary>Equal ranges surrounding an error neither appear in the failure nor commit their bytes.</summary>
    [Fact]
    public void MixedKindsReportOnlyDifferentValuesWithoutCommitting()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2, 3, 4, 5, 6], ["b"] = [1, 2, 9, 8, 5, 6] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 6, 0), Slot("b", 0, 6, 0)], bytes);
        byte[] target = [.. Enumerable.Repeat((byte)0x55, 16)];
        byte[] before = [.. target];

        CompositionIssue issue = Assert.IsType<CompositionIssue>(CompositionEngine.ApplyExclusiveMerge(
            plan.OrderedOperations[0], bytes, new Dictionary<string, byte[]> { ["output"] = target }, CancellationToken.None));
        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(bytes));

        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, issue.Code);
        Assert.Equal(new ByteRange(2, 2), Assert.Single(Failure(result).Ranges).Range);
        Assert.Equal(1, Failure(result).TotalRangeCount);
        _ = Assert.Single(result.Issues);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Equal(before, target);
    }

    /// <summary>Equal-valued addresses split otherwise identical adjacent different-value contributor sets.</summary>
    [Fact]
    public void AdjacentConflictKindsNeverMerge()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2, 3, 4, 5], ["b"] = [9, 2, 8, 4, 7] };

        ExclusiveMergeOverlapDiagnostic overlap = Failure(Run([Slot("a", 0, 5, 0), Slot("b", 0, 5, 0)], bytes));

        Assert.Equal<ByteRange>([new(0, 1), new(2, 1), new(4, 1)], overlap.Ranges.Select(static item => item.Range));
        Assert.Equal(3, overlap.TotalRangeCount);
        Assert.All(overlap.Ranges, static item => Assert.Equal(["a", "b"], item.SlotIds));
    }

    /// <summary>Warning details have the failure cap while the complete maximal-range count survives.</summary>
    [Fact]
    public void CapsWarningRangesWithoutLosingTotalCountOrOutput()
    {
        int count = ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges + 9;
        Dictionary<string, byte[]> bytes = new()
        {
            ["a"] = [.. Enumerable.Repeat((byte)1, count)],
            ["b"] = [.. Enumerable.Range(0, count).Select(static index => (byte)(index % 2 == 0 ? 1 : 0xFF))],
            ["c"] = [.. Enumerable.Range(0, count).Select(static index => (byte)(index % 2 == 0 ? 0xFF : 1))],
        };

        CompositionExecutionResult result = Run([Slot("a", 0, count, 0), Slot("b", 0, count, 0), Slot("c", 0, count, 0)], bytes, count);
        ExclusiveMergeOverlapDiagnostic overlap = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(Assert.Single(result.Issues).ExclusiveMergeOverlap);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(count, overlap.TotalRangeCount);
        Assert.Equal(ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges, overlap.Ranges.Count);
        Assert.Equal(new ByteRange(0, 1), overlap.Ranges[0].Range);
        Assert.Equal(new ByteRange(ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges - 1, 1), overlap.Ranges[^1].Range);
        Assert.True(overlap.IsTruncated);
        Assert.Equal(Enumerable.Repeat((byte)1, count), result.OutputBytes.ToArray());
    }

    /// <summary>Interleaved warnings neither consume the error cap nor inflate its complete range count.</summary>
    [Fact]
    public void MixedKindsApplyCapAndTotalOnlyToDifferentValueRanges()
    {
        int count = ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges + 9;
        int length = count * 2;
        Dictionary<string, byte[]> bytes = new()
        {
            ["a"] = [.. Enumerable.Repeat((byte)1, length)],
            ["b"] = [.. Enumerable.Range(0, length).Select(static index => (byte)(index % 2 == 0 ? 2 : 1))],
        };

        ExclusiveMergeOverlapDiagnostic overlap = Failure(Run([Slot("a", 0, length, 0), Slot("b", 0, length, 0)], bytes, length));

        Assert.Equal(count, overlap.TotalRangeCount);
        Assert.Equal(ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges, overlap.Ranges.Count);
        Assert.Equal(new ByteRange(0, 1), overlap.Ranges[0].Range);
        Assert.Equal(new ByteRange(2 * (ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges - 1), 1), overlap.Ranges[^1].Range);
        Assert.True(overlap.IsTruncated);
    }

    /// <summary>Cancellation prevents committing even when all overlapping contributions agree.</summary>
    [Fact]
    public void CancellationBeforeEqualOverlapLeavesTargetUnchanged()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [0], ["b"] = [0] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 1, 0), Slot("b", 0, 1, 0)], bytes);
        byte[] target = [.. Enumerable.Repeat((byte)0x55, 16)];
        byte[] before = [.. target];
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = Assert.Throws<OperationCanceledException>(() => CompositionEngine.ApplyExclusiveMerge(
            plan.OrderedOperations[0], bytes, new Dictionary<string, byte[]> { ["output"] = target }, cancellation.Token));

        Assert.Equal(before, target);
    }
}
