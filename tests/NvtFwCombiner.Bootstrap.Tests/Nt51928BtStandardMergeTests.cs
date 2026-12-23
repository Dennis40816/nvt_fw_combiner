using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// NT51928BT Standard Merge candidates for 256, 512 and 1024 KiB: declared ranges checked with synthetic inputs.
/// This is range evidence only; it claims no byte parity with a real release image.
/// </summary>
public sealed class Nt51928BtStandardMergeTests
{
    private const string Ic = "NT51928BT";
    private const int FlashLength = 0x40000;
    private const int TpOverlayStart = 0x0D000;
    private const int TpOverlayEndExclusive = 0x3F000;
    private const int FirmwareConfigStart = 0x25200;

    /// <summary>The DP image is the base and only TP bytes in [0x0D000, 0x3F000) replace it.</summary>
    [Theory]
    [InlineData(FlashLength, TpOverlayEndExclusive)]
    [InlineData(FlashLength, FlashLength)]
    [InlineData(FlashLength, FlashLength + 0x1000)]
    [InlineData(0x80000, TpOverlayEndExclusive)]
    [InlineData(0x100000, TpOverlayEndExclusive)]
    public async Task TpOverlaysOnlyTheDeclaredRange(int dpLength, int tpLength)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-standard-merge");
        byte[] dp = Dp(dpLength);
        byte[] tp = Tp(tpLength);
        byte[] expected = [.. dp];
        tp.AsSpan(TpOverlayStart, TpOverlayEndExclusive - TpOverlayStart)
            .CopyTo(expected.AsSpan(TpOverlayStart));

