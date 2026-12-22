// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CtrlRamTwoNvtClassificationTests
{
    /// <summary>A moved valid Standard Backup remains Standard and reports the read fallback.</summary>
    [Fact]
    public void StandardBaseMovedBackupIsReadWithFallbackNotice()
    {
        byte[] reference = StandardOutput("NT51950", "51950-dp-256k");
        MoveBackup(reference, 0);

        CtrlRamBaseInspection inspected = Inspect("NT51950", reference, IcNumberSelectionTokens.SingleChip);

        Assert.Equal(CtrlRamBaseKind.StandardFlash, inspected.Kind);
        CompositionIssue notice = Assert.Single(inspected.Issues, static issue => issue.Code == FirmwareConfigMetadataReader.FallbackNoticeCode);
        Assert.Equal(CompositionIssueSeverity.Warning, notice.Severity);
        Assert.Contains("0x34FFC", notice.Message, StringComparison.Ordinal);
        Assert.Empty(inspected.Banks);
    }

    /// <summary>A, B and both moved Backups retain AB identity and bank-local observations.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AbMovedBackupsAreLocatedPerBank(bool movedA, bool movedB)
    {
        byte[] reference = RealAbReference(Nt51950Osd);
        MoveSelectedBackups(reference, movedA, movedB);

        CtrlRamBaseInspection inspected = Inspect("NT51950", reference, IcNumberSelectionTokens.SingleChip);

        Assert.Equal(CtrlRamBaseKind.AbFlash, inspected.Kind);
        Assert.Equal(movedA ? 0x34000 : 0x36000, inspected.Banks[0].FirmwareConfig!.FirmwareConfigBackupStart);
        Assert.Equal(movedB ? 0x34000 : 0x36000, inspected.Banks[1].FirmwareConfig!.FirmwareConfigBackupStart);
        Assert.Equal((movedA ? 1 : 0) + (movedB ? 1 : 0),
            inspected.Issues.Count(static issue => issue.Code == FirmwareConfigMetadataReader.FallbackNoticeCode));
    }

    /// <summary>A fallback marker over invalid OSD content cannot turn a Standard image into AB.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TouchFallbackMarkerWithoutValidOsdBackupIsNotAbEvidence(bool invalidVersionBar)
    {
        byte[] reference = [.. StandardOutput("NT51950", "51950-dp-256k"), .. new byte[0x40000]];
        NvtMarker.CopyTo(reference.AsSpan(0x40000 + 0x34FFC));
        reference[0x40000 + 0x34000] = 0x27;
        reference[0x40000 + 0x34001] = 0xD8;
        reference[0x40000 + 0x34017] = 1;
        CtrlRamBaseInspection positive = Inspect("NT51950", reference, IcNumberSelectionTokens.SingleChip);
        Assert.Equal(CtrlRamBaseKind.AbFlash, positive.Kind);
        Assert.Contains(positive.Issues, static issue => issue.Code == FirmwareConfigMetadataReader.FallbackNoticeCode);
        reference[0x40000 + 0x34000 + (invalidVersionBar ? 1 : 0x17)] = 0;

        CtrlRamBaseInspection inspected = Inspect("NT51950", reference, IcNumberSelectionTokens.SingleChip);

        Assert.Equal(CtrlRamBaseKind.StandardFlash, inspected.Kind);
        Assert.Empty(inspected.Banks);
        Assert.DoesNotContain(inspected.Issues, static issue => issue.Code == FirmwareConfigMetadataReader.FallbackNoticeCode);
    }

    private static void MoveSelectedBackups(byte[] reference, bool movedA, bool movedB)
    {
        if (movedA)
        {
            MoveBackup(reference, 0);
        }
        if (movedB)
        {
            MoveBackup(reference, 0x40000);
        }
    }

    private static void MoveBackup(byte[] reference, int bankStart)
    {
        reference.AsSpan(bankStart + 0x36000, 0x1000).CopyTo(reference.AsSpan(bankStart + 0x34000));
        reference.AsSpan(bankStart + 0x36FFC, 4).Clear();
    }
}
