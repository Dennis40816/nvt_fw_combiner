// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Numerics;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Negative controls for the complete neutral composition contract.</summary>
public sealed partial class NeutralPlanComparisonContractTests
{
    /// <summary>Verifies comparison reports a differing operation fill byte.</summary>
    [Fact]
    public void DifferentFillByteIsReported()
    {
        CompositionOperation expected = Fill(0xA5);
        CompositionOperation actual = Fill(0x5A);

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(
            NeutralPlanComparison.Project([expected]), NeutralPlanComparison.Project([actual]));

        Assert.Contains(differences, difference => difference.Path == "operations[0].fillByte");
    }

    /// <summary>Verifies comparison reports differing scalar patch bytes.</summary>
    [Fact]
    public void DifferentPatchBytesAreReported()
    {
        CompositionOperation expected = CompositionOperation.PatchScalar("expected", 0, "output",
            new ByteRange(0, 2), [0x12, 0x34], OverlapPolicy.Reject, "Synthetic patch");
        CompositionOperation actual = CompositionOperation.PatchScalar("actual", 0, "output",
            new ByteRange(0, 2), [0x12, 0x35], OverlapPolicy.Reject, "Synthetic patch");

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(
            NeutralPlanComparison.Project([expected]), NeutralPlanComparison.Project([actual]));

        Assert.Contains(differences, difference => difference.Path == "operations[0].patchBytes");
    }

    /// <summary>Verifies comparison reports a differing scalar transform addend.</summary>
    [Fact]
    public void DifferentScalarTransformAddendIsReported()
    {
        ScalarTransform firstTransform = new(ScalarTransformWidth.TwoBytes,
            ScalarTransformByteOrder.LittleEndian, new BigInteger(1), null,
            ScalarTransformOverflowPolicy.Reject);
        ScalarTransform secondTransform = new(ScalarTransformWidth.TwoBytes,
            ScalarTransformByteOrder.LittleEndian, new BigInteger(2), null,
            ScalarTransformOverflowPolicy.Reject);
        CompositionOperation expected = CompositionOperation.TransformScalar("expected", 0, "source",
            new ByteRange(0, 2), "output", new ByteRange(0, 2), firstTransform,
            OverlapPolicy.Reject, "Synthetic transform");
        CompositionOperation actual = CompositionOperation.TransformScalar("actual", 0, "source",
            new ByteRange(0, 2), "output", new ByteRange(0, 2), secondTransform,
            OverlapPolicy.Reject, "Synthetic transform");

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(
            NeutralPlanComparison.Project([expected]), NeutralPlanComparison.Project([actual]));

        Assert.Contains(differences, difference => difference.Path == "operations[0].scalarTransform.addend");
    }

    /// <summary>Verifies comparison reports differing processor read ranges and protocol arguments.</summary>
    [Fact]
    public void DifferentProcessorReadRangeAndProtocolArgumentAreReported()
    {
        CompositionOperation expected = Processor(new ByteRange(0, 2), "--first");
        CompositionOperation actual = Processor(new ByteRange(1, 2), "--second");

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(
            NeutralPlanComparison.Project([expected]), NeutralPlanComparison.Project([actual]));

        Assert.Contains(differences, difference => difference.Path == "operations[0].processor.allowedReadRanges[0]");
        Assert.Contains(differences, difference => difference.Path ==
            "operations[0].processor.protocol.commands[0].arguments[0]");
    }

    /// <summary>Verifies comparison reports a differing image initializer fill byte.</summary>
    [Fact]
    public void DifferentInitializerFillByteIsReported()
    {
        CompositionPlan expected = Plan(0xFF);
        CompositionPlan actual = Plan(0x00);

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(expected, actual);

        Assert.Contains(differences, difference => difference.Path == "initializations[0].fillByte");
    }

    /// <summary>Verifies comparison reports differing output naming templates and override permissions.</summary>
    [Fact]
    public void DifferentNamingTemplateAndOverrideAreReported()
    {
        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.CompareNaming(
            "firmware-{version}.bin", false, "image-{version}.bin", true);

        Assert.Equal<PlanDifference>(
            [new PlanDifference("naming.template", "firmware-{version}.bin", "image-{version}.bin"),
             new PlanDifference("naming.allowOverride", "False", "True")], differences);
    }

