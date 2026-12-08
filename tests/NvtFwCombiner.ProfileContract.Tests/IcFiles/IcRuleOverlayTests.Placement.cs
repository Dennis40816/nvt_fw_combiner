// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Verifies source placement through the existing exclusive merge compiler.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>An explicit destination changes only the placement, retaining the exact source window.</summary>
    [Fact]
    public void OverlayPlacementUsesTheExistingSlotAndByteOracle()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = PlacedOverlay("output-image", new ByteRange(12, 4));
        Dictionary<string, byte[]> inputs = Inputs(request);
        Array.Fill(inputs["source-0"], (byte)0xFF);
        Array.Fill(inputs["source-1"], (byte)0xFF);
        inputs["source-1"][4] = 0x73;
        IcCompiledRulePlan compiled = Compile(selection, request);

        CompositionExecutionResult actual = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(ExclusiveMergeByteOracle.Evaluate(16, 0xFF,
            [(inputs["source-0"], 0, 0, 16), (inputs["source-1"], 4, 12, 4)]), actual.OutputBytes.ToArray());
        ExclusiveMergeSlot slot = Assert.Single(Assert.Single(compiled.Plan.OrderedOperations).ExclusiveMergeSlots,
            static slot => slot.SlotId == "source-1");
        Assert.Equal(new ByteRange(4, 4), slot.SourceWindow);
        Assert.Equal(new ByteRange(12, 4), slot.DestinationRange);
    }

    /// <summary>Wrong address spaces, unequal lengths and escaping placements are typed refusals.</summary>
    [Theory]
    [InlineData("source-0", 12, 4)]
    [InlineData("output-image", 12, 3)]
    [InlineData("output-image", 22, 4)]
    public void OverlayPlacementRefusesInvalidDestination(string space, int start, int length)
    {
        ArgumentNullException.ThrowIfNull(space);
        (IcRuleSelection selection, IcRuleCompileRequest request) = PlacedOverlay(space, new ByteRange(start, length));

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
            IcRuleCompiler.Compile(EmptyCatalog(), selection, request)).Error;

        Assert.Equal(IcFileErrorCode.RegionOutsideParent, error.Code);
        Assert.Equal("source-1", error.Subject);
    }

    /// <summary>Another inactive condition cannot be mistaken for a writer omitted only because its input is absent.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OmittedOptionalInputRequiresEveryOtherCondition(bool auxiliarySelected)
    {
        (IcRuleSelection selection, IcRuleCompileRequest _) = OptionalExample(false, false);
        IcStep step = selection.Plan.Steps[0] with
        {
            When = new IcWhen([new WhenCondition<IcFactValue>.Present("source-1", selection.Plan.Mark),
                new WhenCondition<IcFactValue>.Absent("auxiliary", selection.Plan.Mark)]),
        };
        selection = selection with
        {
            Facts = auxiliarySelected ? selection.Facts.SetItem("auxiliary", IcFactValue.Boolean(true)) : selection.Facts,
        };

        IcInput? omitted = IcRuleSelector.OmittedOptionalInput(step, selection);

        Assert.Equal(auxiliarySelected ? null : "source-1", omitted?.Id);
    }

    private static (IcRuleSelection Selection, IcRuleCompileRequest Request) PlacedOverlay(string space, ByteRange range)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 24]);
        selection = Window(selection, 1, new ByteRange(4, 4));
        selection = selection with { Layout = selection.Layout with { SourceEnvelope = null } };
        IcStep original = selection.Plan.Steps[0];
        IcStep placed = original with
        {
            OverlayPlacements = original.OverlayPlacements.Add("source-1", new IcEndpoint.Absolute(space, range, selection.Plan.Mark)),
        };
        return (selection with { Plan = selection.Plan with { Steps = [placed] } }, request);
    }
}
