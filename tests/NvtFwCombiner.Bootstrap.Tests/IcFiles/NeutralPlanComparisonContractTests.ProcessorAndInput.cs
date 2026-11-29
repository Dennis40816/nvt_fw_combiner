// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Negative controls for host processor annotations and input acceptance contracts.</summary>
public sealed partial class NeutralPlanComparisonContractTests
{
    /// <summary>Each processor field must independently change the neutral contract.</summary>
    [Theory]
    [InlineData("overlapPolicy")]
    [InlineData("processor.allowedWriteRangeSections[0].sectionId")]
    [InlineData("processor.stagedSourceBindings[0].sourceRange")]
    public void ChangedProcessorAuthorityFieldIsReported(string field)
    {
        CompositionOperation expected = ProcessorContract("unchanged");
        CompositionOperation actual = ProcessorContract(field);

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(
            NeutralPlanComparison.Project([expected]), NeutralPlanComparison.Project([actual]));

        Assert.Contains(differences, difference => difference.Path == "operations[0]." + field);
    }

    /// <summary>Allowed and expected lengths, padding and warning codes cannot be lost in projection.</summary>
    [Theory]
    [InlineData("allowedInputLengths[0]")]
    [InlineData("expectedInputLengths[1]")]
    [InlineData("inputPaddingByte")]
    [InlineData("unexpectedInputLengthIssueCode")]
    public void ChangedInputAcceptanceFieldIsReported(string field)
    {
        CompositionPlan expected = InputContract("unchanged");
        CompositionPlan actual = InputContract(field);

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.Compare(expected, actual);

        Assert.Contains(differences, difference => difference.Path == "addressSpaces[1]." + field);
    }

    private static CompositionOperation ProcessorContract(string changed)
    {
        ExternalProcessorWriteRangeSection section = new(
            changed == "processor.allowedWriteRangeSections[0].sectionId" ? "changed" : "section",
            new ByteRange(0, 2), new ByteRange(4, 2));
        ExternalProcessorStagedSourceBinding source = new("source",
            new ByteRange(changed == "processor.stagedSourceBindings[0].sourceRange" ? 1 : 0, 2), new ByteRange(0, 2));
        ExternalProcessorInvocation invocation = new("processor", "binding", [new ByteRange(0, 8)], [new ByteRange(0, 8)],
            stagedSourceBindings: [source], allowedWriteRangeSections: [section]);
        return CompositionOperation.RunExternalProcessor("run", 0, "output", new ByteRange(0, 8), invocation,
            changed == "overlapPolicy" ? OverlapPolicy.ReplaceExisting : OverlapPolicy.Reject, "Synthetic processor contract");
    }

    private static CompositionPlan InputContract(string changed)
    {
        AddressSpace input = new("source", 16, AddressSpaceMutability.Immutable,
            inputPaddingByte: changed == "inputPaddingByte" ? (byte)0x00 : (byte)0xFF,
            inputOversizePolicy: InputOversizePolicy.ExtractDeclaredRange,
            allowedInputLengths: changed == "allowedInputLengths[0]" ? [7, 16] : [8, 16],
            expectedInputLengths: changed == "expectedInputLengths[1]" ? [16, 64] : [16, 32],
            unexpectedInputLengthIssueCode: changed == "unexpectedInputLengthIssueCode" ? "changed.warning" : "source.warning");
        return new CompositionPlan(ImageInitialization.Blank("output", 16, 0xFF),
            [new AddressSpace("output", 16, AddressSpaceMutability.Mutable), input],
            [CompositionOperation.CopyRange("copy", 0, "source", new ByteRange(0, 2), "output", new ByteRange(0, 2),
                OverlapPolicy.Reject, "Synthetic input acceptance")]);
    }
}
