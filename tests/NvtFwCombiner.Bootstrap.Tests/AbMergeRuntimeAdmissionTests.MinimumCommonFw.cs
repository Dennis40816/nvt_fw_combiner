// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Verifies that AB Merge does not consume the CtrlRAM Common FW floor.</summary>
public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>Both readable TP banks below the floor retain real AB session admission.</summary>
    [Theory]
    [InlineData("NT51919", 0x80000, 0x40000, null)]
    [InlineData("NT51929", 0x80000, 0x40000, null)]
    [InlineData("NT51932", 0x80000, 0x40000, null)]
    [InlineData("NT51950", 0x80000, 0x37000, "single")]
    [InlineData("NT51951", 0x100000, 0x37000, null)]
    public async Task CommonFwBelowIcMinimumDoesNotBlockAbMerge(
        string icId, int dpLength, int tpLength, string? topology)
    {
        ArgumentNullException.ThrowIfNull(icId);

        using TempWorkspace workspace = TempWorkspace.Create("ab-minimum-common-fw");
        CompositionHostServices host = await CreateFormatTestHostAsync(workspace);
        byte[] tpA = CreateFormatTpImage(0x81, 0);
        byte[] tpB = CreateFormatTpImage(0x82, 1);
        Array.Resize(ref tpA, tpLength);
        Array.Resize(ref tpB, tpLength);
        FirmwareInspectionTestSupport.SetCommonFwVersion(tpA, TpBackupStart, 1, 255, 255);
        FirmwareInspectionTestSupport.SetCommonFwVersion(tpB, TpBackupStart, 1, 255, 255);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, tpA, out FirmwareConfigMetadata a));
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, tpB, out FirmwareConfigMetadata b));
        Assert.Equal("1.255.255", a.CommonFwVersion);
        Assert.Equal("1.255.255", b.CommonFwVersion);

        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), icId, topology,
            [new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.DpAbInput, "dp.bin", new byte[dpLength]),
             new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.TpAInput, "a.bin", tpA),
             new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.TpBInput, "b.bin", tpB)],
            AbMergeDpMode.Normal, TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join(", ", prepared.Issues.Select(static issue => issue.Code)));
        Assert.Empty(prepared.Issues);
        Assert.NotNull(prepared.Snapshot);
    }
}
