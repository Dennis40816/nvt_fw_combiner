using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>TP SVN card facts follow owner decisions 34, 36 and 40 without restyling other facts.</summary>
public sealed class TpSvnFactPresentationTests
{
    private static readonly FirmwareConfigMetadataSnapshot Metadata =
        new(0x22000, "2.0.0", 0x80, 0x7F, true, 0, 1, 0x4E01, null, default);

    /// <summary>Golden-derived stamps decode into the owner tooltip lines and the single owner anomaly.</summary>
    [Theory]
    [InlineData(new byte[] { 0xC0, 0x19, 0x49, 0x14 }, "C0 19 49 14", "LOCAL_BUILD, DIFF_EXIST", "194914", null)]
    [InlineData(new byte[] { 0x60, 0x18, 0x31, 0x51 }, "60 18 31 51", "DIFF_EXIST, NO_SVN_RECORD", "183151", null)]
    [InlineData(new byte[] { 0xC3, 0x80, 0x13, 0x30 }, "C3 80 13 30", "LOCAL_BUILD, DIFF_EXIST", "801330",
        "The TP SVN stamp contains undefined flag bits\ninput.bin · Undefined bits 0x03\nGenerate the TP BIN again with a valid SVN stamp.")]
    [InlineData(new byte[] { 0x00, 0x00, 0x00, 0x00 }, "00 00 00 00", "none", "000000",
        "The TP SVN stamp is missing.\ninput.bin · All four stamp bytes are 00.\nGenerate the TP BIN again with a valid SVN stamp.")]
    [InlineData(new byte[] { 0xC2, 0x1A, 0x2B, 0x3C }, "C2 1A 2B 3C", "LOCAL_BUILD, DIFF_EXIST", "not BCD",
        "The TP SVN stamp contains undefined flag bits\ninput.bin · Undefined bits 0x02\nGenerate the TP BIN again with a valid SVN stamp.")]
    public void StandardTpCardShowsRawBytesAndAnAlwaysPresentNote(
        byte[] raw, string value, string flags, string revision, string? warning)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        var inspection = new FirmwareInspectionSnapshot(null, Metadata, null, null, null, null)
        {
            StandardEventBufferFormatVersion = 0x82,
            StandardTpSvn = Stamp(raw),
        };

        IReadOnlyList<FirmwareSlotFactViewModel> facts = UiCompositionRunner.GetFirmwareSlotFacts(inspection, text: text, fileName: "input.bin");

