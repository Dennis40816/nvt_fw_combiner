// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Optional displays follow resolved off states across Standard, AB input and AB Base facts.</summary>
public sealed class OptionalFirmwareFactsTests
{
    private static readonly FeatureCatalog Features = new(
    [
        new KeyValuePair<string, ImmutableArray<FeatureDefinition>>("NT51929",
        [
            new("NfcEventBufferNames", "NVT", FeatureScope.Display, ["NT51929"], true,
                ImmutableDictionary<string, bool>.Empty.Add("NT51929", false)),
            new("NfcTpSvnDisplay", "NVT", FeatureScope.Display, ["NT51929"], true,
                ImmutableDictionary<string, bool>.Empty.Add("NT51929", false)),
        ]),
    ]);
    private static readonly FirmwareConfigMetadataSnapshot Metadata =
        new(0x100, "1.0.0", 0x12, 0xED, true, 0x34, 1, 0x1234, null, default);
    private static readonly TpSvnObservation Stamp = new("tp-svn",
        new FirmwareAddressedRange("flash", new ByteRange(0x24, 4)), [0x40, 0x12, 0x34, 0x56]);
    private static readonly FirmwareInspectionSnapshot Inspection = new(null, Metadata, null, null, null, null)
    {
        StandardEventBufferFormatVersion = 0x84,
        StandardTpSvn = Stamp,
    };

    /// <summary>Turning names off retains all Event Buffer bytes and the independent TP SVN display.</summary>
    [Fact]
    public void DisabledEventBufferNamesShowOnlyRawBytes()
    {
        FirmwareInspectionSnapshot inspection = Inspection with
        {
            ShowEventBufferNames = Features.IsEnabled("NT51929", FeatureScope.Display, "NfcEventBufferNames"),
        };

        FirmwareSlotFactViewModel[] facts = AllFacts(inspection);

        Assert.Equal(["0x84", "0x84", "0x84", "0x84"], facts
            .Where(static fact => fact.Label.StartsWith("Event Buffer", StringComparison.Ordinal))
            .Select(static fact => fact.Value));
        Assert.Equal(["40 12 34 56", "40 12 34 56", "40 12 34 56", "40 12 34 56"], facts
            .Where(static fact => fact.Label.StartsWith("TP SVN", StringComparison.Ordinal))
            .Select(static fact => fact.Value));
    }

    /// <summary>Turning TP SVN display off hides every stamp without discarding its observation or Event Buffer names.</summary>
    [Fact]
    public void DisabledTpSvnDisplayHidesAllStampFacts()
    {
        FirmwareInspectionSnapshot inspection = Inspection with
        {
            ShowTpSvn = Features.IsEnabled("NT51929", FeatureScope.Display, "NfcTpSvnDisplay"),
        };

        FirmwareSlotFactViewModel[] facts = AllFacts(inspection);

        Assert.DoesNotContain(facts, static fact => fact.Label.StartsWith("TP SVN", StringComparison.Ordinal));
        Assert.Equal(["Common (0x84)", "Common (0x84)", "Common (0x84)", "Common (0x84)"], facts
            .Where(static fact => fact.Label.StartsWith("Event Buffer", StringComparison.Ordinal))
            .Select(static fact => fact.Value));
        Assert.Same(Stamp, inspection.StandardTpSvn);
    }

    private static FirmwareSlotFactViewModel[] AllFacts(FirmwareInspectionSnapshot inspection)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        FirmwareInspectionSnapshot abInput = inspection with
        {
            StandardEventBufferFormatVersion = null,
            StandardTpSvn = null,
            AbCommonEventBufferFormatVersion = 0x84,
            AbMergeFacts = new AbMergeInputFacts(CompositionAddressSpaceIds.TpAInput,
                [new(CompiledInputVersionKind.TpA, 0x12, 0x34)])
            {
                TpSvn = Stamp,
            },
        };
        FirmwareInspectionSnapshot abBase = inspection with
        {
            CtrlRamBaseInspection = new(CtrlRamBaseKind.AbFlash, new AbCtrlRamDraftState(AbCtrlRamBankSelection.A),
                [new("a-bank", new ByteRange(0, 0x200), Metadata, null, null, 0x84, [], Stamp),
                    new("b-bank", new ByteRange(0x200, 0x200), Metadata, null, null, 0x84, [], Stamp)],
                [], new ResolutionToken("synthetic-feature-display"), FileStamp.FromBytes([])),
        };
        FirmwareSlotViewModel slot = new(CompositionAddressSpaceIds.TpAInput, "TP BIN", "input", FirmwareSlotKind.Tp);
        return
        [
            .. UiCompositionRunner.GetFirmwareSlotFacts(inspection, text: text),
            .. FirmwareInspectionProjection.GetFirmwareFacts(slot, abInput, text),
            .. UiCompositionRunner.GetFirmwareSlotFacts(abBase, includeBaseFacts: true, text: text),
        ];
    }
}
