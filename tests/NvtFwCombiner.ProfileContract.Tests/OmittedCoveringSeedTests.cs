// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Checks each independent fact consumed by the shared omitted-seed decision.</summary>
public sealed class OmittedCoveringSeedTests
{
    /// <summary>A complete admitted seed permits the overlay's first write.</summary>
    [Fact]
    public void CompleteSeedLowersOnlyOverlapPolicy()
    {
        CompositionOperation overlay = Overlay();

        CompositionOperation lowered = OmittedCoveringSeed.LowerFirstWrite(overlay, [], [Seed()]);

        Assert.Equal(OverlapPolicy.Reject, lowered.OverlapPolicy);
        Assert.Equal(overlay.OperationId, lowered.OperationId);
        Assert.Equal(overlay.Sequence, lowered.Sequence);
        Assert.Equal(overlay.SourceSpaceId, lowered.SourceSpaceId);
        Assert.Equal(overlay.SourceRange, lowered.SourceRange);
        Assert.Equal(overlay.TargetSpaceId, lowered.TargetSpaceId);
        Assert.Equal(overlay.TargetRange, lowered.TargetRange);
        Assert.Equal(overlay.Reason, lowered.Reason);
        Assert.Equal(overlay.Provenance, lowered.Provenance);
    }

    /// <summary>Changing exactly one admitted fact must prevent lowering independently of adapter admission.</summary>
    [Theory]
    [InlineData("copy")]
    [InlineData("reject")]
    [InlineData("earlier")]
    [InlineData("singleton")]
    [InlineData("absent")]
    [InlineData("whole-region")]
    [InlineData("equal-ranges")]
    [InlineData("authorized")]
    [InlineData("target-space")]
    [InlineData("coverage")]
    public void MissingSeedFactRetainsReplaceExisting(string fact)
    {
        OmittedCoveringSeed seed = Seed();
        seed = fact switch
        {
            "copy" => seed with { Kind = CompositionOperationKind.FillRange },
            "reject" => seed with { Overlap = OverlapPolicy.ReplaceExisting },
            "earlier" => seed with { IsEarlier = false },
            "singleton" => seed with { OmittableSingletonInput = false },
            "absent" => seed with { InactiveBecauseInputAbsent = false },
            "whole-region" => seed with { SameWholeRegion = false },
            "equal-ranges" => seed with { SourceRange = new ByteRange(0, 7) },
            "authorized" => seed with { AuthorizedWrite = false },
            "target-space" => seed with { TargetSpaceId = "other-output" },
            "coverage" => seed with { SourceRange = new ByteRange(4, 4), TargetRange = new ByteRange(4, 4) },
            _ => throw new ArgumentOutOfRangeException(nameof(fact)),
        };
        CompositionOperation overlay = Overlay();

        CompositionOperation lowered = OmittedCoveringSeed.LowerFirstWrite(overlay, [], [seed]);

        Assert.Same(overlay, lowered);
        Assert.Equal(OverlapPolicy.ReplaceExisting, lowered.OverlapPolicy);
    }

    /// <summary>A previous overlapping write blocks lowering even when a seed otherwise qualifies.</summary>
    [Fact]
    public void EarlierOverlappingWriteRetainsReplaceExisting()
    {
        CompositionOperation overlay = Overlay();
        CompositionOperation prior = CompositionOperation.CopyRange("prior", 0, "overlay-input", new ByteRange(0, 1),
            "output-image", new ByteRange(0, 1), OverlapPolicy.Reject, "Write one earlier byte.");

        CompositionOperation lowered = OmittedCoveringSeed.LowerFirstWrite(overlay, [prior], [Seed()]);

        Assert.Same(overlay, lowered);
    }

    /// <summary>Only a replacing copy is eligible for omitted-seed lowering.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IneligibleOverlayIsUnchanged(bool fill)
    {
        CompositionOperation overlay = fill
            ? CompositionOperation.FillRange("fill", 1, "output-image", new ByteRange(0, 4), 0,
                OverlapPolicy.ReplaceExisting, "Fill synthetic bytes.")
            : CompositionOperation.CopyRange("copy", 1, "overlay-input", new ByteRange(0, 4),
                "output-image", new ByteRange(0, 4), OverlapPolicy.Reject, "Copy synthetic bytes.");

        CompositionOperation lowered = OmittedCoveringSeed.LowerFirstWrite(overlay, [], [Seed()]);

        Assert.Same(overlay, lowered);
    }

    private static OmittedCoveringSeed Seed()
    {
        return new OmittedCoveringSeed(CompositionOperationKind.CopyRange, OverlapPolicy.Reject,
            true, true, true, true, "output-image", new ByteRange(0, 8), new ByteRange(0, 8), true);
    }

    private static CompositionOperation Overlay()
    {
        return CompositionOperation.CopyRange("overlay", 1, "overlay-input", new ByteRange(0, 4),
            "output-image", new ByteRange(0, 4), OverlapPolicy.ReplaceExisting, "Overlay synthetic bytes.");
    }
}
