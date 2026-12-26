using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>AB slot facts retain typed values without concatenating bank metadata.</summary>
public sealed class AbDpMetadataTests
{
    /// <summary>A DP role does not surface TP identity facts from the same flash input.</summary>
    [Fact]
    public void DpSlotDoesNotLeakTouchIdentityFromFlashInspection()
    {
        var slot = new FirmwareSlotViewModel(CompositionAddressSpaceIds.DpAbInput,
            "DP AB", "DP input", FirmwareSlotKind.Dp);
        var inspection = new FirmwareInspectionSnapshot(null,
            new(0x22000, "2.0.0", 0x81, 0, true, 0, 1, 0x570A, null, default),
            null, null, null, null)
        {
            AbMergeFacts = new(CompositionAddressSpaceIds.DpAbInput,
                [new(CompiledInputVersionKind.DpA, 6, 0, 4095), new(CompiledInputVersionKind.DpB, 9, 1, 607)]),
            StandardEventBufferFormatVersion = 0x80,
            AbCommonEventBufferFormatVersion = 0xA3,
        };

        FirmwareInspectionProjection.ApplyFirmwareFacts(slot, inspection, ShellTextResources.For(ShellLanguage.English));

        Assert.Equal(["DP1 Version", "DP1 Jira Index", "DP2 Version", "DP2 Jira Index"],
            slot.FirmwareFacts.Select(static fact => fact.Label));
        Assert.False(slot.HasAdditionalFirmwareFacts);
    }

    /// <summary>Each bank exposes independent version and optional tracker in reading order.</summary>
    [Fact]
    public void KnownBanksExposeFourExactIndependentFacts()
    {
        FirmwareSlotViewModel slot = CreateSlot(ShellLanguage.English,
            new(CompiledInputVersionKind.DpA, 6, 0, 4095),
            new(CompiledInputVersionKind.DpB, 9, 1, 607));

        Assert.Equal(["DP1 Version", "DP1 Jira Index", "DP2 Version", "DP2 Jira Index"],
            slot.FirmwareFacts.Select(static fact => fact.Label));
        Assert.Equal(["D06-00", "AUTO_PRJ-4095", "D09-01", "AUTO_PRJ-607"],
            slot.FirmwareFacts.Select(static fact => fact.Value));
        Assert.Equal(4, slot.PrimaryFirmwareFacts.Count);
        Assert.False(slot.HasAdditionalFirmwareFacts);
        Assert.All(slot.FirmwareFacts, static fact =>
        {
            Assert.DoesNotContain(" · ", fact.Value, StringComparison.Ordinal);
            Assert.Equal($"{fact.Label}: {fact.Value}", fact.StateAutomationText);
        });
    }

