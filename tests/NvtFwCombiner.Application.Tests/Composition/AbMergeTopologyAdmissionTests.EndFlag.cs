// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Composition;

public sealed partial class AbMergeTopologyAdmissionTests
{
    /// <summary>Each pair refusal follows the Backup actually read in that input, independently of its peer.</summary>
    [Theory]
    [InlineData(0x3FFC, 0x3FFC, 0x3017, 0x3017)]
    [InlineData(0x2FFC, 0x3FFC, 0x2017, 0x3017)]
    [InlineData(0x3FFC, 0x2FFC, 0x3017, 0x2017)]
    [InlineData(0x2FFC, 0x2FFC, 0x2017, 0x2017)]
    public void EndFlagFallbackPairLocationsFollowEachFoundBackup(int markerA, int markerB, long byteA, long byteB)
    {
        byte[] tpA = NvtEndFlagTestData.Image(markerA);
        byte[] tpB = NvtEndFlagTestData.Image(markerB);
        tpB[checked((int)byteB)] = 2;

        AbMergeTopologyAdmissionResult result = AbMergeTopologyAdmission.Assess(tpA, tpB, null,
            NvtEndFlagTestData.Family().ResolveNvtEndFlag("map"));

        Assert.False(result.Succeeded);
        Assert.Equal((byte)1, result.TpAChipCount);
        Assert.Equal((byte)2, result.TpBChipCount);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal("AB_TP_TOPOLOGY_MISMATCH", issue.Code);
        Assert.Collection(result.Findings,
            finding =>
            {
                Assert.Same(issue, finding.Issue);
                Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.TpAInput, CompositionAddressSpaceIds.TpAInput,
                    operationId: issue.OperationId, sourceRange: new ByteRange(byteA, 1)), finding.ToLocation());
            },
            finding =>
            {
                Assert.Same(issue, finding.Issue);
                Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.TpBInput, CompositionAddressSpaceIds.TpBInput,
                    operationId: issue.OperationId, sourceRange: new ByteRange(byteB, 1)), finding.ToLocation());
            });
    }
}
