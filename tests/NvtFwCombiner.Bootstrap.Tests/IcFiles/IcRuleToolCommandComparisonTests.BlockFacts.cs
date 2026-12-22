// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares ordered typed block ranges independently of diagnostic names.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>The two DiffDLM block naming schemes describe the same typed byte transfer.</summary>
    [Fact]
    public void DifferentBlockNamesPreserveEquivalentByteTransfer()
    {
        IcExternalInvocation declaration = Declaration("CRC_Enable", blockId: "diff-write-0");
        LegacyCombinerPostbuildCommand command = LegacyCommand("CRC_Enable", "diff-record-0");

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            Layout(), declaration, [command], "processor-id");

        Assert.Empty(differences);
    }

    /// <summary>A name match cannot hide a different source or target offset or length.</summary>
    [Theory]
    [InlineData(1, 2, 10, 2, "sourceOffset")]
    [InlineData(0, 1, 10, 2, "sourceLength")]
    [InlineData(0, 2, 11, 2, "target")]
    [InlineData(0, 2, 10, 1, "target")]
    public void DifferentBlockRangesRemainDifferences(
        long sourceOffset, long sourceLength, long targetStart, long targetLength, string field)
    {
        IcExternalInvocation declaration = Declaration("CRC_Enable", sourceOffset: sourceOffset,
            sourceLength: sourceLength, targetStart: targetStart, targetLength: targetLength);

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            Layout(), declaration, [LegacyCommand("CRC_Enable")], "processor-id");

        Assert.Contains(differences, difference => difference.Path == "tool.commands[0].blocks[0]." + field &&
            difference.Expected != difference.Actual);
    }

    /// <summary>Omitting an independent NF block must still fail the command comparison.</summary>
    [Fact]
    public void MissingNfBlockRemainsADifference()
    {
        IcExternalInvocation complete = Declaration("CRC_Enable", blockId: "nf");
        IcToolCommand missing = complete.Commands[0] with { Blocks = [] };
        IcExternalInvocation declaration = complete with { Commands = [missing] };

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            Layout(), declaration, [LegacyCommand("CRC_Enable", "nf")], "processor-id");

        Assert.Contains(differences, static difference => difference.Path == "tool.commands[0].blockCount" &&
            difference.Expected == "1" && difference.Actual == "0");
    }
}
