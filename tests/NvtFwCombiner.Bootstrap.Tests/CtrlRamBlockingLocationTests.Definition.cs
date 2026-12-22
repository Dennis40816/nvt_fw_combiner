// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Definition failures must not accuse the selected Base firmware.</summary>
public sealed partial class CtrlRamBlockingLocationTests
{

    /// <summary>
    /// An unsupported exact Base length alone retains the Base slot and length evidence. NT51951 declares a
    /// reference envelope, so the exact template lengths are not the complete accepted set and are not attached.
    /// </summary>
    [Fact]
    public void UnmatchedBaseCapacityAlonePublishesBaseFinding()
    {
        byte[] reference = new byte[0x40000];
        Reference("nt51951-fw200-cascade2-auto-prj-599-20260731").CopyTo(reference, 0);
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51951", "cascade",
            reference, "replace-ctrlram-diff", new byte[0x1400]);

        CompositionIssue issue = Assert.Single(context.ValidationIssues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Contains("accepted exact reference lengths are 0x37000 / 0x80000", issue.Message,
            StringComparison.Ordinal);
        Assert.Equal(new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
            reference.LongLength, null, null, null), Assert.Single(context.Findings).DiagnosticEvidence);
    }

}
