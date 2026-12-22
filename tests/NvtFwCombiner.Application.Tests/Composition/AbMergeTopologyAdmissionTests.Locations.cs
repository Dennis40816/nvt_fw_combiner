// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Composition;

public sealed partial class AbMergeTopologyAdmissionTests
{
    /// <summary>Pair refusals publish both real Chip_Num bytes while retaining the original single issue.</summary>
    [Theory]
    [InlineData(1, 2, 1, "AB_TP_TOPOLOGY_MISMATCH")]
    [InlineData(2, 3, 2, "AB_TP_TOPOLOGY_MISMATCH")]
    [InlineData(1, 1, 2, "AB_TP_TOPOLOGY_SELECTION_MISMATCH")]
    [InlineData(3, 3, 1, "AB_TP_TOPOLOGY_SELECTION_MISMATCH")]
    public void PairRefusalsPublishEachBackupByte(int a, int b, int selected, string code)
    {
        AbMergeTopologyAdmissionResult result = AbMergeTopologyAdmission.Assess(Tp(a), Tp(b), Selection(selected),
            FirmwareNvtEndFlagResolution.LegacyCompatibility);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal(code, issue.Code);
        Assert.Collection(result.Findings,
            finding =>
            {
                Assert.Same(issue, finding.Issue);
                Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.TpAInput, CompositionAddressSpaceIds.TpAInput,
                    operationId: issue.OperationId, sourceRange: new ByteRange(0x36017, 1)), finding.ToLocation());
            },
            finding =>
            {
                Assert.Same(issue, finding.Issue);
                Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.TpBInput, CompositionAddressSpaceIds.TpBInput,
                    operationId: issue.OperationId, sourceRange: new ByteRange(0x36017, 1)), finding.ToLocation());
            });
    }

    /// <summary>A zero count belongs only to the source that supplied it, even if its peer is unreadable.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroCountDoesNotBorrowItsPeersLocation(bool unreadablePeer)
    {
        AbMergeTopologyAdmissionResult result = AbMergeTopologyAdmission.Assess(unreadablePeer ? [] : Tp(2), Tp(0), null,
            FirmwareNvtEndFlagResolution.LegacyCompatibility);
        Assert.Equal(unreadablePeer ? 2 : 1, result.Issues.Count);
        Assert.Equal([CompositionAddressSpaceIds.TpBInput], result.Findings.Where(static finding => finding.ToLocation().SourceRange is not null)
            .Select(static finding => finding.ToLocation().AddressSpaceId));
        Assert.Equal(new ByteRange(0x36017, 1), result.Findings[^1].ToLocation().SourceRange);
        Assert.Same(result.Issues[^1], result.Findings[^1].Issue);
    }

    /// <summary>Unreadable inputs never publish a guessed metadata range.</summary>
    [Fact]
    public void UnreadableCountsHaveNoByteLocation()
    {
        AbMergeTopologyAdmissionResult result = AbMergeTopologyAdmission.Assess([], [], null,
            FirmwareNvtEndFlagResolution.LegacyCompatibility);
        Assert.Equal(2, result.Findings.Count);
        Assert.All(result.Findings, static finding => Assert.Null(finding.ToLocation().SourceRange));
    }
}
