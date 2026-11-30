// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Positive and negative controls for the facts both typed tool declarations can express.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>Verifies equivalent command facts compare equal without inferring artifact order from staged file bindings.</summary>
    [Fact]
    public void EquivalentCommandFactsDoNotInventArtifactOrderFromStagedFileBinding()
    {
        IcLayout layout = Layout();
        IcExternalInvocation declaration = Declaration("CRC_Enable");
        LegacyCombinerPostbuildCommand command = LegacyCommand("CRC_Enable");

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            layout, declaration, [command], "processor-id");

        Assert.Empty(differences);
    }

    /// <summary>Verifies comparison reports the differing mode of the typed tool commands.</summary>
    [Fact]
    public void DifferentModeIsReportedForTheActualTypedCommands()
    {
        IcLayout layout = Layout();
        IcExternalInvocation declaration = Declaration("CRC_Enable");
        LegacyCombinerPostbuildCommand command = LegacyCommand("CRC_Disable");

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            layout, declaration, [command], "processor-id");

        Assert.Contains(differences, static difference => difference.Path == "tool.commands[0].mode" &&
            difference.Expected == "CRC_Disable" && difference.Actual == "CRC_Enable");
    }

    /// <summary>Verifies comparison reports a differing declared source address space.</summary>
    [Fact]
    public void DifferentDeclaredSourceSpaceIsReported()
    {
        IcLayout layout = Layout();
        IcExternalInvocation declaration = Declaration("CRC_Enable", sourceSpace: "artifact-b");
        LegacyCombinerPostbuildCommand command = LegacyCommand("CRC_Enable");

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            layout, declaration, [command], "processor-id");

        Assert.Contains(differences, static difference =>
            difference.Path == "tool.commands[0].blocks[0].sourceSpace" &&
            difference.Expected == "artifact-a" && difference.Actual == "artifact-b");
    }

    /// <summary>Verifies comparison reports a differing target address space.</summary>
    [Fact]
    public void DifferentTargetAddressSpaceIsReported()
    {
        IcLayout layout = Layout();
        IcExternalInvocation declaration = Declaration("CRC_Enable", targetSpace: "different-output");
        LegacyCombinerPostbuildCommand command = LegacyCommand("CRC_Enable");

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            layout, declaration, [command], "processor-id");

        Assert.Contains(differences, static difference =>
            difference.Path == "tool.commands[0].blocks[0].targetSpace" &&
            difference.Expected == CompositionAddressSpaceIds.OutputImage &&
            difference.Actual == "different-output");
    }

    private static IcLayout Layout()
    {
        SourceMark mark = new(1, 1);
        return new IcLayout("synthetic", new IcExtent(32, null, null),
            [], [], [], [], [], [], [], [], null, [], mark);
    }

    private static IcExternalInvocation Declaration(
        string mode, string sourceSpace = "artifact-a", string targetSpace = CompositionAddressSpaceIds.OutputImage,
        string blockId = "block", long sourceOffset = 0, long sourceLength = 2, long targetStart = 10, long targetLength = 2)
    {
        SourceMark mark = new(1, 1);
        IcEndpoint from = new IcEndpoint.Absolute(sourceSpace, new ByteRange(sourceOffset, sourceLength), mark);
        IcEndpoint to = new IcEndpoint.Absolute(targetSpace, new ByteRange(targetStart, targetLength), mark);
        IcStep block = new(IcStepKind.Copy, blockId, new IcWhen([]), OverlapPolicy.ReplaceExisting, mark)
        {
            From = from,
            To = to,
        };
        IcToolCommand command = new("command", [block], new IcToolParameters("normal-mode", mode, null, [], null));
        return new IcExternalInvocation("invocation", "legacy-combiner-v1", "legacy-combiner", "processor-id",
            to, [to], [to], [], [command], [], null, new IcToolMetadata(null, null, null));
    }

    private static LegacyCombinerPostbuildCommand LegacyCommand(string mode, string blockId = "block")
    {
        LegacyCombinerBlockArgument block = new(blockId, LegacyCombinerBlockSourceKind.StagedFile,
            "staged.bin", 0, new ByteRange(10, 2), stagedArtifactId: "artifact-a");
        return new LegacyCombinerPostbuildCommand("command", LegacyCombinerCommandFamily.NormalMode,
            mode, null, [block]);
    }
}
