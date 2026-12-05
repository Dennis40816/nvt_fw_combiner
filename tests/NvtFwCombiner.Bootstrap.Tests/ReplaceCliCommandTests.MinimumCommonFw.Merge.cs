// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Verifies that Standard Merge does not consume the CtrlRAM Common FW floor.</summary>
/// <summary>Common FW minimum regression coverage through existing owners.</summary>
public sealed partial class ReplaceCliCommandTests
{
    /// <summary>A readable TP version below the floor retains real Standard session admission.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void CommonFwBelowIcMinimumDoesNotBlockStandardMerge(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);

        byte[] tp = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 1, 255, 255);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, tp, out FirmwareConfigMetadata backup));
        Assert.Equal("1.255.255", backup.CommonFwVersion);
        tp[checked((int)backup.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 1;

        CompiledAuthoringSessionPreparation prepared = BootstrapTestHost.Services.StandardMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.StandardMerge), icId,
            [new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.DpInput, "dp.bin", new byte[0x40000]),
             new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.TpInput, "tp.bin", tp)]);

        Assert.True(prepared.Succeeded, string.Join(", ", prepared.Issues.Select(static issue => issue.Code)));
        Assert.Empty(prepared.Issues);
        Assert.NotNull(prepared.Snapshot);
    }
}