    /// <summary>Known DP banks retain their Jira row when the decoded tracker is zero.</summary>
    [Theory]
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(null, 607)]
    [InlineData(4095, 0)]
    public void ZeroTrackersRemainVisibleInBankOrder(int? first, int? second)
    {
        FirmwareSlotViewModel slot = CreateSlot(ShellLanguage.English,
            new(CompiledInputVersionKind.DpA, 6, 0, (ushort?)first),
            new(CompiledInputVersionKind.DpB, 9, 1, (ushort?)second));

        string[] labels = ["DP1 Version", "DP1 Jira Index", "DP2 Version", "DP2 Jira Index"];
        Assert.Equal(labels, slot.FirmwareFacts.Select(static fact => fact.Label));
        Assert.Equal(first > 0 ? $"AUTO_PRJ-{first}" : "Invalid (AUTO_PRJ-0)", slot.FirmwareFacts[1].Value);
        Assert.Equal(second > 0 ? $"AUTO_PRJ-{second}" : "Invalid (AUTO_PRJ-0)", slot.FirmwareFacts[3].Value);
    }

    /// <summary>Unreadable banks retain localized help and do not invent Jira values.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownBankKeepsLocalizedVersionAndKnownBank(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        ShellTextResources text = ShellTextResources.For(language);
        FirmwareSlotViewModel slot = CreateSlot(language,
            new(CompiledInputVersionKind.DpA, null, null),
            new(CompiledInputVersionKind.DpB, 9, 1, 607));

        Assert.Equal(["DP1 Version", "DP2 Version", "DP2 Jira Index"],
            slot.FirmwareFacts.Select(static fact => fact.Label));
        FirmwareSlotFactViewModel unknown = slot.FirmwareFacts[0];
        Assert.True(unknown.IsUnknown);
        Assert.Equal(text.FirmwareSlotUnknownValueLabel, unknown.Value);
        string expected = chinese ? $"無法讀取此欄位。\n{slot.DisplayName}\n請確認這是預期的 BIN。"
            : $"This field could not be read.\n{slot.DisplayName}\nCheck that this is the intended BIN.";
        Assert.Equal(expected, unknown.StateDetail);
        Assert.Contains(expected, unknown.StateAutomationText, StringComparison.Ordinal);
    }

    /// <summary>Both bank labels identify versions while preserving their decoded values.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TouchVersionLabelsExplicitlyNameVersions(bool chinese)
    {
        FirmwareSlotViewModel slot = CreateSlot(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English,
            new(CompiledInputVersionKind.TpA, 0x81, 0),
            new(CompiledInputVersionKind.TpB, 0x82, 3));
        Assert.Equal(["TPA Version", "TPB Version"], slot.FirmwareFacts.Select(static fact => fact.Label));
        Assert.Equal(["T81-00", "T82-03"], slot.FirmwareFacts.Select(static fact => fact.Value));
    }

    /// <summary>Admitted bytes prefer observed names, then the alias. Common bytes have no alias.</summary>
    [Theory]
    [InlineData(false, false, 0xA3, "Auto STLA v1 (0xA3)")]
    [InlineData(true, false, 0xA3, "Auto STLA v1 (0xA3)")]
    [InlineData(false, false, 0x7F, "Unknown (0x7F)")]
    [InlineData(true, false, 0x7F, "未知 (0x7F)")]
    [InlineData(false, true, 0x97, "Auto Desay (0x97)")]
    [InlineData(true, true, 0x97, "Auto Desay (0x97)")]
    [InlineData(false, true, 0xF1, "My vendor (0xF1)")]
    [InlineData(true, true, 0xF1, "My vendor (0xF1)")]
    public void AbTouchSlotUsesCommonEventBufferOnlyWhenAdmittedFormatIsAbsent(
        bool chinese, bool admittedFormat, byte raw, string expected)
    {
        var slot = new FirmwareSlotViewModel(CompositionAddressSpaceIds.TpAInput,
            "TP A", "TP A input", FirmwareSlotKind.Tp);
        var inspection = new FirmwareInspectionSnapshot(null,
            new(0x22000, "2.0.0", 0x81, 0, true, 0, 1, 0x570A, null, default),
            null, null, null, null)
        {
            AbMergeFacts = new(CompositionAddressSpaceIds.TpAInput,
                [new(CompiledInputVersionKind.TpA, 0x81, 0)])
            {
                EventBufferFormat = admittedFormat
                    ? new(raw, "desay", "My_vendor", 1, new string('a', 64), "primary",
                        new(CompositionAddressSpaceIds.TpAInput, new ByteRange(0x22200, 0x100)),
                        new FirmwareArtifactPayload(CompositionAddressSpaceIds.TpAInput, new byte[0x37000]).Identity)
                    : null,
            },
            AbCommonEventBufferFormatVersion = admittedFormat ? (byte)0xA3 : raw,
        };
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

        FirmwareInspectionProjection.ApplyFirmwareFacts(slot, inspection, text);

        FirmwareSlotFactViewModel fact = Assert.Single(slot.FirmwareFacts,
            candidate => candidate.Label == (chinese ? "事件緩衝區版本" : "Event Buffer Version"));
        Assert.Equal(expected, fact.Value);
        Assert.True(fact.IsPrimary);
    }

    /// <summary>AB retains its accepted bank version and shows shared identity facts only once.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    public void TouchBankVersionIsNotDuplicatedByBackupFacts(bool hasFormat, bool chinese, bool invalidVersion = false)
    {
        var slot = new FirmwareSlotViewModel(CompositionAddressSpaceIds.TpAInput,
            "TP A", "TP A input", FirmwareSlotKind.Tp);
        var inspection = new FirmwareInspectionSnapshot(null,
            new(0x22000, "2.0.0", 0x81, 0x7E, !invalidVersion, 0, 1, 0x570A, null, default),
            null, null, null, null)
        {
            AbMergeFacts = new(CompositionAddressSpaceIds.TpAInput,
                [new(CompiledInputVersionKind.TpA, invalidVersion ? null : 0x81, invalidVersion ? null : 0)])
            {
                EventBufferFormat = hasFormat
                    ? new(0x97, "desay", "Desay", 1, new string('a', 64), "primary",
                        new(CompositionAddressSpaceIds.TpAInput, new ByteRange(0x22200, 0x100)),
                        new FirmwareArtifactPayload(CompositionAddressSpaceIds.TpAInput, new byte[0x37000]).Identity)
                    : null,
            },
        };
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FirmwareInspectionProjection.ApplyFirmwareFacts(slot, inspection, text);
        Assert.Equal(["TPA Version", "PID", "Common FW Version"],
            slot.FirmwareFacts.Take(3).Select(static fact => fact.Label));
        Assert.Equal([invalidVersion ? text.FirmwareSlotUnknownValueLabel : "T81-00", "0x570A", "2.0.0"],
            slot.FirmwareFacts.Take(3).Select(static fact => fact.Value));
        if (hasFormat)
        {
            FirmwareSlotFactViewModel format = Assert.Single(slot.PrimaryFirmwareFacts,
                fact => fact.Label == text.EventBufferVersionLabel);
            Assert.Equal("Auto Desay (0x97)", format.Value);
        }
        _ = Assert.Single(slot.AdditionalFirmwareFacts, static fact => fact.Label == "IC Count");
        _ = Assert.Single(slot.AdditionalFirmwareFacts);
        Assert.Equal(hasFormat ? 4 : 3, slot.PrimaryFirmwareFacts.Count);
    }

    internal static FirmwareSlotViewModel CreateSlot(
        ShellLanguage language, params CompiledInputVersionObservation[] versions)
    {
        var slot = new FirmwareSlotViewModel(CompositionAddressSpaceIds.DpAbInput,
            "DP_AB BIN", "Complete two-bank DP container.", FirmwareSlotKind.Dp)
        {
            FilePath = @"C:\firmware\NT51929_initial code_TM149_2344x880_D06_20260610.bin",
        };
        ShellTextResources text = ShellTextResources.For(language);
        slot.ApplyExperienceText(text);
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Valid, "Verified");
        FirmwareInspectionProjection.ApplyFirmwareFacts(slot,
            new FirmwareInspectionSnapshot(null, null, null, null, null, null)
            { AbMergeFacts = new(CompositionAddressSpaceIds.DpAbInput, versions) }, text);
        return slot;
    }
}
