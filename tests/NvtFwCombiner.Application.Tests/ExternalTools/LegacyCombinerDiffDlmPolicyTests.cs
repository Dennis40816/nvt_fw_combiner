using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.ExternalTools;

/// <summary>Tests the canonical full-record invariants of masked DiffDLM policy.</summary>
public sealed class LegacyCombinerDiffDlmPolicyTests
{
    /// <summary>Each aligned Backup has exact write authority that excludes active records.</summary>
    [Theory]
    [InlineData(2, 0x2F000, 0x2F000)]
    [InlineData(3, 0x30000, 0x2F900)]
    [InlineData(4, 0x31000, 0x30D00)]
    [InlineData(5, 0x33000, 0x32100)]
    [InlineData(6, 0x34000, 0x33500)]
    [InlineData(7, 0x35000, 0x34900)]
    [InlineData(8, 0x36000, 0x35D00)]
    public void ResolvesFullStrideRecordsAndBackupForEverySupportedCount(
        int icCount, long expectedBackupStart, long expectedAuthorityStart)
    {
        LegacyCombinerDiffDlmPolicy policy = CreatePolicy();

        Assert.Equal(icCount - 1, policy.GetActiveRecordCount(icCount));
        Assert.Equal((icCount - 1) * 0x1400, policy.GetRequiredSourceLength(icCount));
        Assert.Equal(expectedBackupStart, policy.GetExpectedFirmwareConfigBackupStart(icCount));
        Assert.Equal(0x1000, policy.FirmwareConfigBackupLength);
        Assert.Equal(
            ByteRange.FromStartEndExclusive(expectedAuthorityStart, 0x37000),
            policy.GetResolvedFirmwareConfigBackupAuthority(icCount));
    }

    /// <summary>The active target range includes every complete record.</summary>
    [Fact]
    public void ResolvesCanonicalActiveTargetRange()
    {
        LegacyCombinerDiffDlmPolicy policy = CreatePolicy();

        Assert.Equal(new ByteRange(0x2D100, 0x3C00), policy.GetActiveTargetRange(4));
    }

    /// <summary>The staged source is a single filename relative to the working directory.</summary>
    [Fact]
    public void DiffDlmSourceRejectsDirectorySeparator()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            CreatePolicy(sourceFileName: "inputs/DiffDLM.bin"));

        Assert.Equal(new ArgumentException("Value must be a plain file name.", "sourceFileName").Message,
            error.Message);
    }

    /// <summary>Source admission preserves a tab inside the filename. V0 pins today's result; the owner decides the union in V1.</summary>
    [Fact]
    public void DiffDlmSourceRetainsEmbeddedTab()
    {
        // V0 pins current behavior; owner decides the union in V1.
        Assert.Equal("Diff\tDLM.bin", CreatePolicy(sourceFileName: "Diff\tDLM.bin").SourceFileName);
    }

    /// <summary>One full-record contract cannot silently use different source and target strides.</summary>
    [Fact]
    public void RejectsDifferentSourceAndTargetRecordStrides()
    {
        _ = Assert.Throws<ArgumentException>(() =>
            CreatePolicy(sourceRecordStride: 0x1000));
    }

    /// <summary>Authority must contain the minimum-count Backup, not only the maximum-count case.</summary>
    [Fact]
    public void RejectsAuthorityThatOmitsAnEarlierCountBackup()
    {
        _ = Assert.Throws<ArgumentException>(() =>
            CreatePolicy(
                firmwareConfigBackupAuthority: new ByteRange(0x30000, 0x7000)));
    }

    /// <summary>A fixed owner placement is count-independent and resolves to its exact copy envelope.</summary>
    [Fact]
    public void FixedBackupStartOverridesDynamicPlacementAndNarrowsAuthority()
    {
        LegacyCombinerDiffDlmPolicy policy = CreatePolicy(
            firmwareConfigBackupAuthority: new ByteRange(0x35000, 0x3000),
            fixedFirmwareConfigBackupStart: 0x36000);

        for (int icCount = 2; icCount <= 8; icCount++)
        {
            Assert.Equal(0x36000, policy.GetExpectedFirmwareConfigBackupStart(icCount));
            Assert.Equal(
                new ByteRange(0x36000, 0x1000),
                policy.GetResolvedFirmwareConfigBackupAuthority(icCount));
        }
    }

    /// <summary>A fixed placement outside declared processor authority fails at profile construction.</summary>
    [Fact]
    public void RejectsFixedBackupOutsideAuthority()
    {
        _ = Assert.Throws<ArgumentException>(() =>
            CreatePolicy(
                firmwareConfigBackupAuthority: new ByteRange(0x35000, 0x1000),
                fixedFirmwareConfigBackupStart: 0x36000));
    }

    private static LegacyCombinerDiffDlmPolicy CreatePolicy(
        long sourceRecordStride = 0x1400,
        ByteRange? firmwareConfigBackupAuthority = null,
        long? fixedFirmwareConfigBackupStart = null,
        string sourceFileName = "DiffDLM.bin")
    {
        return new LegacyCombinerDiffDlmPolicy(
            "nt51929-family-dynamic-diffdlm",
            sourceFileName,
            "postbuild-diffdlm",
            sourceRecordStride,
            targetBase: 0x2D100,
            targetRecordStride: 0x1400,
            new ByteRange(0, 0x0B90),
            [
                new LegacyCombinerDiffDlmMask(
                    LegacyCombinerDiffDlmMaskKind.KeepReference,
                    new ByteRange(0x0B90, 0x0870)),
            ],
            minimumIcCount: 2,
            maximumIcCount: 8,
            activeRecordCountOffset: -1,
            "NF_Ctrlram.bin",
            firmwareConfigBackupAlignment: 0x1000,
            firmwareConfigBackupLength: 0x1000,
            firmwareConfigBackupAuthority ?? new ByteRange(0x2F000, 0x8000),
            ["owner-contract"],
            fixedFirmwareConfigBackupStart);
    }
}
