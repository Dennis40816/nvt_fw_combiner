// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Exercises exclusive merge window, placement, conflict and atomicity contracts.</summary>
public sealed partial class ExclusiveMergeTests
{
    /// <summary>A source window cannot escape its declared address space.</summary>
    [Fact]
    public void RejectsWindowOutsideSourceSpace()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2] };

        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreatePlan([Slot("a", 1, 2, 0)], bytes));
    }

    /// <summary>Destination windows cannot escape the target address space.</summary>
    [Fact]
    public void RejectsDestinationOutsideTargetSpace()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2] };

        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            CreatePlan([Slot("a", 0, 2, 15)], bytes));
    }

    /// <summary>Equal non-empty values still conflict, but warn and produce the common value.</summary>
    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)7)]
    public void EqualValuesOverlap(byte value)
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [value], ["b"] = [value] };

        CompositionExecutionResult result = Run([Slot("a", 0, 1, 4), Slot("b", 0, 1, 4)], bytes);
        CompositionIssue issue = Assert.Single(result.Issues);
        ExclusiveMergeOverlapDiagnostic overlap = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(issue.ExclusiveMergeOverlap);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeEqualValues, issue.Code);
        Assert.Equal("output", overlap.TargetSpaceId);
        Assert.Equal(new ByteRange(4, 1), Assert.Single(overlap.Ranges).Range);
        Assert.Equal(["a", "b"], overlap.Ranges[0].SlotIds);
        Assert.Equal(Enumerable.Repeat((byte)0, 4).Append(value).Concat(Enumerable.Repeat((byte)0, 11)),
            result.OutputBytes.ToArray());
    }

    /// <summary>Every conflicting contributor is named in declaration order.</summary>
    [Fact]
    public void ThreeSlotsHaveCompleteContributorSets()
    {
        Dictionary<string, byte[]> bytes = new()
        {
            ["z"] = [1, 1, 0xFF],
            ["a"] = [2, 2, 2],
            ["m"] = [0xFF, 3, 3],
        };

        ExclusiveMergeOverlapDiagnostic failure = Failure(Run(
            [Slot("z", 0, 3, 0), Slot("a", 0, 3, 0), Slot("m", 0, 3, 0)], bytes));

        Assert.Equal<ByteRange>([new(0, 1), new(1, 1), new(2, 1)], failure.Ranges.Select(static item => item.Range));
        Assert.Equal(["z", "a"], failure.Ranges[0].SlotIds);
        Assert.Equal(["z", "a", "m"], failure.Ranges[1].SlotIds);
        Assert.Equal(["a", "m"], failure.Ranges[2].SlotIds);
        Assert.Equal(3, failure.TotalRangeCount);
    }

    /// <summary>Adjacent addresses with identical contributor sets form one maximal interval.</summary>
    [Fact]
    public void AdjacentEqualSlotSetsMergeDespiteDifferentValues()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2, 3], ["b"] = [9, 8, 7] };

        ExclusiveMergeOverlapDiagnostic failure = Failure(Run([Slot("a", 0, 3, 2), Slot("b", 0, 3, 2)], bytes));

        Assert.Equal(new ByteRange(2, 3), Assert.Single(failure.Ranges).Range);
        Assert.Equal(1, failure.TotalRangeCount);
    }

    /// <summary>Adjacent conflicts with equally many but different contributors remain separate.</summary>
    [Fact]
    public void AdjacentDifferentSlotSetsStaySeparate()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 0xFF], ["b"] = [2, 2], ["c"] = [0xFF, 3] };

        ExclusiveMergeOverlapDiagnostic failure = Failure(Run(
            [Slot("a", 0, 2, 0), Slot("b", 0, 2, 0), Slot("c", 0, 2, 0)], bytes));

        Assert.Equal<ByteRange>([new(0, 1), new(1, 1)], failure.Ranges.Select(static item => item.Range));
        Assert.Equal(["a", "b"], failure.Ranges[0].SlotIds);
        Assert.Equal(["b", "c"], failure.Ranges[1].SlotIds);
    }

    /// <summary>An empty slot contributes nothing while another slot can contribute content.</summary>
    [Fact]
    public void EmptySlotDoesNotConflictOrOverwrite()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [0xFF, 0xFF], ["b"] = [0x12, 0x34] };

        CompositionExecutionResult result = Run([Slot("a", 0, 2, 0), Slot("b", 0, 2, 0)], bytes);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([0x12, 0x34, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], result.OutputBytes.ToArray());
    }

    /// <summary>All-empty slots preserve either declared route fill.</summary>
    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)0xFF)]
    public void AllEmptySlotsPreserveFill(byte fill)
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [0xFF, 0xFF], ["b"] = [0xFF, 0xFF] };

        CompositionExecutionResult result = Run([Slot("a", 0, 2, 0), Slot("b", 0, 2, 0)], bytes, fill: fill);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(Enumerable.Repeat(fill, 16), result.OutputBytes.ToArray());
        Assert.Empty(Assert.Single(result.Mutations).ChangedRanges);
    }

    /// <summary>TPA and TPB are placed before comparison and bytes outside windows are ignored.</summary>
    [Fact]
    public void PlacesTpbBeforeComparisonAndClipsSourceWindows()
    {
        Dictionary<string, byte[]> bytes = new()
        {
            ["tpa"] = [9, 9, 1, 2, 9],
            ["tpb"] = [9, 9, 3, 4, 9],
        };

        CompositionExecutionResult result = Run([Slot("tpa", 2, 2, 0), Slot("tpb", 2, 2, 8)], bytes);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([1, 2, 0, 0, 0, 0, 0, 0, 3, 4, 0, 0, 0, 0, 0, 0], result.OutputBytes.ToArray());
    }

    /// <summary>The first and last declared source bytes are included, with both neighbors excluded.</summary>
    [Fact]
    public void ReadsBothWindowBoundariesOnly()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [0x10, 0x20, 0xFF, 0x30, 0x40] };

        CompositionExecutionResult result = Run([Slot("a", 1, 3, 4)], bytes, fill: 0x55);

        Assert.Equal<byte>([0x55, 0x55, 0x55, 0x55, 0x20, 0x55, 0x30, 0x55,
            0x55, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55], result.OutputBytes.ToArray());
    }

    /// <summary>A later conflict cannot commit an earlier valid byte or alter bytes outside the union.</summary>
    [Fact]
    public void FailureLeavesTargetUnchanged()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 1], ["b"] = [0xFF, 2] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 2, 3), Slot("b", 0, 2, 3)], bytes);
        byte[] target = [.. Enumerable.Repeat((byte)0x55, 16)];
        byte[] before = [.. target];

        CompositionIssue? issue = CompositionEngine.ApplyExclusiveMerge(plan.OrderedOperations[0], bytes,
            new Dictionary<string, byte[]> { ["output"] = target }, CancellationToken.None);

        Assert.NotNull(issue);
        Assert.Equal(before, target);
    }

    /// <summary>The step itself honors cancellation before it can modify a target.</summary>
    [Fact]
    public void CancellationLeavesTargetUnchanged()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 1, 0)], bytes);
        byte[] target = new byte[16];
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = Assert.Throws<OperationCanceledException>(() => CompositionEngine.ApplyExclusiveMerge(
            plan.OrderedOperations[0], bytes, new Dictionary<string, byte[]> { ["output"] = target }, cancellation.Token));

        Assert.Equal(new byte[16], target);
    }

    /// <summary>The engine passes cancellation through its public asynchronous execution boundary.</summary>
    [Fact]
    public async Task EngineHonorsCancellation()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 1, 0)], bytes);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            _ = await CompositionEngine.ExecuteAsync(plan, new CompositionExecutionInput(bytes), null, cancellation.Token);
        });
    }

    /// <summary>The retained list is capped while the complete maximal-range count is still calculated.</summary>
    [Fact]
    public void CapsRangesWithoutLosingTotalCount()
    {
        int count = ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges + 9;
        Dictionary<string, byte[]> bytes = new()
        {
            ["a"] = [.. Enumerable.Repeat((byte)1, count)],
            ["b"] = [.. Enumerable.Range(0, count).Select(static index => (byte)(index % 2 == 0 ? 2 : 0xFF))],
            ["c"] = [.. Enumerable.Range(0, count).Select(static index => (byte)(index % 2 == 0 ? 0xFF : 3))],
        };

        ExclusiveMergeOverlapDiagnostic failure = Failure(Run(
            [Slot("a", 0, count, 0), Slot("b", 0, count, 0), Slot("c", 0, count, 0)], bytes, count));

        Assert.Equal(count, failure.TotalRangeCount);
        Assert.Equal(ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges, failure.Ranges.Count);
        Assert.Equal(new ByteRange(0, 1), failure.Ranges[0].Range);
        Assert.Equal(new ByteRange(ExclusiveMergeOverlapDiagnostic.MaximumReportedRanges - 1, 1), failure.Ranges[^1].Range);
        Assert.True(failure.IsTruncated);
    }

    private static ExclusiveMergeSlot Slot(string id, long sourceStart, long length, long destinationStart)
    {
        return new ExclusiveMergeSlot(id, id, new ByteRange(sourceStart, length), new ByteRange(destinationStart, length));
    }

    private static CompositionPlan CreatePlan(
        IEnumerable<ExclusiveMergeSlot> slots, IReadOnlyDictionary<string, byte[]> bytes, int capacity = 16, byte fill = 0)
    {
        CompositionOperation operation = CompositionOperation.ExclusiveMerge(
            "merge", 1, "output", slots, OverlapPolicy.Reject, "Declared exclusive merge");
        return new CompositionPlan(ImageInitialization.Blank("output", capacity, fill),
            [new AddressSpace("output", capacity, AddressSpaceMutability.Mutable),
                .. bytes.Select(static pair => new AddressSpace(pair.Key, pair.Value.Length, AddressSpaceMutability.Immutable))],
            [operation]);
    }

    private static CompositionExecutionResult Run(
        IEnumerable<ExclusiveMergeSlot> slots, Dictionary<string, byte[]> bytes, int capacity = 16, byte fill = 0)
    {
        return CompositionEngine.Execute(CreatePlan(slots, bytes, capacity, fill), new CompositionExecutionInput(bytes));
    }

    private static ExclusiveMergeOverlapDiagnostic Failure(CompositionExecutionResult result)
    {
        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        return Assert.IsType<ExclusiveMergeOverlapDiagnostic>(Assert.Single(result.Issues).ExclusiveMergeOverlap);
    }
}
