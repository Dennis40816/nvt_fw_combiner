using System.Buffers.Binary;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// NT51928BT AB Merge candidate for a 512 KiB DP AB image: declared ranges checked with synthetic inputs.
/// This is range evidence only; it claims no byte parity with a real release image.
/// </summary>
public sealed class Nt51928BtAbMergeTests
{
    private const string Ic = "NT51928BT";
    private const int BankLength = 0x40000;
    private const int TpStart = 0x0D000;
    private const int TpEndExclusive = 0x3F000;
    private const int FirmwareConfigStart = 0x25200;
    private const int BackupStart = 0x3A000;
    private const int DiffOffset = 0x120;
    private static readonly TopologySelection OneIc = new(1, "1 IC", TopologySelectionSource.Requested, "test");

    /// <summary>
    /// Only the B bank TP Diff word and the three B header words differ from the plain overlay of DP, TPA and TPB.
    /// The Diff word moves by one bank length. The header words are the only bytes the Combiner may write.
    /// </summary>
    [Fact]
    public async Task OnlyTheDiffWordAndTheThreeBHeaderWordsDifferFromTheOverlayAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-ab-merge");
        byte[] dp = Pattern(2 * BankLength, 0x11);
        byte[] tpA = Tp(chips: 1, seed: 0x5A, diff: 0x00010000);
        byte[] tpB = Tp(chips: 1, seed: 0x3C, diff: 0x00020000);
        byte[] expected = [.. dp];
        tpA.AsSpan(TpStart, TpEndExclusive - TpStart).CopyTo(expected.AsSpan(TpStart));
        tpB.AsSpan(TpStart, TpEndExclusive - TpStart).CopyTo(expected.AsSpan(BankLength + TpStart));
        BinaryPrimitives.WriteUInt32LittleEndian(
            expected.AsSpan(BankLength + TpStart + DiffOffset), 0x00020000 + BankLength);

        CompositionRunResult result = await AbMergeTestSupport.RunAsync(
            BootstrapTestHost.Services,
            Ic,
            Inputs(workspace, dp, tpA, tpB),
            build: true,
            TestContext.Current.CancellationToken,
            topologySelection: OneIc);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        byte[] actual = result.OutputBytes.ToArray();
        Assert.Equal(2 * BankLength, actual.Length);
        int[] headerWords = [BankLength + TpStart + 0x100, BankLength + TpStart + 0x110, BankLength + TpStart + 0x130];
        for (int index = 0; index < actual.Length; index++)
        {
            bool inHeaderWord = headerWords.Any(start => index >= start && index < start + 4);
            if (!inHeaderWord)
            {
                Assert.True(expected[index] == actual[index], $"Unexpected output byte at 0x{index:X}.");
            }
        }

