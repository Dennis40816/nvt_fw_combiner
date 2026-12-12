using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Tests.Authoring;

public sealed partial class GeneralAuthoringAdmissionTests
{
    /// <summary>Resource envelopes reject ambiguous, out-of-range, or over-broad declarations.</summary>
    [Fact]
    public void ResourceLimitModelsRejectInvalidSlotDeclarations()
    {
        _ = Assert.Throws<ArgumentException>(() =>
            new GeneralSlotLengthLimits("slot", 1, 4, [0, 2]));
        _ = Assert.Throws<ArgumentException>(() =>
            new GeneralSlotLengthLimits("slot", 1, 4, [2, 2]));
        var slot = new GeneralSlotLengthLimits("slot", 1, 4);
        _ = Assert.Throws<ArgumentException>(() => new GeneralResourceLimits(
            1,
            1,
            4,
            4,
            [slot, slot]));
        _ = Assert.Throws<ArgumentException>(() => new GeneralResourceLimits(
            1,
            1,
            3,
            4,
            [slot]));
        _ = Assert.Throws<ArgumentException>(() =>
            new GeneralResourceResolutionResult(null, [null!]));
    }

    /// <summary>Every discrete-length intersection shape resolves through the same deterministic owner.</summary>
    [Fact]
    public void ResolvesAllDiscreteSlotIntersectionShapes()
    {
        Assert.Equal(
            [2L],
            ResolveSlot(
                new GeneralSlotLengthLimits("slot", 1, 4, [2]),
                new GeneralSlotLengthLimits("slot", 1, 4)).AllowedLengths);
        Assert.Equal(
            [3L],
            ResolveSlot(
                new GeneralSlotLengthLimits("slot", 1, 4),
                new GeneralSlotLengthLimits("slot", 1, 4, [3])).AllowedLengths);
        Assert.Empty(ResolveSlot(
            new GeneralSlotLengthLimits("slot", 1, 4),
            new GeneralSlotLengthLimits("slot", 2, 3)).AllowedLengths);

        GeneralResourceResolutionResult parentOnly =
            GeneralResourceLimitResolver.Resolve(
                new GeneralResourceLimits(4, 16, 3, 8),
                Parent(new GeneralResourceLimits(
                    4,
                    16,
                    8,
                    8,
                    [new GeneralSlotLengthLimits("slot", 1, 4, [1, 2, 4])])));
        Assert.Equal(
            [1L, 2L],
            Assert.Single(parentOnly.EffectiveLimits!.SlotLimits).AllowedLengths);

        static GeneralSlotLengthLimits ResolveSlot(
            GeneralSlotLengthLimits technicalSlot,
            GeneralSlotLengthLimits parentSlot)
        {
            var technical = new GeneralResourceLimits(4, 16, 8, 8, [technicalSlot]);
            var parent = new GeneralResourceLimits(4, 16, 8, 8, [parentSlot]);
            GeneralResourceResolutionResult result = GeneralResourceLimitResolver.Resolve(
                technical,
                Parent(parent));
            Assert.True(result.IsResolved);
            return Assert.Single(result.EffectiveLimits!.SlotLimits);
        }
    }

    /// <summary>Disjoint discrete Parent and technical lengths produce one typed empty-limit result.</summary>
    [Fact]
    public void RejectsEmptyParentDiscreteIntersection()
    {
        var technical = new GeneralResourceLimits(
            4,
            16,
            8,
            8,
            [new GeneralSlotLengthLimits("slot", 1, 4, [1])]);
        var parent = new GeneralResourceLimits(
            4,
            16,
            8,
            8,
            [new GeneralSlotLengthLimits("slot", 1, 4, [4])]);

        GeneralResourceResolutionResult result = GeneralResourceLimitResolver.Resolve(
            technical,
            Parent(parent));

        Assert.False(result.IsResolved);
        Assert.Contains(
            result.Issues,
            issue => issue.Code == GeneralAuthoringIssueCodes.EffectiveLimitsEmpty);
    }
}