        CompositionRunResult result = await RunAsync(workspace, dp, tp);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(expected, result.OutputBytes.ToArray());
        // Today, TP bytes from the overlay end onward are not read: the report records them as ignored and no
        // issue names them, although the layout says coverage-warning. The output keeps the DP length.
        Assert.Equal(dpLength, result.OutputBytes.Length);
        InputArtifactSummary tpSummary = Assert.Single(result.Report.Inputs,
            static input => input.AddressSpaceId == CompositionAddressSpaceIds.TpInput);
        Assert.Equal(tpLength - TpOverlayEndExclusive, tpSummary.ExecutionSnapshot?.IgnoredTrailingBytes ?? 0);
        // A searched end flag is read evidence only, so the shared reader reports it and grants no write.
        Assert.Equal(["firmware-config.end-flag-fallback", "output-naming.metadata-unknown"],
            result.Report.Issues.Select(static issue => issue.Code).Order(StringComparer.Ordinal));
        Assert.StartsWith("NT51928BT_FlashCode_DxxxxT1234_", result.OutputFileName, StringComparison.Ordinal);
        Assert.EndsWith("_UNVERIFIED.bin", result.OutputFileName, StringComparison.Ordinal);
    }

    /// <summary>Only a 256, 512 or 1024 KiB DP image is accepted, and a TP input must reach the end of the overlay.</summary>
    [Theory]
    [InlineData(FlashLength - 1, TpOverlayEndExclusive)]
    [InlineData(FlashLength + 1, TpOverlayEndExclusive)]
    [InlineData(0xC0000, TpOverlayEndExclusive)]
    [InlineData(0x100001, TpOverlayEndExclusive)]
    [InlineData(FlashLength, TpOverlayEndExclusive - 1)]
    public async Task InputOutsideTheDeclaredLengthIsRefused(int dpLength, int tpLength)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-standard-merge-length");

        Exception? refusal = null;
        CompositionRunResult? result = null;
        try
        {
            result = await RunAsync(workspace, Dp(dpLength), Tp(tpLength));
        }
        catch (InvalidOperationException exception)
        {
            refusal = exception;
        }

        Assert.True(refusal is not null || result is { Succeeded: false });
    }

    /// <summary>The map follows the DP payload length, so a DP footer neither refuses the input nor reaches the output.</summary>
    [Theory]
    [InlineData(FlashLength)]
    [InlineData(0x80000)]
    [InlineData(0x100000)]
    public async Task DpFooterIsSplitBeforeTheMapIsChosen(int dpLength)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-standard-merge-footer");
        byte[] dp = Dp(dpLength);
        byte[] tp = Tp(TpOverlayEndExclusive);
        byte[] expected = [.. dp];
        tp.AsSpan(TpOverlayStart).CopyTo(expected.AsSpan(TpOverlayStart));

        CompositionRunResult result = await RunAsync(workspace, ChecksumFooter.AppendTo(dp), tp);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }

    /// <summary>The TP range replaces whatever the DP image holds there, a blank TP byte included.</summary>
    [Theory]
    [InlineData(TpOverlayStart)]
    [InlineData(TpOverlayEndExclusive - 1)]
    public async Task TpReplacesDpBytesInsideTheTpRange(int offset)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-standard-merge-replace");
        byte[] dp = Dp(FlashLength);
        byte[] tp = Tp(TpOverlayEndExclusive);
        tp[offset] = 0xFF;
        dp[offset] = 0x42;

        CompositionRunResult result = await RunAsync(workspace, dp, tp);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(0xFF, result.OutputBytes.Span[offset]);
    }

    /// <summary>Every route is an unverified candidate and no other NT51928BT workflow is published.</summary>
    [Fact]
    public void OnlyTheStandardMergeCandidateIsPublished()
    {
        CanonicalCapabilityCatalogSnapshot snapshot = BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot();

        ResolvedCapability[] routes = [.. snapshot.Capabilities.Where(static candidate => candidate.Identity.IcId == Ic)];
        Assert.Equal(3, routes.Length);
        Assert.DoesNotContain(snapshot.DynamicRoutes, static candidate => candidate.Identity.IcId == Ic);
        Assert.All(routes, static route =>
        {
            Assert.Equal(ExperienceIds.StandardMerge, route.Identity.WorkflowId);
            Assert.Equal(CapabilityAuthoringAvailability.Available, route.Authoring.Value);
            Assert.Equal(CapabilityPublicationStatus.Candidate, route.Publication.Value);
            Assert.Equal(CapabilityEvidenceStatus.ContractOnly, route.Evidence.Value);
            // The end flag position depends on the firmware header, so each map declares where to search and no position.
            FirmwareNvtEndFlagResolution endFlag =
                route.CompiledComposition.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution;
            Assert.Null(endFlag.EndFlag);
            Assert.Equal(new ByteRange(TpOverlayStart, TpOverlayEndExclusive - TpOverlayStart), endFlag.SearchArea?.Range);
        });
    }

    /// <summary>The IC Count comes from the one Backup found in the TP range; none or two of them refuse the TP input.</summary>
    [Theory]
    [InlineData()]
    [InlineData(0x3A000, 0x3C000)]
    public async Task TpInputWithoutExactlyOneBackupIsRefused(params int[] backupStarts)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nt51928bt-standard-merge-backup");

        InvalidOperationException refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunAsync(workspace, Dp(FlashLength), Tp(TpOverlayEndExclusive, backupStarts)));

        Assert.Contains("firmware-config.chip-count-unreadable", refusal.Message, StringComparison.Ordinal);
    }

    private static async Task<CompositionRunResult> RunAsync(TempWorkspace workspace, byte[] dp, byte[] tp)
    {
        return await StandardMergeTestSupport.RunAsync(
            BootstrapTestHost.Services,
            Ic,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpInput] = workspace.Write("dp.bin", dp),
                [CompositionAddressSpaceIds.TpInput] = workspace.Write("tp.bin", tp),
            },
            build: true,
            TestContext.Current.CancellationToken);
    }

    /// <summary>A DP image whose TP range is blank, with data on both sides of it.</summary>
    private static byte[] Dp(int length)
    {
        byte[] dp = Pattern(length, 0x11);
        dp.AsSpan(TpOverlayStart, TpOverlayEndExclusive - TpOverlayStart).Fill(0xFF);
        return dp;
    }

    /// <summary>A TP image with its Backup where a one-IC header would put it in this synthetic image.</summary>
    private static byte[] Tp(int length)
    {
        return Tp(length, [0x3A000]);
    }

    private static byte[] Tp(int length, int[] backupStarts)
    {
        byte[] tp = Pattern(length, 0x5A);
        foreach (int start in backupStarts)
        {
            // The Backup version differs from the main FWConfig, so the output name shows which copy it comes from.
            tp[start + FirmwareConfigLayout.FirmwareVersionOffset] = 0x56;
            tp[start + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~0x56);
            tp[start + FirmwareConfigLayout.ChipNumberOffset] = 1;
            "\0NVT"u8.CopyTo(tp.AsSpan(start + 0xFFC));
        }

        tp[FirmwareConfigStart + FirmwareConfigLayout.FirmwareVersionOffset] = 0x12;
        tp[FirmwareConfigStart + FirmwareConfigLayout.FirmwareVersionBarOffset] = unchecked((byte)~0x12);
        tp[FirmwareConfigStart + FirmwareConfigLayout.FirmwareSubVersionOffset] = 0x34;
        tp[FirmwareConfigStart + FirmwareConfigLayout.ChipNumberOffset] = 1;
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