        Assert.StartsWith("NT51928BT_FlashCode_A_", result.OutputFileName, StringComparison.Ordinal);
    }

    /// <summary>A 2 IC TP is refused: only one IC is declared for this AB route.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task TpWithMoreThanOneIcIsRefusedAsync(int chips)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-ab-merge-chips");
        byte[] dp = Pattern(2 * BankLength, 0x11);

        Exception? refusal = null;
        CompositionRunResult? result = null;
        try
        {
            result = await AbMergeTestSupport.RunAsync(
                BootstrapTestHost.Services,
                Ic,
                Inputs(workspace, dp, Tp(chips, 0x5A, 0x00010000), Tp(chips, 0x3C, 0x00020000)),
                build: true,
                TestContext.Current.CancellationToken,
                topologySelection: OneIc);
        }
        catch (InvalidOperationException exception)
        {
            refusal = exception;
        }

        Assert.True(refusal is not null || result is { Succeeded: false });
    }

    /// <summary>Only a 512 KiB DP AB image is accepted by this route.</summary>
    [Theory]
    [InlineData(BankLength)]
    [InlineData((2 * BankLength) - 1)]
    [InlineData(4 * BankLength)]
    public async Task DpAbImageOfAnotherLengthIsRefusedAsync(int dpLength)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-ab-merge-length");

        Exception? refusal = null;
        CompositionRunResult? result = null;
        try
        {
            result = await AbMergeTestSupport.RunAsync(
                BootstrapTestHost.Services,
                Ic,
                Inputs(workspace, Pattern(dpLength, 0x11), Tp(1, 0x5A, 0x00010000), Tp(1, 0x3C, 0x00020000)),
                build: true,
                TestContext.Current.CancellationToken,
                topologySelection: OneIc);
        }
        catch (InvalidOperationException exception)
        {
            refusal = exception;
        }

        Assert.True(refusal is not null || result is { Succeeded: false });
    }

    /// <summary>The route offers the A FlashCode as an additional delivery: the whole A bank, no LDC in this layout.</summary>
    [Fact]
    public async Task AFlashCodeIsOfferedAsTheWholeABankAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-ab-merge-a-flashcode");

        CompositionOutputPreparation prepared = await AbMergeTestSupport.PrepareOutputAsync(
            BootstrapTestHost.Services,
            Ic,
            Inputs(workspace, Pattern(2 * BankLength, 0x11), Tp(1, 0x5A, 0x00010000), Tp(1, 0x3C, 0x00020000)),
            TestContext.Current.CancellationToken,
            topologySelection: OneIc);

        CompositionAdditionalDeliveryPlan offer = Assert.Single(prepared.AdditionalDeliveries);
        Assert.Equal(CompiledAdditionalDelivery.AbAFlashCodeKind, offer.DeliveryKind);
        Assert.Equal(new ByteRange(0, BankLength), offer.SourceRange);
    }

    /// <summary>The AB route is one unverified candidate, next to the three Standard Merge candidates.</summary>
    [Fact]
    public void TheAbMergeRouteIsAnUnverifiedCandidate()
    {
        CanonicalCapabilityCatalogSnapshot snapshot = BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot();

        ResolvedCapabilityRoute route = Assert.Single(snapshot.DynamicRoutes,
            static candidate => candidate.Identity.IcId == Ic && candidate.Identity.WorkflowId == ExperienceIds.AbMerge);
        Assert.Equal(CapabilityAuthoringAvailability.Available, route.Authoring.Value);
        Assert.Equal(CapabilityPublicationStatus.Candidate, route.Publication.Value);
        Assert.Equal(CapabilityEvidenceStatus.ContractOnly, route.Evidence.Value);
    }

    private static Dictionary<string, string> Inputs(TempWorkspace workspace, byte[] dp, byte[] tpA, byte[] tpB)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = workspace.Write("dp.bin", dp),
            [CompositionAddressSpaceIds.TpAInput] = workspace.Write("tp-a.bin", tpA),
            [CompositionAddressSpaceIds.TpBInput] = workspace.Write("tp-b.bin", tpB),
        };
    }

    /// <summary>A TP image whose Backup and main FWConfig report the given IC Count, with a small Diff address.</summary>
    private static byte[] Tp(int chips, int seed, uint diff)
    {
        byte[] tp = Pattern(TpEndExclusive, seed);
        tp[BackupStart + FirmwareConfigLayout.FirmwareVersionOffset] = 0x56;
        tp[BackupStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~0x56);
        tp[BackupStart + FirmwareConfigLayout.ChipNumberOffset] = (byte)chips;
        "\0NVT"u8.CopyTo(tp.AsSpan(BackupStart + 0xFFC));
        tp[FirmwareConfigStart + FirmwareConfigLayout.FirmwareVersionOffset] = 0x12;
        tp[FirmwareConfigStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~0x12);
        tp[FirmwareConfigStart + FirmwareConfigLayout.FirmwareSubVersionOffset] = 0x34;
        tp[FirmwareConfigStart + FirmwareConfigLayout.ChipNumberOffset] = (byte)chips;
        BinaryPrimitives.WriteUInt32LittleEndian(tp.AsSpan(TpStart + DiffOffset), diff);
        return tp;
    }

    private static byte[] Pattern(int length, int seed)
    {
        byte[] bytes = new byte[length];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)((index % 251) ^ seed);
        }

        return bytes;
    }
}
