// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class ExclusiveMergeTests
{
    /// <summary>Declared write authority is the normalized union, never gaps in the envelope.</summary>
    [Fact]
    public void DeclaredWritesAndMutationTraceRetainExactAuthority()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1, 2], ["b"] = [0xFF, 3], ["c"] = [4] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 2, 2), Slot("b", 0, 2, 3), Slot("c", 0, 1, 8)], bytes);
        CompositionOperation merge = plan.OrderedOperations[0];
        CompositionOperation gap = CompositionOperation.FillRange("gap", 0, "output",
            new ByteRange(5, 3), 0x77, OverlapPolicy.Reject, "Gap belongs to another operation");
        CompositionPlan withGap = new(plan.Initializations, plan.OutputSpaceId, plan.AddressSpaces, [gap, merge]);

        CompositionExecutionResult result = CompositionEngine.Execute(withGap, new CompositionExecutionInput(bytes));

        Assert.Equal<ByteRange>([new(2, 3), new(8, 1)], merge.DeclaredWriteRanges);
        Assert.Equal(new ByteRange(2, 7), merge.TargetRange);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([0, 0, 1, 2, 3, 0x77, 0x77, 0x77, 4, 0, 0, 0, 0, 0, 0, 0], result.OutputBytes.ToArray());
        MutationRecord mutation = result.Mutations[^1];
        Assert.Equal(CompositionOperationKind.ExclusiveMerge, mutation.OperationKind);
        Assert.Equal("output", mutation.TargetSpaceId);
        Assert.Equal<ByteRange>([new(2, 3), new(8, 1)], mutation.ChangedRanges);
        Assert.Same(OperationProvenance.BuiltInProfile, merge.Provenance);
    }

    /// <summary>Ordinary plan overlap policy still rejects intersection with another operation.</summary>
    [Fact]
    public void DoesNotLoosenPlanOverlapPolicy()
    {
        Dictionary<string, byte[]> bytes = new() { ["a"] = [1] };
        CompositionPlan plan = CreatePlan([Slot("a", 0, 1, 2)], bytes);
        CompositionOperation prior = CompositionOperation.FillRange("prior", 0, "output",
            new ByteRange(2, 1), 0, OverlapPolicy.Reject, "Earlier write");

        _ = Assert.Throws<ArgumentException>(() =>
            new CompositionPlan(plan.Initializations, "output", plan.AddressSpaces, [prior, plan.OrderedOperations[0]]));
    }

    /// <summary>Slots participate in the existing same-sequence mutable read/write guard.</summary>
    [Fact]
    public void RejectsSameSequenceMutableSourceDependency()
    {
        CompositionOperation prior = CompositionOperation.FillRange("prior", 1, "work",
            new ByteRange(0, 1), 1, OverlapPolicy.Reject, "Earlier mutable write");
        CompositionOperation merge = CompositionOperation.ExclusiveMerge("merge", 1, "output",
            [new ExclusiveMergeSlot("slot", "work", new ByteRange(0, 1), new ByteRange(2, 1))],
            OverlapPolicy.Reject, "Mutable slot");

        _ = Assert.Throws<ArgumentException>(() => new CompositionPlan(
            [ImageInitialization.Blank("output", 16, 0), ImageInitialization.Blank("work", 16, 0xFF)], "output",
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable), new AddressSpace("work", 16, AddressSpaceMutability.Mutable)],
            [prior, merge]));
    }

    /// <summary>Separate sequences can read engine-owned mutable source windows.</summary>
    [Fact]
    public void ReadsMutableSourceAtItsDeclaredWindow()
    {
        CompositionOperation prior = CompositionOperation.PatchScalar("prior", 0, "work", new ByteRange(3, 2),
            [0x11, 0x22], OverlapPolicy.Reject, "Prepare mutable source");
        CompositionOperation merge = CompositionOperation.ExclusiveMerge("merge", 1, "output",
            [new ExclusiveMergeSlot("slot", "work", new ByteRange(3, 2), new ByteRange(8, 2))],
            OverlapPolicy.Reject, "Mutable slot");
        CompositionPlan plan = new(
            [ImageInitialization.Blank("output", 16, 0), ImageInitialization.Blank("work", 16, 0xFF)], "output",
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable), new AddressSpace("work", 16, AddressSpaceMutability.Mutable)],
            [prior, merge]);

        CompositionExecutionResult result = CompositionEngine.Execute(plan, new CompositionExecutionInput(new Dictionary<string, byte[]>()));

        Assert.Equal<byte>([0, 0, 0, 0, 0, 0, 0, 0, 0x11, 0x22, 0, 0, 0, 0, 0, 0], result.OutputBytes.ToArray());
    }

    /// <summary>A descriptive envelope gap does not create a same-sequence mutable dependency.</summary>
    [Fact]
    public void UnionGapsDoNotCreateMutableDependencies()
    {
        CompositionOperation merge = CompositionOperation.ExclusiveMerge("merge", 1, "work",
            [new ExclusiveMergeSlot("first", "a", new ByteRange(0, 1), new ByteRange(0, 1)),
                new ExclusiveMergeSlot("last", "a", new ByteRange(1, 1), new ByteRange(4, 1))],
            OverlapPolicy.Reject, "Disjoint authority");
        CompositionOperation copy = CompositionOperation.CopyRange("copy", 1, "work", new ByteRange(2, 1),
            "output", new ByteRange(8, 1), OverlapPolicy.Reject, "Read only the gap");
        CompositionPlan plan = new(
            [ImageInitialization.Blank("output", 16, 0), ImageInitialization.Blank("work", 16, 0x55)], "output",
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable),
                new AddressSpace("work", 16, AddressSpaceMutability.Mutable), new AddressSpace("a", 2, AddressSpaceMutability.Immutable)],
            [copy, merge]);

        CompositionExecutionResult result = CompositionEngine.Execute(plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["a"] = [1, 2] }));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([0, 0, 0, 0, 0, 0, 0, 0, 0x55, 0, 0, 0, 0, 0, 0, 0], result.OutputBytes.ToArray());
    }

    /// <summary>Unknown overlap policies cannot bypass the existing plan guard.</summary>
    [Fact]
    public void RejectsUnknownOverlapPolicy()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => CompositionOperation.ExclusiveMerge(
            "merge", 0, "output", [Slot("a", 0, 1, 0)], (OverlapPolicy)999, "Unknown policy"));
    }

    /// <summary>An unsupported source mutability cannot reach an unresolved runtime buffer lookup.</summary>
    [Fact]
    public void RejectsUnknownSourceMutability()
    {
        CompositionOperation merge = CompositionOperation.ExclusiveMerge("merge", 0, "output",
            [Slot("a", 0, 1, 0)], OverlapPolicy.Reject, "Unknown source");
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompositionPlan(
            ImageInitialization.Blank("output", 16, 0),
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable),
                new AddressSpace("a", 16, (AddressSpaceMutability)999)], [merge]));
    }

    /// <summary>Duplicate ids cannot produce ambiguous conflict provenance.</summary>
    [Fact]
    public void RejectsDuplicateSlotIds()
    {
        _ = Assert.Throws<ArgumentException>(() => CompositionOperation.ExclusiveMerge("merge", 0, "output",
            [Slot("a", 0, 1, 0), Slot("a", 1, 1, 1)], OverlapPolicy.Reject, "Duplicate"));
    }

    /// <summary>An empty declaration cannot manufacture a no-op merge step.</summary>
    [Fact]
    public void RejectsEmptySlotList()
    {
        _ = Assert.Throws<ArgumentException>(() => CompositionOperation.ExclusiveMerge(
            "merge", 0, "output", [], OverlapPolicy.Reject, "Empty"));
    }

    /// <summary>Placement must preserve the exact source-window length.</summary>
    [Fact]
    public void RejectsUnequalWindowLengths()
    {
        _ = Assert.Throws<ArgumentException>(() =>
            new ExclusiveMergeSlot("slot", "source", new ByteRange(0, 2), new ByteRange(0, 1)));
    }
}