        Assert.Equal(["TP Version", "PID", "Common FW Version", "IC Count", text.EventBufferVersionLabel, "TP SVN"],
            facts.Select(static fact => fact.Label));
        FirmwareSlotFactViewModel svn = facts[^1];
        Assert.Equal(value, svn.Value);
        Assert.True(svn.IsPrimary);
        Assert.Equal(FirmwareSlotFactState.Ordinary, svn.State);
        Assert.False(svn.HasStateIcon);
        FirmwareSlotFactNote note = Assert.IsType<FirmwareSlotFactNote>(svn.Note);
        FirmwareSlotFactNoteRow[] expectedRows =
            [new("Flags:", flags), new("Revision:", revision)];
        FirmwareSlotFactNoteWarning[] expectedWarnings = warning is null ? [] : [new(warning)];
        Assert.Equal(expectedRows, note.Rows);
        Assert.Equal(expectedWarnings, note.Warnings);
        Assert.Equal(warning is null ? FirmwareSlotFactNoteKind.Info : FirmwareSlotFactNoteKind.Warning, note.Kind);
        Assert.Equal(warning is null ? FirmwareSlotFactViewModel.InfoIconPathData : FirmwareSlotFactViewModel.WarningIconPathData,
            svn.NoteIconPathData);
        Assert.Contains($"Flags: {flags}.", svn.StateAutomationText, StringComparison.Ordinal);
        Assert.Contains($"Revision: {revision}.", svn.StateAutomationText, StringComparison.Ordinal);
    }

    /// <summary>Only the two warnings carry owner zh-TW text; the tooltip terms stay verbatim.</summary>
    [Fact]
    public void ChineseWarningsUseOwnerTextAndKeepTooltipTerms()
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        FirmwareSlotFactNote undefined = UiCompositionRunner.CreateTpSvnFact(Stamp([0xC3, 0x80, 0x13, 0x30]), text, fileName: "input.bin").Note!;
        FirmwareSlotFactNote unstamped = UiCompositionRunner.CreateTpSvnFact(Stamp([0, 0, 0, 0]), text, fileName: "input.bin").Note!;

        Assert.Equal("TP SVN 戳記含有未定義的旗標位元\ninput.bin · 未定義的位元 0x03\n請重新產生具有有效 SVN 戳記的 TP BIN。", Assert.Single(undefined.Warnings).Text);
        Assert.Equal("TP SVN 戳記尚未寫入。\ninput.bin · 四個戳記位元組皆為 00。\n請重新產生具有有效 SVN 戳記的 TP BIN。", Assert.Single(unstamped.Warnings).Text);
        Assert.Equal(["Flags:", "Revision:"], undefined.Rows.Select(static row => row.Label));
        Assert.Equal("none", unstamped.Rows[0].Value);
    }

    /// <summary>
    /// Review F-1: a parsed stamp is shown whenever the observation exists, even when FWConfig is missing or its
    /// version bar is invalid; the other facts keep their existing FWConfig conditions and readiness is unchanged.
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TpSvnIsShownIndependentlyOfFwConfig(bool isBase, bool invalidVersionBar)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        FirmwareConfigMetadataSnapshot? metadata = invalidVersionBar
            ? Metadata with { FirmwareVersionBar = 0x00, IsFirmwareVersionBarValid = false }
            : null;
        var inspection = new FirmwareInspectionSnapshot(null, metadata, null, null, null, null)
        {
            StandardTpSvn = Stamp([0x00, 0x00, 0x00, 0x00]),
        };
        var slot = new FirmwareSlotViewModel(isBase ? "replace-base" : "tp", isBase ? "Base" : "TP BIN", "input",
            isBase ? FirmwareSlotKind.Base : FirmwareSlotKind.Tp)
        {
            FilePath = @"C:\firmware\input.bin",
        };
        slot.SetInputInspection(FirmwareInputInspectionSeverity.Valid, "Verified");

        FirmwareInspectionProjection.ApplyFirmwareFacts(slot, inspection, text);

        string[] expected = isBase && invalidVersionBar
            ? ["TP Version", "PID", "Common FW Version", "IC Count", "TP SVN"]
            : ["TP SVN"];
        Assert.Equal(expected, slot.FirmwareFacts.Select(static fact => fact.Label));
        Assert.Equal(isBase && invalidVersionBar
            ? "The TP version does not match its complement.\ninput.bin\nCheck that this is the intended BIN." : null,
            slot.FirmwareFacts.FirstOrDefault(static fact => fact.Label == "TP Version")?.StateDetail);
        FirmwareSlotFactViewModel svn = Assert.Single(slot.PrimaryFirmwareFacts, static fact => fact.Label == "TP SVN");
        Assert.Equal(FirmwareSlotFactNoteKind.Warning, svn.Note!.Kind);
        Assert.Equal(FirmwareSlotFactState.Ordinary, svn.State);
        Assert.Equal(FirmwareInputInspectionSeverity.Valid, slot.InputInspectionSeverity);
        Assert.Equal(FirmwareSlotSemanticState.Verified, slot.SemanticState);
    }

    /// <summary>An AB Reference shows each bank code's stamp after Event Buffer Version (A)/(B).</summary>
    [Theory]
    [InlineData(false, "The TP SVN stamp is missing.\ninput.bin · All four stamp bytes are 00.\nGenerate the TP BIN again with a valid SVN stamp.")]
    [InlineData(true, "TP SVN 戳記尚未寫入。\ninput.bin · 四個戳記位元組皆為 00。\n請重新產生具有有效 SVN 戳記的 TP BIN。")]
    public void AbReferenceShowsBothBankStampsAfterEventBuffer(bool chinese, string warning)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CtrlRamBaseBankInspection[] banks =
        [
            new("a-bank", new ByteRange(0, 0x40000), Metadata, new(CompiledInputVersionKind.TpA, 0x80, 0),
                null, 0x84, [], Stamp([0xC0, 0x19, 0x49, 0x14])),
            new("b-bank", new ByteRange(0x40000, 0x40000), Metadata, new(CompiledInputVersionKind.TpB, 0x80, 0),
                null, 0x84, [], Stamp([0x00, 0x00, 0x00, 0x00])),
        ];
        var inspection = new FirmwareInspectionSnapshot(null, null, null, null, null, null)
        {
            CtrlRamBaseInspection = new(CtrlRamBaseKind.AbFlash, new AbCtrlRamDraftState(AbCtrlRamBankSelection.A),
                banks, [], new ResolutionToken("test-current-publication"), FileStamp.FromBytes([])),
        };

        IReadOnlyList<FirmwareSlotFactViewModel> facts = UiCompositionRunner.GetFirmwareSlotFacts(inspection, true, text, fileName: "input.bin");

        Assert.Equal(
            [$"{text.EventBufferVersionLabel} (A)", $"{text.EventBufferVersionLabel} (B)", "TP SVN (A)", "TP SVN (B)"],
            facts.Where(static fact => fact.IsPrimary).TakeLast(4).Select(static fact => fact.Label));
        FirmwareSlotFactViewModel a = Assert.Single(facts, static fact => fact.Label == "TP SVN (A)");
        FirmwareSlotFactViewModel b = Assert.Single(facts, static fact => fact.Label == "TP SVN (B)");
        Assert.Equal("C0 19 49 14", a.Value);
        Assert.Equal(FirmwareSlotFactNoteKind.Info, a.Note!.Kind);
        Assert.Equal("00 00 00 00", b.Value);
        Assert.Equal(FirmwareSlotFactState.Ordinary, b.State);
        FirmwareSlotFactNote note = Assert.IsType<FirmwareSlotFactNote>(b.Note);
        Assert.Equal(FirmwareSlotFactNoteKind.Warning, note.Kind);
        Assert.Equal(warning, Assert.Single(note.Warnings).Text);
        Assert.Equal([new FirmwareSlotFactNoteRow("Flags:", "none"), new FirmwareSlotFactNoteRow("Revision:", "000000")],
            note.Rows);
        Assert.DoesNotContain(facts, static fact => fact.Label == "TP SVN");
    }

    /// <summary>Decision 40: AB Merge inputs label each stamp with its bank after Event Buffer Version.</summary>
    [Theory]
    [InlineData(false, CompositionAddressSpaceIds.TpAInput, CompiledInputVersionKind.TpA, "TPA Version", "TP SVN (A)")]
    [InlineData(false, CompositionAddressSpaceIds.TpBInput, CompiledInputVersionKind.TpB, "TPB Version", "TP SVN (B)")]
    [InlineData(true, CompositionAddressSpaceIds.TpAInput, CompiledInputVersionKind.TpA, "TPA Version", "TP SVN (A)")]
    [InlineData(true, CompositionAddressSpaceIds.TpBInput, CompiledInputVersionKind.TpB, "TPB Version", "TP SVN (B)")]
    public void AbMergeTpCardShowsItsBankLabeledStampAfterEventBuffer(
        bool chinese, string addressSpaceId, CompiledInputVersionKind versionKind,
        string versionLabel, string svnLabel)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var slot = new FirmwareSlotViewModel(addressSpaceId, "TP BIN", "TP input", FirmwareSlotKind.Tp);
        var inspection = new FirmwareInspectionSnapshot(null, Metadata, null, null, null, null)
        {
            AbMergeFacts = new AbMergeInputFacts(addressSpaceId,
                [new(versionKind, 0x80, 0)])
            {
                TpSvn = Stamp([0xC0, 0x19, 0x49, 0x14]),
            },
            AbCommonEventBufferFormatVersion = 0x84,
        };

        IReadOnlyList<FirmwareSlotFactViewModel> facts = FirmwareInspectionProjection.GetFirmwareFacts(slot, inspection, text);

        Assert.Equal([versionLabel, "PID", "Common FW Version", "IC Count", text.EventBufferVersionLabel, svnLabel],
            facts.Select(static fact => fact.Label));
        FirmwareSlotFactViewModel svn = Assert.Single(facts, fact => fact.Label == svnLabel);
        Assert.True(svn.IsPrimary);
        Assert.Equal("C0 19 49 14", svn.Value);
        Assert.Equal(FirmwareSlotFactNoteKind.Info, svn.Note!.Kind);
    }

    /// <summary>A value note never changes a non-ordinary fact such as the TP Version warning.</summary>
    [Fact]
    public void ValueNoteIsLimitedToOrdinaryFacts()
    {
        var note = new FirmwareSlotFactNote([new("Flags:", "none")], []);

        _ = Assert.Throws<ArgumentException>(() => new FirmwareSlotFactViewModel(
            "TP Version", "T80-00", FirmwareSlotFactState.Warning, "Warning", "Invalid version bar")
        {
            Note = note,
        });
    }

    private static TpSvnObservation Stamp(byte[] raw)
    {
        return new TpSvnObservation("tp-svn", new FirmwareAddressedRange("flash", new ByteRange(0xA024, 4)), raw);
    }
}
