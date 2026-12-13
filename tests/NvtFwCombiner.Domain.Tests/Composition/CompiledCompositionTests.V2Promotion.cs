using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class CompiledCompositionTests
{
    private static readonly CompiledProfilePromotionBlocker Golden = new(
        "golden", CompiledProfilePromotionBlockerKind.Golden, "Golden evidence pending.", []);
    private static readonly CompiledProfilePromotionBlocker OwnerReview = new(
        "review", CompiledProfilePromotionBlockerKind.HumanReview, "Owner review pending.", []);

    /// <summary>Only an executable Standard Merge candidate can open with both certification blockers.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, CompiledProfilePromotionStage.ExecutableCandidate, true)]
    [InlineData(ExperienceIds.StandardMerge, CompiledProfilePromotionStage.Compilable, false)]
    [InlineData(ExperienceIds.GeneralMerge, CompiledProfilePromotionStage.ExecutableCandidate, false)]
    public void StandardMergeCandidateRequiresMatchingExperienceAndStage(
        string experience, CompiledProfilePromotionStage stage, bool expected)
    {
        CompiledComposition composition = CreateV2(experienceId: experience, promotion: new(stage, [Golden, OwnerReview]),
            outputNaming: NormalFlashCodeOutput());

        Assert.Equal(expected, composition.IsV2StandardMergeOpenCandidate);
    }

    /// <summary>Map review is optional, but cannot replace either required blocker or admit processor debt.</summary>
    [Fact]
    public void StandardMergeCandidateRequiresBothReviewsAndAllowsMapReview()
    {
        CompiledProfilePromotionBlocker map = new("map", CompiledProfilePromotionBlockerKind.Map,
            "Map review pending.", []);
        CompiledProfilePromotionBlocker processor = new("processor", CompiledProfilePromotionBlockerKind.Processor,
            "Processor review pending.", []);
        const CompiledProfilePromotionStage stage = CompiledProfilePromotionStage.ExecutableCandidate;
        CompiledOutputNamingRequirement naming = NormalFlashCodeOutput();

        Assert.True(CreateV2(promotion: new(stage, [Golden, OwnerReview, map]), outputNaming: naming)
            .IsV2StandardMergeOpenCandidate);
        Assert.False(CreateV2(promotion: new(stage, [Golden, map]), outputNaming: naming)
            .IsV2StandardMergeOpenCandidate);
        Assert.False(CreateV2(promotion: new(stage, [OwnerReview, map]), outputNaming: naming)
            .IsV2StandardMergeOpenCandidate);
        Assert.False(CreateV2(promotion: new(stage, [Golden, OwnerReview, processor]), outputNaming: naming)
            .IsV2StandardMergeOpenCandidate);
        Assert.False(CreateV2(promotion: new(stage, [Golden, OwnerReview]), outputNaming: TpFirmwareOutput())
            .IsV2StandardMergeOpenCandidate);
    }

    /// <summary>Verifies the canonical promotion owner snapshots, orders, and rejects ambiguous blockers.</summary>
    [Fact]
    public void V2PromotionOwnsImmutableBlockerPolicy()
    {
        List<string> evidence = ["z-evidence", "a-evidence"];
        var second = new CompiledProfilePromotionBlocker(
            "second",
            CompiledProfilePromotionBlockerKind.Golden,
            "Golden evidence is pending.",
            evidence);
        var first = new CompiledProfilePromotionBlocker(
            "first",
            CompiledProfilePromotionBlockerKind.HumanReview,
            "Owner review is pending.",
            []);
        var blockers = new List<CompiledProfilePromotionBlocker> { second, first };

        var promotion = new CompiledProfilePromotion(
            CompiledProfilePromotionStage.ExecutableCandidate,
            blockers);
        evidence.Add("late-evidence");
        blockers.Clear();

        Assert.Equal(["first", "second"], promotion.Blockers.Select(static blocker => blocker.BlockerId));
        Assert.Equal(["a-evidence", "z-evidence"], promotion.Blockers[1].EvidenceRefs);
        _ = Assert.Throws<ArgumentException>(() => new CompiledProfilePromotion(
            CompiledProfilePromotionStage.Known,
            [first, first]));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompiledProfilePromotion(
            (CompiledProfilePromotionStage)99,
            []));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompiledProfilePromotionBlocker(
            "blocker",
            (CompiledProfilePromotionBlockerKind)99,
            "reason",
            []));
    }
}
