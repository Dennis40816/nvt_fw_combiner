using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class CompositionPlanTests
{
    /// <summary>Choosing operation ids keeps every byte fact of the plan.</summary>
    [Fact]
    public void WithOperationIdsChangesOnlyTheChosenIds()
    {
        CompositionPlan plan = CreatePlan(
            CompositionOperation.FillRange("first", 10, "output-image",
                new ByteRange(0, 2), 0x11, OverlapPolicy.Reject, "first write"),
            CompositionOperation.FillRange("second", 20, "output-image",
                new ByteRange(2, 2), 0x22, OverlapPolicy.Reject, "second write"));

        CompositionPlan renamed = plan.WithOperationIds(operation =>
            operation.OperationId == "second" ? "renamed" : operation.OperationId);

        Assert.Equal(["first", "renamed"], renamed.OrderedOperations.Select(operation => operation.OperationId));
        Assert.Same(plan.OrderedOperations[0], renamed.OrderedOperations[0]);
        CompositionOperation before = plan.OrderedOperations[1];
        CompositionOperation after = renamed.OrderedOperations[1];
        Assert.Equal((before.Sequence, before.Kind, before.TargetSpaceId, before.TargetRange, before.FillByte),
            (after.Sequence, after.Kind, after.TargetSpaceId, after.TargetRange, after.FillByte));
        Assert.Equal((before.OverlapPolicy, before.Reason), (after.OverlapPolicy, after.Reason));
        Assert.Same(before.Provenance, after.Provenance);
        Assert.Equal(plan.OutputSpaceId, renamed.OutputSpaceId);
        Assert.Equal(plan.AddressSpaces, renamed.AddressSpaces);
        Assert.Equal(plan.Initializations, renamed.Initializations);
    }

    /// <summary>The usual id rules still apply to the chosen ids.</summary>
    [Fact]
    public void WithOperationIdsRefusesARepeatedId()
    {
        CompositionPlan plan = CreatePlan(
            CompositionOperation.FillRange("first", 10, "output-image",
                new ByteRange(0, 2), 0x11, OverlapPolicy.Reject, "first write"),
            CompositionOperation.FillRange("second", 20, "output-image",
                new ByteRange(2, 2), 0x22, OverlapPolicy.Reject, "second write"));

        _ = Assert.Throws<ArgumentException>(() => plan.WithOperationIds(static _ => "same"));
    }
}
