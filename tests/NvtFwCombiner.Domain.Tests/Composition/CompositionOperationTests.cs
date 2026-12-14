using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Checks range construction and the exact write authority of immutable operations.</summary>
public sealed class CompositionOperationTests
{
    /// <summary>Both transfer primitives reject a different destination length at construction.</summary>
    [Fact]
    public void CopyAndReplaceRequireEqualLengths()
    {
        ByteRange source = new(1, 2);
        ByteRange target = new(3, 1);

        _ = Assert.Throws<ArgumentException>("targetRange", () => CompositionOperation.CopyRange(
            "copy", 1, "input", source, "output", target, OverlapPolicy.Reject, "copy"));
        _ = Assert.Throws<ArgumentException>("targetRange", () => CompositionOperation.ReplaceRange(
            "replace", 1, "input", source, "output", target, OverlapPolicy.Reject, "replace"));
    }

    /// <summary>Renaming an operation keeps the original slot snapshot, including gaps in its destination union.</summary>
    [Fact]
    public void ExclusiveMergeRetainsDisjointWritesAfterRenaming()
    {
        ExclusiveMergeSlot[] slots =
        [
            new("last", "input", new ByteRange(0, 2), new ByteRange(6, 2)),
            new("first", "input", new ByteRange(2, 2), new ByteRange(0, 2)),
            new("adjacent", "input", new ByteRange(4, 1), new ByteRange(2, 1)),
        ];
        CompositionOperation merge = CompositionOperation.ExclusiveMerge("merge", 1, "output", slots,
            OverlapPolicy.Reject, "merge selected slots");
        slots[0] = slots[1];
        CompositionPlan plan = new(ImageInitialization.Blank("output", 8, 0xFF),
            [new AddressSpace("input", 5, AddressSpaceMutability.Immutable), new AddressSpace("output", 8, AddressSpaceMutability.Mutable)],
            [merge]);

        CompositionOperation renamed = Assert.Single(plan.WithOperationIds(static _ => "published").OrderedOperations);

        Assert.Equal("published", renamed.OperationId);
        Assert.Equal(["last", "first", "adjacent"], renamed.ExclusiveMergeSlots.Select(static slot => slot.SlotId));
        Assert.Equal(new ByteRange(0, 8), renamed.TargetRange);
        Assert.Equal<ByteRange>([new(0, 3), new(6, 2)], merge.DeclaredWriteRanges);
        Assert.Equal(merge.DeclaredWriteRanges, renamed.DeclaredWriteRanges);
    }
}
