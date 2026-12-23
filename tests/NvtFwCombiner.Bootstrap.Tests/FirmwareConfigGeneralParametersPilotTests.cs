using System.Buffers.Binary;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Headless evidence for the one canonical FirmwareConfig General Parameters
/// definition and its NT51927/NT51928 TP-metadata pilot.
/// </summary>
public sealed class FirmwareConfigGeneralParametersPilotTests
{
    private const int TpLength = 217088;
    private const int BackupStart = 0x1000;
    private const int MarkerStart = BackupStart + 0xFFC;

    /// <summary>Every Standard family supplies the same canonical TP display fact.</summary>
    [Theory]
    [InlineData("NT51917", 0)]
    [InlineData("NT51917", 0xA3)]
    [InlineData("NT51917", 0x7F)]
    [InlineData("NT51919", 0)]
    [InlineData("NT51919", 0xA3)]
    [InlineData("NT51919", 0x7F)]
    [InlineData("NT51923", 0)]
    [InlineData("NT51923", 0xA3)]
    [InlineData("NT51923", 0x7F)]
    [InlineData("NT51926", 0)]
    [InlineData("NT51926", 0xA3)]
    [InlineData("NT51926", 0x7F)]
    [InlineData("NT51927", 0)]
    [InlineData("NT51927", 0xA3)]
    [InlineData("NT51927", 0x7F)]
    [InlineData("NT51928", 0)]
    [InlineData("NT51928", 0xA3)]
    [InlineData("NT51928", 0x7F)]
    [InlineData("NT51929", 0)]
    [InlineData("NT51929", 0xA3)]
    [InlineData("NT51929", 0x7F)]
    [InlineData("NT51932", 0)]
    [InlineData("NT51932", 0xA3)]
    [InlineData("NT51932", 0x7F)]
    [InlineData("NT51950", 0)]
    [InlineData("NT51950", 0xA3)]
    [InlineData("NT51950", 0x7F)]
    [InlineData("NT51951", 0)]
    [InlineData("NT51951", 0xA3)]
    [InlineData("NT51951", 0x7F)]
    public void CommonEventBufferSupplyIsIndependentOfIcFieldLists(string icId, byte value)
    {
        // NT51950/NT51951 declare the Backup only at the NVT end flag [0x36FFC, 0x37000) (ADR 0076).
        int start = icId is "NT51950" or "NT51951" ? 0x36000 : 0x10000;
        byte[] dp = new byte[0x40000];
        dp[0] = 0x13;
        Assert.True(BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(icId, dp,
            ["dp-input", "tp-input"], out _, out ResolvedCapability? capability, out IReadOnlyList<CompositionIssue> issues),
            string.Join(" | ", issues.Select(static issue => issue.Message)));
        Assert.NotNull(capability);
        MetadataPlanEntry entry = capability.MetadataPlan.Entries.Single(static item =>
            item.Definition.StructureDefinition.StructureId == "firmware-config-general-parameters").Definition;
        ResolvedMetadataPlan plan = new MetadataPlanDefinition([entry], capability.MetadataPlan.Definition.SourceIdentity)
            .Resolve(capability.ResolutionToken);
        byte[] original = CreateValidTp();
        byte[] image = new byte[entry.ImageMap.CapacityBytes];
        original.AsSpan(BackupStart, 0x1000).CopyTo(image.AsSpan(start));
        image[start + 0x0C] = value;
        FirmwareMapResolutionInputs inputs = entry.CreateSourceInputs(image);
        FirmwareMetadataStructureResolution resolution = entry.ResolveStructure(inputs);
        Assert.True(resolution.Resolved is not null, $"{icId}: {resolution.Failure}");
        Assert.Equal(value, FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(
            plan, image, start)?.EventBufferFormatVersion);

        FirmwareNvtEndFlagResolution flag = capability.CompiledComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution;
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, flag, out FirmwareConfigMetadata expected, out int count));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, flag, plan,
            out FirmwareConfigMetadata actual, out int markers, out FirmwareConfigGeneralParametersFacts? facts));
        Assert.Equal(count, markers);
        Assert.Equal(expected, actual);
        Assert.Equal(start, actual.StructureStart);
        Assert.Equal(value, facts?.EventBufferFormatVersion);
    }

    /// <summary>The reported NT51926 screenshot input publishes Event Buffer through the real inspection path.</summary>
    [Fact]
    public void Nt51926CanonicalTpSnapshotIncludesCommonEventBuffer()
    {
        string folder = RepositoryPaths.FromTestData(
            "golden/canonical/NT51926/standard-merge/gen-flash/topology-unscoped/nt51926-gen-flash/inputs");
        byte[] tp = File.ReadAllBytes(Path.Combine(folder, "nt51926-tp-input.bin"));
        byte[] dp = File.ReadAllBytes(Path.Combine(folder, "nt51926-dp-input.bin"));
        IReadOnlyList<FirmwareInspectionSnapshotResult> results = BuiltInFirmwareInspection.InspectFirmwareBatch(
            BootstrapTestHost.Canonical, "NT51926", FirmwareInspectionWorkflow.StandardMerge,
            [new("tp", "tp.bin", AddressSpaceId: CompositionAddressSpaceIds.TpInput),
                new("dp", "dp.bin", AddressSpaceId: CompositionAddressSpaceIds.DpInput)],
            path => path == "tp.bin" ? tp : dp);
        Assert.Equal((byte)0x82, results.Single(static item => item.InspectionId == "tp")
            .Inspection.StandardEventBufferFormatVersion);
        Assert.Null(results.Single(static item => item.InspectionId == "dp")
            .Inspection.StandardEventBufferFormatVersion);
    }

    /// <summary>A real partial-family AB Base has display metadata without manufacturing Standard inputs.</summary>
    [Fact]
    public void Nt51950AbBaseSuppliesBothEventBufferValues()
    {
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(
            "ab-merge", "NT51950", "expected-output", "boe-d82t80"));
        FirmwareInspectionSnapshot inspection = Assert.Single(BuiltInFirmwareInspection.InspectFirmwareBatch(
            BootstrapTestHost.Canonical, "NT51950", FirmwareInspectionWorkflow.CtrlRamReplace,
            [new("base", "base.bin", CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)], _ => reference)).Inspection;
        Assert.Equal(CtrlRamBaseKind.AbFlash, inspection.CtrlRamBaseInspection!.Kind);
        Assert.Equal(2, inspection.CtrlRamBaseInspection.Banks.Count);
        foreach (CtrlRamBaseBankInspection bank in inspection.CtrlRamBaseInspection.Banks)
        {
            int fieldAddress = checked((int)(bank.Range.Start + bank.FirmwareConfig!.FirmwareConfigBackupStart + 0x0C));
            GoldenAssert.AssertValueEqualsGolden(reference[fieldAddress], bank.EventBufferFormatVersion);
            byte[] bankBytes = reference.AsSpan(checked((int)bank.Range.Start), checked((int)bank.Range.Length)).ToArray();
            ResolvedMetadataPlan plan = Assert.IsType<ResolvedMetadataPlan>(BootstrapTestHost.Canonical.Catalog
                .ResolveFullImageMetadataPlan("NT51950", bankBytes.Length).MetadataPlan);
            long start = bank.FirmwareConfig.FirmwareConfigBackupStart;
            Assert.Null(FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(plan, bankBytes, start + 1));
            Assert.Null(FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(plan, bankBytes.AsMemory(0, bankBytes.Length - 1), start));
            // A marker outside the layout-declared end flag is neither counted nor rejected (ADR 0076) ...
            WriteMarker(bankBytes, 0xB000);
            Assert.Equal(bank.EventBufferFormatVersion, FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(
                plan, bankBytes, start)?.EventBufferFormatVersion);
            // ... and it cannot replace a missing end flag.
            bankBytes.AsSpan(checked((int)start + 0xFFC), 4).Clear();
            Assert.Null(FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(plan, bankBytes, start));
        }
    }

    /// <summary>Standard TP and Base carry one typed observation; DP has no TP Event Buffer fact.</summary>
    [Theory]
    [InlineData("NT51927")]
    [InlineData("NT51928")]
    public void StandardTpAndBaseSnapshotsCarrySelectedEventBuffer(string icId)
    {
        byte[] tp = CreateValidTp();
        tp[BackupStart + 0x0C] = 0xA3;
        FirmwareInspectionSnapshotInput[] tpInput = icId == "NT51928"
            ? [new("dp", "dp.bin", AddressSpaceId: CompositionAddressSpaceIds.DpInput),
                new("tp", "tp.bin", AddressSpaceId: CompositionAddressSpaceIds.TpInput)]
            : [new("tp", "tp.bin", AddressSpaceId: CompositionAddressSpaceIds.TpInput)];
        IReadOnlyList<FirmwareInspectionSnapshotResult> standardResults =
            BuiltInFirmwareInspection.InspectFirmwareBatch(BootstrapTestHost.Canonical, icId, FirmwareInspectionWorkflow.StandardMerge,
                tpInput, path => path == "dp.bin" ? new byte[0x40000] : tp);
        FirmwareInspectionSnapshot standard = standardResults.Single(static result =>
            result.InspectionId == "tp").Inspection;
        Assert.Equal((byte)0xA3, standard.StandardEventBufferFormatVersion);

        FirmwareInspectionSnapshot reference = Assert.Single(
            BuiltInFirmwareInspection.InspectFirmwareBatch(BootstrapTestHost.Canonical, icId, FirmwareInspectionWorkflow.CtrlRamReplace,
                [new("base", "base.bin", CtrlRamRequest: new CtrlRamInspectionRequest(
                    IcNumberSelectionTokens.SingleChip),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => tp)).Inspection;
        CtrlRamBaseInspection baseInspection = Assert.IsType<CtrlRamBaseInspection>(
            reference.CtrlRamBaseInspection);
        Assert.Equal(CtrlRamBaseKind.StandardTp, baseInspection.Kind);
        // Agreement across all declared maps retains only a canonical field shared by every current candidate.
        Assert.Equal((byte)0xA3, reference.StandardEventBufferFormatVersion);
        Assert.Equal(reference.FileStamp, baseInspection.ReferenceStamp);

        byte[] fullReference = new byte[icId == "NT51927" ? 0x40000 : 0x80000];
        tp.CopyTo(fullReference, 0);
        FirmwareInspectionSnapshot exactReference = Assert.Single(
            BuiltInFirmwareInspection.InspectFirmwareBatch(BootstrapTestHost.Canonical, icId, FirmwareInspectionWorkflow.CtrlRamReplace,
                [new("base", "base.bin", CtrlRamRequest: new CtrlRamInspectionRequest(
                    IcNumberSelectionTokens.SingleChip),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => fullReference)).Inspection;
        Assert.Equal((byte)0xA3, exactReference.StandardEventBufferFormatVersion);
    }

    /// <summary>A captured Base fact cannot be carried into another file or catalog publication.</summary>
    [Fact]
    public void StandardBaseEventBufferRejectsChangedStampOrPublication()
    {
        var host = new IsolatedBootstrapTestHost();
        byte[] tp = CreateValidTp();
        tp[BackupStart + 0x0C] = 0xA3;
        FirmwareInspectionSnapshot captured = Assert.Single(
            BuiltInFirmwareInspection.InspectFirmwareBatch(host.Canonical, "NT51927", FirmwareInspectionWorkflow.CtrlRamReplace,
                [new("base", "base.bin", CtrlRamRequest: new CtrlRamInspectionRequest(
                    IcNumberSelectionTokens.SingleChip),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase)],
                _ => tp)).Inspection;
        CtrlRamBaseInspection baseInspection = Assert.IsType<CtrlRamBaseInspection>(
            captured.CtrlRamBaseInspection);
        Assert.Equal((byte)0xA3, captured.StandardEventBufferFormatVersion);

        byte[] changed = (byte[])tp.Clone();
        changed[BackupStart + 0x0C] = 0;
        FirmwareInspectionSnapshot changedFile = BuiltInFirmwareInspection.InspectFirmware(
            host.Canonical.FirmwareInspection, "NT51927", "base.bin", null,
            new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip), _ => changed,
            baseInspection: baseInspection);
        Assert.Null(changedFile.StandardEventBufferFormatVersion);

        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        FirmwareInspectionSnapshot changedPublication = BuiltInFirmwareInspection.InspectFirmware(
            host.Canonical.FirmwareInspection, "NT51927", "base.bin", null,
            new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip), _ => tp,
            baseInspection: baseInspection);
        Assert.Null(changedPublication.StandardEventBufferFormatVersion);
    }

    private static byte[] CreateValidTp()
    {
        byte[] tp = new byte[TpLength];
        Span<byte> config = tp.AsSpan(BackupStart, 0x29);
        config[0] = 0x42;
        config[1] = 0xBD;
        config[2] = 18;
        config[3] = 32;
        BinaryPrimitives.WriteUInt16LittleEndian(config[4..], 1920);
        BinaryPrimitives.WriteUInt16LittleEndian(config[6..], 1080);
        config[8] = 4;
        config[9] = 10;
        config[10] = 2;
        config[11] = 0x10;
        config[12] = 1;
        config[13] = 5;
        config[14] = 6;
        config[15] = 20;
        config[16] = 34;
        config[17] = 7;
        BinaryPrimitives.WriteUInt16LittleEndian(config[18..], 4096);
        BinaryPrimitives.WriteUInt16LittleEndian(config[20..], 2560);
        config[22] = 1;
        config[23] = 3;
        config[24] = 1;
        config[25] = 8;
        config[26] = 2;
        config[27] = 5;
        config[28] = 9;
        config[29] = 0x11;
        config[30] = 0x22;
        config[31] = 0x33;
        config[32] = 0x44;
        config[33] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(config[34..], 0x0927);
        config[36] = 4;
        config[37] = 5;
        config[38] = 6;
        config[39] = 0x12;
        config[40] = 0x34;
        WriteMarker(tp, MarkerStart);
        return tp;
    }

    private static void WriteMarker(Span<byte> bytes, int start)
    {
        bytes[start] = 0x00;
        bytes[start + 1] = (byte)'N';
        bytes[start + 2] = (byte)'V';
        bytes[start + 3] = (byte)'T';
    }
}
