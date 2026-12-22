// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>Exclusive merge memory declarations preserve all placed source windows without choosing byte ownership.</summary>
[Collection(nameof(MemoryLayoutProjectorSerialGroup))]
public sealed class ExclusiveMergeMemoryProjectionTests
{
    /// <summary>Overlapping destinations keep both declared sources and their different source offsets.</summary>
    [Fact]
    public void ProjectsEachPlacedSlotWithItsDeclaredSourceWindow()
    {
        CompositionOperation operation = CompositionOperation.ExclusiveMerge("merge", 1, "output-image",
            [new ExclusiveMergeSlot("dp-input", "dp-input", new ByteRange(1, 2), new ByteRange(2, 2)),
                new ExclusiveMergeSlot("tp-input", "tp-input", new ByteRange(5, 2), new ByteRange(3, 2))],
            OverlapPolicy.Reject, "Declared placed slots");
        CompositionPlan plan = Plan(operation);
        MemoryLayoutProjectorTestSupport.ProjectionFixture fixture =
            MemoryLayoutProjectorTestSupport.CreateFixture(CompositionKind.Merge, plan);
        (string? Slot, string? Space, ByteRange? Source, ByteRange Target)[] expected =
        [
            ("dp-input", "dp-input", new ByteRange(1, 2), new ByteRange(2, 2)),
            ("tp-input", "tp-input", new ByteRange(5, 2), new ByteRange(3, 2)),
        ];

        MemoryLayoutFactSet<MemoryLayoutOutputWrite> result = MemoryLayoutOutputWriteProjection.Create(
            fixture.Composition, "flash", new Dictionary<string, string>(), []);

        Assert.Equal(MemoryLayoutFactStatus.KnownWithValues, result.Status);
        Assert.Equal(expected, result.Values.Select(static write =>
            (write.SourceSlotId, write.SourceSpaceId, write.SourceRange, write.OutputRange.Range)));
        Assert.All(result.Values, static write => Assert.Equal("flash", write.OutputRange.AddressSpaceId));
    }

    /// <summary>Mutable staging bytes cannot be represented as immutable input provenance.</summary>
    [Fact]
    public void RefusesUnresolvedMutableSlotProvenance()
    {
        CompositionOperation operation = CompositionOperation.ExclusiveMerge("merge", 1, "output-image",
            [new ExclusiveMergeSlot("work-slot", "work", new ByteRange(0, 2), new ByteRange(2, 2))],
            OverlapPolicy.Reject, "Mutable source");
        CompositionPlan basePlan = Plan(CompositionOperation.FillRange("empty", 0, "output-image",
            new ByteRange(0, 1), 0, OverlapPolicy.Reject, "Base declaration"));
        CompositionPlan plan = new(
            [.. basePlan.Initializations, ImageInitialization.Blank("work", 16, 0xFF)], "output-image",
            [.. basePlan.AddressSpaces, new AddressSpace("work", 16, AddressSpaceMutability.Mutable)], [operation]);
        MemoryLayoutProjectorTestSupport.ProjectionFixture fixture =
            MemoryLayoutProjectorTestSupport.CreateFixture(CompositionKind.Merge, plan);

        MemoryLayoutFactSet<MemoryLayoutOutputWrite> result = MemoryLayoutOutputWriteProjection.Create(
            fixture.Composition, "flash", new Dictionary<string, string>(), []);

        Assert.Equal(MemoryLayoutFactStatus.Unavailable, result.Status);
        Assert.Equal(MemoryLayoutFactUnavailableReason.OutputLocationNotResolved, result.UnavailableReason);
    }

    /// <summary>Aliased source coordinates cannot publish duplicate viewer keys with different slot identities.</summary>
    [Fact]
    public void RefusesAmbiguousAliasedSourceCoordinates()
    {
        CompositionOperation operation = CompositionOperation.ExclusiveMerge("merge", 1, "output-image",
            [new ExclusiveMergeSlot("first", "dp-input", new ByteRange(1, 2), new ByteRange(2, 2)),
                new ExclusiveMergeSlot("second", "dp-input", new ByteRange(1, 2), new ByteRange(2, 2))],
            OverlapPolicy.Reject, "Aliased slots");
        MemoryLayoutProjectorTestSupport.ProjectionFixture fixture =
            MemoryLayoutProjectorTestSupport.CreateFixture(CompositionKind.Merge, Plan(operation));

        MemoryLayoutFactSet<MemoryLayoutOutputWrite> result = MemoryLayoutOutputWriteProjection.Create(
            fixture.Composition, "flash", new Dictionary<string, string>(), []);

        Assert.Equal(MemoryLayoutFactStatus.Unavailable, result.Status);
        Assert.Equal(MemoryLayoutFactUnavailableReason.OutputLocationNotResolved, result.UnavailableReason);
    }

    private static CompositionPlan Plan(CompositionOperation operation)
    {
        return new CompositionPlan(ImageInitialization.Blank("output-image", 16, 0),
            [new AddressSpace("dp-input", 16, AddressSpaceMutability.Immutable),
                new AddressSpace("tp-input", 16, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", 16, AddressSpaceMutability.Mutable)], [operation]);
    }
}