    /// <summary>Verifies independently constructed equivalent composition plans compare equal.</summary>
    [Fact]
    public void IndependentlyConstructedEquivalentPlansCompareEqual()
    {
        CompositionPlan expected = Plan(0xFF);
        CompositionPlan actual = Plan(0xFF);

        Assert.NotSame(expected, actual);
        Assert.Empty(NeutralPlanComparison.Compare(expected, actual));
    }

    /// <summary>Verifies sequence renumbering preserves equality when operation order is unchanged.</summary>
    [Fact]
    public void RenumberedSequencesWithTheSameOperationOrderCompareEqual()
    {
        CompositionPlan expected = OrderedPlan(0, 1);
        CompositionPlan actual = OrderedPlan(10, 20);

        Assert.Empty(NeutralPlanComparison.Compare(expected, actual));
    }

    /// <summary>Verifies reordering operations makes otherwise equivalent plans compare different.</summary>
    [Fact]
    public void ReorderedOperationsWithTheSameFieldsCompareDifferent()
    {
        CompositionPlan expected = OrderedPlan(0, 1);
        CompositionOperation second = CompositionOperation.FillRange("second", 0, "output",
            new ByteRange(2, 2), 0x5A, OverlapPolicy.Reject, "Synthetic second fill");
        CompositionOperation first = CompositionOperation.FillRange("first", 1, "output",
            new ByteRange(0, 2), 0xA5, OverlapPolicy.Reject, "Synthetic first fill");
        CompositionPlan actual = new(ImageInitialization.Blank("output", 4, 0xFF),
            [new AddressSpace("output", 4, AddressSpaceMutability.Mutable)], [second, first]);

        Assert.NotEmpty(NeutralPlanComparison.Compare(expected, actual));
    }

    /// <summary>Verifies contract value differences retain the named field without an operation prefix.</summary>
    [Fact]
    public void ContractValuesReportTheNamedFieldWithoutAnOperationPrefix()
    {
        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.CompareContractValues(
            [new NeutralValue("tool.argument", "--first")],
            [new NeutralValue("tool.argument", "--second")]);

        Assert.Equal<PlanDifference>(
            [new PlanDifference("tool.argument", "--first", "--second")], differences);
    }

    private static CompositionOperation Fill(byte value)
    {
        return CompositionOperation.FillRange("fill", 0, "output", new ByteRange(0, 2),
            value, OverlapPolicy.Reject, "Synthetic fill");
    }

    private static CompositionOperation Processor(ByteRange readRange, string argument)
    {
        ExternalProcessorProtocolBlock block = new("block", ExternalProcessorProtocolBlockSourceKind.TargetImage,
            "target.bin", 0, new ByteRange(0, 2));
        ExternalProcessorProtocolCommand command = new("command", [argument], [block], false);
        ExternalProcessorProtocolPlan protocol = new("synthetic-protocol", "target.bin", [command]);
        ExternalProcessorInvocation invocation = new("processor", "binding", [readRange],
            [new ByteRange(0, 2)], protocolPlan: protocol);
        return CompositionOperation.RunExternalProcessor("run", 0, "output", new ByteRange(0, 2),
            invocation, OverlapPolicy.Reject, "Synthetic processor");
    }

    private static CompositionPlan Plan(byte fillByte)
    {
        return new CompositionPlan(ImageInitialization.Blank("output", 4, fillByte),
            [new AddressSpace("output", 4, AddressSpaceMutability.Mutable)], [Fill(0xA5)]);
    }

    private static CompositionPlan OrderedPlan(int firstSequence, int secondSequence)
    {
        CompositionOperation first = CompositionOperation.FillRange("first", firstSequence, "output",
            new ByteRange(0, 2), 0xA5, OverlapPolicy.Reject, "Synthetic first fill");
        CompositionOperation second = CompositionOperation.FillRange("second", secondSequence, "output",
            new ByteRange(2, 2), 0x5A, OverlapPolicy.Reject, "Synthetic second fill");
        return new CompositionPlan(ImageInitialization.Blank("output", 4, 0xFF),
            [new AddressSpace("output", 4, AddressSpaceMutability.Mutable)], [first, second]);
    }
}
