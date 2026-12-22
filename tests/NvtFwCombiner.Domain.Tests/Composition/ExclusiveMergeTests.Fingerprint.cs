// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class ExclusiveMergeTests
{
    /// <summary>Each independently variable slot or step fact changes the executable fingerprint.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void FingerprintCoversEveryExclusiveMergeFact(int changedFact)
    {
        string baseline = CompiledComposition.FingerprintRulePlan(FingerprintPlan(0));

        string changed = CompiledComposition.FingerprintRulePlan(FingerprintPlan(changedFact));

        Assert.NotEqual(baseline, changed);
    }

    /// <summary>Constructing the same declaration again preserves its deterministic identity.</summary>
    [Fact]
    public void IdenticalExclusiveMergeFactsHaveIdenticalFingerprints()
    {
        Assert.Equal(CompiledComposition.FingerprintRulePlan(FingerprintPlan(0)),
            CompiledComposition.FingerprintRulePlan(FingerprintPlan(0)));
    }

    /// <summary>A pinned independent wire hash detects omitted fields even when other facts imply their values.</summary>
    [Fact]
    public void ExclusiveMergePinsEverySerializedSlotField()
    {
        Assert.Equal("9a3a84f82c6e0e96b713ec5d5b0a4c511c4e9bcd81534fe1136a7b462b60494f", CompiledComposition.FingerprintRulePlan(FingerprintPlan(0)));
    }

    private static CompositionPlan FingerprintPlan(int fact)
    {
        string target = fact == 8 ? "other" : "output";
        long length = fact == 4 ? 3 : 2;
        ExclusiveMergeSlot first = new(fact == 1 ? "renamed" : "first", fact == 2 ? "b" : "a",
            new ByteRange(fact == 3 ? 3 : 2, length), new ByteRange(fact == 5 ? 5 : 4, length));
        ExclusiveMergeSlot second = new("second", "b", new ByteRange(0, 1), new ByteRange(10, 1));
        List<ExclusiveMergeSlot> slots = fact == 6 ? [second, first] : [first, second];
        // Fixed boundary slots keep the envelope unchanged when an interior placement changes.
        slots.Add(new ExclusiveMergeSlot("start", "a", new ByteRange(0, 1), new ByteRange(0, 1)));
        slots.Add(new ExclusiveMergeSlot("end", "b", new ByteRange(1, 1), new ByteRange(15, 1)));
        if (fact == 7)
        {
            slots.Add(new ExclusiveMergeSlot("third", "a", new ByteRange(0, 1), new ByteRange(14, 1)));
        }
        CompositionOperation operation = CompositionOperation.ExclusiveMerge("merge", 0, target, slots,
            fact == 9 ? OverlapPolicy.ReplaceExisting : OverlapPolicy.Reject, "Fingerprint declaration");
        return new CompositionPlan(ImageInitialization.Blank(target, 16, fact == 10 ? (byte)0xFF : (byte)0),
            [new AddressSpace(target, 16, AddressSpaceMutability.Mutable),
                new AddressSpace("a", 16, AddressSpaceMutability.Immutable), new AddressSpace("b", 16, AddressSpaceMutability.Immutable)],
            [operation]);
    }
}
