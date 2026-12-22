using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Bootstrap.Tests.CliGoldenByteEvidence;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exact V1/V2 route parity from NT51951 Common FW 2.0.0 single owner evidence.</summary>
public sealed class Nt51951CtrlRamFw200EvidenceTests
{
    private const string CaseId = "nt51951-fw200-single-auto-prj-695-20260718";
    private const string OwnerExpectedSha256 = "c1cd54d93af431727220adc37fec2488765909dc09cb917d1ff69f6087bb6b69";
    private const string CurrentOutputSha256 = "64ffa21a36a3a9560ebe109b9b0c94edcbb37c69a0dcb0aa183da7542694d1ea";
    private const string RegisteredCombinerSha256 = "b4934e59aa009d217679dc3c8f2a2c515cbb67f5da02b118410551d45d225445";
    private const int TpPrefixCapacity = 0x37000;
    private const int NfStart = 0x22C00;
    private const int NfMaximumLength = 0x2A10;
    private const int NormalStart = 0x25610;
    private const int NormalLength = 0x5C00;
    private const int VnStart = 0x2B210;
    private const int VnLength = 0x20FC;
    private const int HeaderCopyStart = 0x2D30C;
    private const int HeaderCopyLength = 0x200;

    /// <summary>Locks the exact Standard Merge reconstruction and metadata admission facts.</summary>
    [Fact]
    public async Task StandardMergeReconstructsOwnerExpectedAndExactFirmwareContextAsync()
    {
        OwnerCase evidence = ReadOwnerCase(CaseId);
        using var workspace = TempWorkspace.Create("nfc-nt51951-fw200-base");
        string outputPath = workspace.PathFor("standard-merge-base.bin");
        CompositionRunResult result = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            "NT51951",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpInput] = evidence.Dp.Path,
                [CompositionAddressSpaceIds.TpInput] = evidence.Tp.Path,
            },
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal("nt51951-standard-merge-dp-perspective", ReadProfileId(CompositionRunReportJson.Serialize(result)));
        Assert.Equal(OwnerExpectedSha256, Hash(File.ReadAllBytes(outputPath)));
        Assert.Equal(OwnerExpectedSha256, Hash(evidence.Expected.Bytes));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(evidence.Expected.Bytes, out FirmwareConfigMetadata metadata));
        Assert.Equal("2.0.0", metadata.CommonFwVersion);
        Assert.Equal(1, metadata.ChipNumber);
        Assert.Equal(0x5901, metadata.ProjectId);

        FirmwareContextSuggestion suggestion = Assert.IsType<FirmwareContextSuggestion>(
            FirmwareInspectionTestSupport.TryReadFirmwareContextSuggestion("NT51951", outputPath));
        Assert.Equal("single", suggestion.NumberToken);
        Assert.Equal(metadata.CommonFwVersion, suggestion.CommonFwVersion);
        Assert.Equal(metadata.ChipNumber, suggestion.ChipNumber);
        Assert.Equal(metadata.ProjectId, suggestion.ProjectId);
    }

    /// <summary>Proves the exact V2 route retains the locked output with CRC-only Combiner-version divergence.</summary>
    [Fact]
    public async Task V2ProducesLockedOutputWithCrcOnlyCombinerVersionDeviationAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        OwnerCase evidence = ReadOwnerCase(CaseId);
        var immutableHashes = evidence.Artifacts.ToDictionary(
            static artifact => artifact.RelativePath,
            static artifact => Hash(artifact.Bytes),
            StringComparer.Ordinal);
        using var workspace = TempWorkspace.Create("nfc-nt51951-fw200-parity");
        IReadOnlyDictionary<string, string> slots = CreateSlotPaths(evidence.Require, evidence.Expected.Path);
        string v2Path = workspace.PathFor("v2.bin");
        CompositionRunResult v2 = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51951", "single", ExperienceIds.CtrlRamReplace, slots, true,
            TestContext.Current.CancellationToken, v2Path);

        Assert.True(v2.Succeeded, CompositionExecutionTestSupport.FormatIssues(v2.Report.Issues));
        byte[] v2Bytes = File.ReadAllBytes(v2Path);
        Assert.Equal(CurrentOutputSha256, Hash(v2Bytes));
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", CaseId);
        CanonicalGoldenDifferenceResult manifestDifferences =
            CanonicalGoldenTestData.AssertAllowedByteDifferences(
                goldenCase,
                evidence.Expected.Bytes,
                v2Bytes);
        Assert.Equal(16, manifestDifferences.DifferenceCount);
        AssertOwnerDifferenceClassification(evidence.Expected.Bytes, v2Bytes,
            new ByteRange(NfStart, NfMaximumLength), new ByteRange(NormalStart, NormalLength),
            new ByteRange(VnStart, VnLength), new ByteRange(HeaderCopyStart, HeaderCopyLength));
        AssertPhysicalInputProjection(evidence, v2Bytes);

        using var v2Report = JsonDocument.Parse(CompositionRunReportJson.Serialize(v2));
        AssertReportIdentity(v2Report.RootElement, "nt51951-ctrlram-replace-fw200-single");
        AssertProcessEvidence(v2Report.RootElement);
        Assert.All(
            evidence.Artifacts,
            artifact => Assert.Equal(immutableHashes[artifact.RelativePath], Hash(File.ReadAllBytes(artifact.Path))));
    }

    /// <summary>Requested single routing accepts display-only metadata variations.</summary>
    [Theory]
    [InlineData("single", 2, 0, 0, 1, 0xFFFF)]
    [InlineData("single", 1, 3, 0, 1, 0x5901)]
    public async Task ProductionRouteAcceptsNonAuthoritativeMetadataVariationsAsync(
        string number,
        byte major,
        byte minor,
        byte additional,
        byte chipCount,
        ushort projectId)
    {
        OwnerCase evidence = ReadOwnerCase(CaseId);
        using var workspace = TempWorkspace.Create("nfc-nt51951-fw200-negative-route");
        string referencePath = workspace.PathFor("reference.bin");
        byte[] reference = [.. evidence.Expected.Bytes];
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata));
        int start = checked((int)metadata.StructureStart);
        reference[start + FirmwareConfigLayout.CommonFwMajorVersionOffset] = major;
        reference[start + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;
        reference[start + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = additional;
        reference[start + FirmwareConfigLayout.ChipNumberOffset] = chipCount;
        BinaryPrimitives.WriteUInt16LittleEndian(reference.AsSpan(start + FirmwareConfigLayout.ProjectIdOffset), projectId);
        File.WriteAllBytes(referencePath, reference);

        string outputPath = workspace.PathFor("metadata-variation-output.bin");
        CompositionRunResult result = await RunWithPassThroughAsync(evidence, number, referencePath, outputPath);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.True(File.Exists(outputPath));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        AssertReportIdentity(report.RootElement, "nt51951-ctrlram-replace-fw200-single");
    }

    /// <summary>Proves production routing accepts a structurally valid base without golden hash admission.</summary>
    [Fact]
    public async Task SameMetadataWithDifferentBaseBytesUsesExactV2RouteAsync()
    {
        OwnerCase evidence = ReadOwnerCase(CaseId);
        using var workspace = TempWorkspace.Create("nfc-nt51951-fw200-base-identity");
        string referencePath = workspace.PathFor("different-variant.bin");
        byte[] reference = [.. evidence.Expected.Bytes];
        reference[0x100] ^= 0x01;
        File.WriteAllBytes(referencePath, reference);

        Assert.NotEqual(Hash(evidence.Expected.Bytes), Hash(reference));

        string outputPath = workspace.PathFor("output.bin");
        CompositionRunResult result = await RunWithPassThroughAsync(evidence, "single", referencePath, outputPath);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        GoldenAssert.AssertValueEqualsGolden(reference[0x100], File.ReadAllBytes(outputPath)[0x100]);
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        AssertReportIdentity(report.RootElement, "nt51951-ctrlram-replace-fw200-single");
    }

    /// <summary>Proves the exact-2-IC Cascade route maps only active DLM bytes and preserves DiffNF.</summary>
    [Fact]
    public async Task CascadeSelectorBuildsThroughSharedTpLayoutAsync()
    {
        OwnerCase evidence = ReadOwnerCase(CaseId);
        using var workspace = TempWorkspace.Create("nfc-nt51951-fw200-cascade");
        byte[] cascadeReference = [.. evidence.Expected.Bytes];
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(cascadeReference, out FirmwareConfigMetadata metadata));
        cascadeReference[checked((int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 2;
        string referencePath = workspace.Write("cascade-reference.bin", cascadeReference);
        byte[] diffBytes = [.. Enumerable.Range(0, 0x1400).Select(static index => unchecked((byte)(index * 19)))];
        string diffPath = workspace.Write("DiffDLM.bin", diffBytes);
        Dictionary<string, string> slots = CreateSlotPaths(evidence.Require, referencePath);
        _ = slots.Remove(DynamicCtrlRamReplacementIds.Create("nf"));
        slots[DynamicCtrlRamReplacementIds.Create("diff")] = diffPath;

        string outputPath = workspace.PathFor("cascade.bin");
        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51951", "cascade", slots, true, outputPath, null,
            new PassThroughProcessor(), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.True(File.Exists(outputPath));
        byte[] output = File.ReadAllBytes(outputPath);
        GoldenAssert.AssertEqualsGolden(diffBytes.AsSpan(0, 0x0910).ToArray(), output.AsSpan(0x33200, 0x0910).ToArray());
        GoldenAssert.AssertEqualsGolden(
            cascadeReference.AsSpan(0x33B10, 0x0AF0).ToArray(),
            output.AsSpan(0x33B10, 0x0AF0).ToArray());
        GoldenAssert.AssertEqualsGolden(cascadeReference.AsSpan(0x34600).ToArray(), output.AsSpan(0x34600).ToArray());
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        AssertReportIdentity(report.RootElement, "nt51951-ctrlram-replace-fw1x-cascade");
    }

    /// <summary>Proves accepted NT51951 identifiers select the same exact V2 route.</summary>
    [Theory]
    [InlineData("51951")]
    [InlineData("nt51951")]
    [InlineData(" NT51951 ")]
    public async Task AcceptedIcAliasesSelectExactV2RouteAsync(string icId)
    {
        OwnerCase evidence = ReadOwnerCase(CaseId);
        using var workspace = TempWorkspace.Create("nfc-nt51951-fw200-alias");
        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            icId, "single", CreateSlotPaths(evidence.Require, evidence.Expected.Path), true,
            workspace.PathFor("alias.bin"), null, new PassThroughProcessor(), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        AssertReportIdentity(report.RootElement, "nt51951-ctrlram-replace-fw200-single");
    }

    private static async Task<CompositionRunResult> RunWithPassThroughAsync(
        OwnerCase evidence,
        string number,
        string referencePath,
        string outputPath)
    {
        return await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51951", number, CreateSlotPaths(evidence.Require, referencePath), true,
            outputPath, null, new PassThroughProcessor(), TestContext.Current.CancellationToken);
    }

    private static void AssertPhysicalInputProjection(OwnerCase evidence, byte[] output)
    {
        OwnerArtifact nf = evidence.Require("NF_Ctrlram.bin");
        OwnerArtifact normal = evidence.Require("Normal_Ctrlram.bin");
        OwnerArtifact vn = evidence.Require("VN_Ctrlram.bin");
        GoldenAssert.AssertEqualsGolden(nf.Bytes, output.AsSpan(NfStart, nf.Bytes.Length).ToArray());
        GoldenAssert.AssertEqualsGolden(normal.Bytes.AsSpan(0, NormalLength).ToArray(), output.AsSpan(NormalStart, NormalLength).ToArray());
        GoldenAssert.AssertEqualsGolden(vn.Bytes, output.AsSpan(VnStart, VnLength).ToArray());
        ReadOnlySpan<byte> header = output.AsSpan(0xA000, HeaderCopyLength);
        ReadOnlySpan<byte> headerCopy = output.AsSpan(HeaderCopyStart, HeaderCopyLength);
        Assert.Equal(8, CountDifferences(header, headerCopy));
        Assert.Equal(0, CountDifferencesOutside(
            header, headerCopy, [new ByteRange(0x11C, 4), new ByteRange(0x130, 4)]));
    }

    private static void AssertProcessEvidence(JsonElement report)
    {
        JsonElement session = Assert.Single(ReadProcessorSessions(report));
        Assert.Equal(ExpectedArguments(), ReadNormalizedArguments(session));
        Assert.Equal(2, session.GetProperty("ExecutedCommands").GetArrayLength());
        AssertProcessorIdentity(session);
        Assert.Equal([new ByteRange(0, TpPrefixCapacity)], ReadRanges(session, "ProcessorAllowedReadRanges"));
        ByteRange[] expectedWrites = [
            new(0xA11C, 4), new(0xA130, 4), new(NfStart, 2284), new(NormalStart, NormalLength),
            new(VnStart, VnLength), new(HeaderCopyStart, HeaderCopyLength),
        ];
        Assert.Equal(expectedWrites, ReadRanges(session, "ProcessorAllowedWriteRanges"));
        string executable = session.GetProperty("ExecutedCommands")[0].GetProperty("ExecutablePath").GetString()!;
        Assert.Equal(RegisteredCombinerSha256, Hash(File.ReadAllBytes(executable)));
    }

    private static string[][] ExpectedArguments()
    {
        return [
            [
                "NT51950BASED_NORMAL_MODE", "CRC8", "output/nt51951_fw.bin", "output/nt51951_fw.bin",
                "BIN/Normal_Ctrlram.bin", "0x0", "0x25610", "23552", "BIN/VN_Ctrlram.bin", "0x0", "0x2B210", "8444",
                "BIN/NF_Ctrlram.bin", "0x0", "0x22C00", "10768", "output/nt51951_fw.bin", "0xA000", "0x2D30C", "512",
            ],
            [
                "NT51950BASED_NORMAL_MODE", "CRC8", "output/nt51951_fw.bin", "output/nt51951_fw.bin",
                "output/nt51951_fw.bin", "0xA000", "0x2D30C", "512",
            ],
        ];
    }

    private static void AssertProcessorIdentity(JsonElement session)
    {
        Assert.Equal("nfc.nt51951.ctrlram-postbuild-v1", session.GetProperty("ProcessorId").GetString());
        Assert.Equal("legacy-combiner-1.14.0", session.GetProperty("ToolBindingId").GetString());
        Assert.Equal("Succeeded", session.GetProperty("Status").GetString());
    }

    private static void AssertReportIdentity(JsonElement report, string profileId)
    {
        Assert.Equal(profileId, report.GetProperty("ProfileId").GetString());
        Assert.Equal("NT51951", report.GetProperty("IcId").GetString());
        Assert.Equal("ctrlram-replace", report.GetProperty("ModeId").GetString());
        Assert.Equal("ctrlram-replace", report.GetProperty("ExperienceId").GetString());
        Assert.Equal("Replace", report.GetProperty("CompositionKind").GetString());
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}
