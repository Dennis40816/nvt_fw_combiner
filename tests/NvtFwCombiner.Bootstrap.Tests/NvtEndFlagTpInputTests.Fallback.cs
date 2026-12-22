// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class NvtEndFlagTpInputTests
{
    /// <summary>The complete authoring consumer publishes one metadata notice without blocking a moved TP input.</summary>
    [Theory]
    [InlineData("51950-dp-256k", "NT51950")]
    [InlineData("51951-dp-512k", "NT51951")]
    public void StandardMergeMovedTpBackupPublishesANonblockingMetadataNotice(string caseId, string icId)
    {
        (byte[] dp, byte[] tp, _) = ReadStandardCase(caseId);
        tp.AsSpan(BackupStart, 0x1000).CopyTo(tp.AsSpan(0x34000));
        tp.AsSpan(EndFlagStart, 4).Clear();

        CompiledAuthoringSessionPreparation result = PrepareStandard(icId, dp, tp);

        Assert.True(result.Succeeded);
        CompositionIssue notice = Assert.Single(result.Issues, static issue => issue.Code == FirmwareConfigMetadataReader.FallbackNoticeCode);
        Assert.Equal(CompositionIssueSeverity.Warning, notice.Severity);
        Assert.Equal("tp-input", notice.OperationId);
        Assert.Contains("0x34FFC", notice.Message, StringComparison.Ordinal);
        MetadataInspectionSnapshot metadata = Assert.IsType<MetadataInspectionSnapshot>(result.Inspection?.MetadataInspection);
        Assert.Equal(FirmwareConfigMetadataReader.FallbackNoticeCode,
            Assert.Single(metadata.Notices).Code);
    }
}
