using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Owner-approved NT51932 cascade-4 regression for the full-stride DiffDLM NF-preservation hot-fix.</summary>
public sealed class Nt51932DiffDlmMaskCascade4GoldenTests
{
    private const string CaseId = "nt51932-diffdlm-nf-mask-cascade4-20260727";
    private const string ExpectedSha256 = "a75c900c912e2d46ddbbbad199516d75c37adb9deb6ce1a749e1d7ca99e922a8";
    private const int DiffStart = 0x2D100;
    private const int RecordStride = 0x1400;
    private const int DlmLength = 0x0B90;
    private const int ExpectedBackupStart = 0x31000;

    /// <summary>Combiner output equals the image calculated here, so the CRC words are pinned exactly.</summary>
    [Fact]
    public async Task RealCombinerBuildDiffersFromOwnerExpectedOnlyAtPostbuildCrcWordsAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        OwnerCase evidence = ReadOwnerCase();
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-mask-cascade4-real");
        string outputPath = workspace.PathFor("nt51932_fw_0723.bin");

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51932",
            IcNumberSelectionTokens.CascadeTwoToEight,
            ExperienceIds.CtrlRamReplace,
            CreateSlotPaths(evidence),
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        byte[] output = File.ReadAllBytes(outputPath);
        Assert.Equal(ExpectedSha256, Hash(evidence.Expected.Bytes));
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", CaseId);
        CanonicalGoldenDifferenceResult manifestDifferences =
            CanonicalGoldenTestData.AssertAllowedByteDifferences(
                goldenCase,
                evidence.Expected.Bytes,
                output);
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [CtrlRamPostbuildModel.Normal] = evidence.Normal.Bytes,
            [CtrlRamPostbuildModel.Diff] = evidence.DiffDlm.Bytes,
        };
        CtrlRamPostbuildModel.Step[] steps = CtrlRamPostbuildModel.AssertOwnerImageAgrees(
            evidence.Expected.Bytes, files, CtrlRamPostbuildModel.Layout("nt51932-fw200-four"));
        CtrlRamReplaceSyntheticPayloadTests.AssertSameImage(
            CtrlRamPostbuildModel.Apply(evidence.Base.Bytes, files, steps), output);
        // The owner image differs from the output only in 16 bytes of CRC words and their copies.
        Assert.Equal(16, manifestDifferences.DifferenceCount);
        Assert.Equal(16, AssertOnlyPostbuildCrcDiffers(evidence.Expected.Bytes, output));
    }

    /// <summary>Real version editing changes only Primary, Backup and the approved CRC words across the complete image.</summary>
    [Fact]
    public async Task VersionEditPreservesInactiveDiffDlmOutsideBackup()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The registered Combiner requires Windows.");
        OwnerCase evidence = ReadOwnerCase();
        using TempWorkspace workspace = TempWorkspace.Create("nt51932-version");
        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51932", IcNumberSelectionTokens.CascadeTwoToEight, ExperienceIds.CtrlRamReplace, CreateSlotPaths(evidence),
            true, TestContext.Current.CancellationToken, workspace.PathFor("edited.bin"), new CtrlRamFirmwareVersionDraftState(0x27, 4));

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        ReadOnlySpan<byte> output = result.OutputBytes.Span;
        GoldenAssert.AssertEqualsGolden([0x27, 0xD8], output.Slice(0x1F200, 2));
        GoldenAssert.AssertValueEqualsGolden(4, output[0x1F211]);
        GoldenAssert.AssertEqualsGolden([0x27, 0xD8], output.Slice(ExpectedBackupStart, 2));
        GoldenAssert.AssertValueEqualsGolden(4, output[ExpectedBackupStart + 0x11]);
        GoldenAssert.AssertEqualsGolden(evidence.Base.Bytes.AsSpan(0x30D00, 0x300), output[0x30D00..ExpectedBackupStart]);
        GoldenAssert.AssertEqualsGolden(evidence.Base.Bytes.AsSpan(0x32000), output[0x32000..]);
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", CaseId);
        ByteRange[] allowed = [
            new(0x1F200, 2), new(0x1F211, 1), new(ExpectedBackupStart, 2), new(ExpectedBackupStart + 0x11, 1),
            .. CanonicalGoldenTestData.TestDisposition(fixture).AllowedDifferenceRanges.Select(range => new ByteRange(range.Start, range.Length)),
        ];
        Assert.All(ByteDiff.FindChangedRanges(evidence.Expected.Bytes, output),
            change => Assert.Contains(allowed, range => range.Contains(change)));
    }

    /// <summary>Mapping only DLM preserves March DiffNF bytes and differs from Andes output only at postbuild CRC/header bytes.</summary>
    [Fact]
    public async Task MappingCopiesThreeDlmRecordsAndPreservesEachNfTailAsync()
    {
        OwnerCase evidence = ReadOwnerCase();
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-mask-cascade4-contract");
        string outputPath = workspace.PathFor("pass-through.bin");

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51932",
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence),
            build: true,
            outputPath,
            firmwareVersionEdit: null,
            new PassThroughProcessor(),
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        byte[] output = File.ReadAllBytes(outputPath);
        Assert.Equal(40, AssertOnlyPostbuildCrcDiffers(evidence.Expected.Bytes, output));
        AssertDlmMapsAndNfMatchesBase(evidence, evidence.Base.Bytes, output);
        for (int record = 0; record < 3; record++)
        {
            int targetStart = DiffStart + (record * RecordStride);
            GoldenAssert.AssertEqualsGolden(
                evidence.Base.Bytes.AsSpan(targetStart + DlmLength, RecordStride - DlmLength).ToArray(),
                evidence.Expected.Bytes.AsSpan(targetStart + DlmLength, RecordStride - DlmLength).ToArray());
        }

        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        ByteRange[] allowedWrites = [
            .. report.RootElement.GetProperty("Operations").EnumerateArray()
                .Single(operation => operation.GetProperty("Kind").GetString() == "RunExternalProcessor")
                .GetProperty("ProcessorAllowedWriteRanges").EnumerateArray()
                .Select(range => new ByteRange(range.GetProperty("Start").GetInt64(), range.GetProperty("Length").GetInt64())),
        ];
        for (int record = 0; record < 3; record++)
        {
            Assert.DoesNotContain(
                allowedWrites,
                range => range.Overlaps(new ByteRange(DiffStart + (record * RecordStride) + DlmLength, RecordStride - DlmLength)));
        }
    }

    /// <summary>Using Andes 0723 as the immutable base leaves its three DiffNF tails unchanged.</summary>
    [Fact]
    public async Task Andes0723BaseRetainsAndesDiffNfTailsAsync()
    {
        OwnerCase evidence = ReadOwnerCase();
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-mask-cascade4-andes-base");
        string outputPath = workspace.PathFor("pass-through-andes-base.bin");

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51932",
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence, basePath: evidence.Expected.Path),
            build: true,
            outputPath,
            firmwareVersionEdit: null,
            new PassThroughProcessor(),
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        byte[] output = File.ReadAllBytes(outputPath);
        GoldenAssert.AssertEqualsGolden(evidence.Expected.Bytes, output);
        AssertDlmMapsAndNfMatchesBase(evidence, evidence.Expected.Bytes, output);
    }

    /// <summary>The third active DLM range is independently validated and cannot be a uniform placeholder.</summary>
    [Fact]
    public void UniformThirdDlmRecordFailsBeforeProcessorInvocation()
    {
        OwnerCase evidence = ReadOwnerCase();
        byte[] diff = [.. evidence.DiffDlm.Bytes];
        diff.AsSpan(2 * RecordStride, DlmLength).Fill(0xFF);
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-mask-cascade4-placeholder");
        string diffPath = workspace.Write("DiffDLM.bin", diff);
        var processor = new CountingPassThroughProcessor();

        IReadOnlyList<CompositionIssue> issues = PrepareRejected(
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence, diffPath),
            workspace.PathFor("must-not-exist.bin"));

        Assert.Equal(0, processor.CallCount);
        Assert.Contains(
            issues,
            issue => issue.Code ==
                CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder);
    }

    /// <summary>All three active AE records must be complete 0x1400-byte records, not only long enough for the last DLM prefix.</summary>
    [Theory]
    [InlineData(0x338F)]
    [InlineData(0x3390)]
    [InlineData(0x3BFF)]
    public void TruncatedActiveRecordPrefixFailsBeforeProcessorInvocation(int sourceLength)
    {
        OwnerCase evidence = ReadOwnerCase();
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-truncated-active-record");
        string diffPath = workspace.Write(
            "DiffDLM.bin",
            evidence.DiffDlm.Bytes.AsSpan(0, sourceLength).ToArray());
        var processor = new CountingPassThroughProcessor();

        IReadOnlyList<CompositionIssue> issues = PrepareRejected(
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence, diffPath),
            outputPath: null);

        Assert.Equal(0, processor.CallCount);
        Assert.Contains(
            issues,
            issue =>
                issue.Code ==
                    CompositionIssueCodes.InputAddressSpaceLengthMismatch &&
                issue.Message.Contains(
                    "complete active records require 0x3C00 bytes",
                    StringComparison.Ordinal));
    }

    /// <summary>The exact three-record active prefix is sufficient; bytes after it have no replacement authority.</summary>
    [Fact]
    public async Task ExactActiveRecordPrefixIsAcceptedAsync()
    {
        OwnerCase evidence = ReadOwnerCase();
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-exact-active-records");
        string diffPath = workspace.Write(
            "DiffDLM.bin",
            evidence.DiffDlm.Bytes.AsSpan(0, 3 * RecordStride).ToArray());
        var processor = new CountingPassThroughProcessor();

        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51932",
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence, diffPath),
            build: false,
            outputPath: null,
            firmwareVersionEdit: null,
            processor,
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        Assert.Equal(1, processor.CallCount);
    }

    /// <summary>Dynamic DiffDLM cannot invent a minimum topology when FWConfig Chip_Num is zero.</summary>
    [Fact]
    public void ZeroFirmwareConfigChipCountBlocksBeforeProcessorInvocation()
    {
        OwnerCase evidence = ReadOwnerCase();
        byte[] baseBytes = [.. evidence.Base.Bytes];
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(baseBytes, out FirmwareConfigMetadata metadata));
        baseBytes[checked((int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 0;
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-zero-chip-count");
        string basePath = workspace.Write("zero-chip-count.bin", baseBytes);
        var processor = new CountingPassThroughProcessor();

        IReadOnlyList<CompositionIssue> issues = PrepareRejected(
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence, basePath: basePath),
            outputPath: null);

        Assert.Equal(0, processor.CallCount);
        CompositionIssue issue = Assert.Single(
            issues,
            candidate => candidate.Code ==
                InputArtifactInspectionIssueCodes.TpChipCountRequired);
        Assert.Contains("offset 0x17 is 0", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>An explicit 4-IC selection cannot silently adopt a different count merely because both fit the 2–8 family range.</summary>
    [Fact]
    public void ExplicitCountMismatchFailsBeforeProcessorInvocation()
    {
        OwnerCase evidence = ReadOwnerCase();
        byte[] baseBytes = [.. evidence.Base.Bytes];
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(baseBytes, out FirmwareConfigMetadata metadata));
        baseBytes[checked((int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 5;
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-count-mismatch");
        string basePath = workspace.Write("five-chip-count.bin", baseBytes);
        var processor = new CountingPassThroughProcessor();

        IReadOnlyList<CompositionIssue> issues = PrepareRejected(
            "4",
            CreateSlotPaths(evidence, basePath: basePath),
            outputPath: null);

        Assert.Equal(0, processor.CallCount);
        CompositionIssue issue = Assert.Single(
            issues,
            candidate => candidate.Code ==
                CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch);
        Assert.Contains("Selected Number is 4 IC", issue.Message, StringComparison.Ordinal);
        Assert.Contains("reports 5 IC", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>A stale hidden NF selection fails closed and never feeds the postbuild-owned NF stage.</summary>
    [Fact]
    public void StaleIndependentNfSelectionFailsBeforeProcessorInvocation()
    {
        OwnerCase evidence = ReadOwnerCase();
        Dictionary<string, string> slotPaths = CreateSlotPaths(evidence);
        slotPaths[DynamicCtrlRamReplacementIds.Create("nf")] = evidence.Normal.Path;
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-stale-nf");
        var processor = new CountingPassThroughProcessor();

        IReadOnlyList<CompositionIssue> issues = PrepareRejected(
            IcNumberSelectionTokens.CascadeTwoToEight,
            slotPaths,
            workspace.PathFor("must-not-exist.bin"));

        Assert.Equal(0, processor.CallCount);
        Assert.Contains(
            issues,
            issue => issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamSourceUnavailable);
    }

    /// <summary>An authorized postbuild placement mismatch remains visible but does not block the build.</summary>
    [Fact]
    public async Task InAuthorityFirmwareConfigBackupPlacementMismatchIsWarningOnlyAsync()
    {
        CompositionRunResult result = await RunWithPostbuildAsync(static image =>
        {
            image.AsSpan(ExpectedBackupStart, 0x1000).CopyTo(image.AsSpan(0x32000));
            image.AsSpan(ExpectedBackupStart, 0x1000).Clear();
        });

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement issue = Assert.Single(
            report.RootElement.GetProperty("Issues").EnumerateArray(),
            issue => issue.GetProperty("Code").GetString() ==
                     CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementUnexpected);
        Assert.Equal("warning", issue.GetProperty("Severity").GetString());
        ReadOnlySpan<byte> reference = result.InspectionSnapshot!.ReferenceBytes.Span;
        ReadOnlySpan<byte> output = result.OutputBytes.Span;
        Assert.Equal(ExpectedSha256, Hash(reference));
        GoldenAssert.AssertEqualsGolden(reference[..ExpectedBackupStart], output[..ExpectedBackupStart]);
        Assert.False(output[ExpectedBackupStart..0x32000].ContainsAnyExcept((byte)0));
        GoldenAssert.AssertEqualsGolden(reference[ExpectedBackupStart..0x32000], output[0x32000..0x33000]);
        GoldenAssert.AssertEqualsGolden(reference[0x33000..], output[0x33000..]);
    }

    /// <summary>A marker-derived Backup envelope outside count-resolved authority fails closed.</summary>
    [Fact]
    public async Task OutOfAuthorityFirmwareConfigBackupPlacementFailsClosedAsync()
    {
        CompositionRunResult result = await RunWithPostbuildAsync(static image =>
        {
            // The marker write is allowed, but the inferred 4 KiB envelope starts in the active record.
            image.AsSpan(0x31FFC, 4).CopyTo(image.AsSpan(0x30FFC));
            image.AsSpan(0x31FFC, 4).Clear();
        });

        Assert.False(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Contains(
            report.RootElement.GetProperty("Issues").EnumerateArray(),
            issue => issue.GetProperty("Code").GetString() ==
                     CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid);
    }

    /// <summary>A second readable NVT marker is ambiguous and fails the same placement authority contract.</summary>
    [Fact]
    public async Task AmbiguousFirmwareConfigBackupPlacementFailsClosedAsync()
    {
        CompositionRunResult result = await RunWithPostbuildAsync(static image =>
            image.AsSpan(0x31FFC, 4).CopyTo(image.AsSpan(0x32FFC)));

        Assert.False(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Contains(
            report.RootElement.GetProperty("Issues").EnumerateArray(),
            issue => issue.GetProperty("Code").GetString() ==
                     CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid);
    }

    /// <summary>A missing canonical NVT marker fails the Dynamic DiffDLM placement postcondition.</summary>
    [Fact]
    public async Task MissingFirmwareConfigBackupPlacementFailsClosedAsync()
    {
        CompositionRunResult result = await RunWithPostbuildAsync(static image => image.AsSpan(0x31FFC, 4).Clear());

        Assert.False(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        Assert.Contains(
            report.RootElement.GetProperty("Issues").EnumerateArray(),
            issue => issue.GetProperty("Code").GetString() ==
                     CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid);
    }

    /// <summary>Broad placement-candidate authority never permits unrelated inactive-record or extension writes.</summary>
    [Theory]
    [InlineData(0x30D00)] // inactive DLM before the current Backup envelope
    [InlineData(0x32000)] // inactive DiffNF immediately after the current Backup envelope
    [InlineData(0x32100)] // next inactive DLM
    [InlineData(0x35D00)] // upper placement-extension padding
    public async Task UnrelatedInactiveMutationInsideCandidateAuthorityFailsClosedAsync(int mutationOffset)
    {
        CompositionRunResult result = await RunWithPostbuildAsync(image => image[mutationOffset] ^= 0x01);

        Assert.False(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement issue = Assert.Single(
            report.RootElement.GetProperty("Issues").EnumerateArray(),
            candidate => candidate.GetProperty("Code").GetString() ==
                CompositionPlanningIssueCodes.ReplaceCtrlRamDynamicDiffDlmInactiveMutation);
        Assert.Contains($"0x{mutationOffset:X}", issue.GetProperty("Message").GetString(), StringComparison.Ordinal);
    }

    /// <summary>The pre-fix contiguous full-record route is executable only as a rejected corruption-class oracle.</summary>
    [Fact]
    public async Task HistoricalUnmaskedRouteReproducesDocumented3145ByteCorruptionClassAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        OwnerCase evidence = ReadOwnerCase();
        using var workspace = TempWorkspace.Create("nfc-nt51932-diffdlm-known-bad-oracle");
        string outputPath = workspace.PathFor("historical-unmasked-output.bin");
        byte[] prePostbuild = [.. evidence.Base.Bytes];
        evidence.DiffDlm.Bytes.AsSpan(0, 3 * RecordStride).CopyTo(
            prePostbuild.AsSpan(DiffStart, 3 * RecordStride));
        string prePostbuildPath = workspace.Write("historical-unmasked-base.bin", prePostbuild);

        CompositionRunResult historical = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            "NT51932",
            IcNumberSelectionTokens.CascadeTwoToEight,
            ExperienceIds.CtrlRamReplace,
            CreateSlotPaths(evidence, basePath: prePostbuildPath),
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(historical.Succeeded, CompositionExecutionTestSupport.FormatIssues(historical.Report.Issues));
        byte[] rejected = File.ReadAllBytes(outputPath);

        Assert.Equal(evidence.KnownBadSize, rejected.LongLength);
        Assert.Equal(evidence.KnownBadSha256, Hash(rejected));
        Assert.Equal(
            evidence.KnownBadDifferenceBytes,
            rejected.Where((value, index) => value != evidence.Expected.Bytes[index]).Count());
        for (int record = 0; record < 3; record++)
        {
            int nfStart = DiffStart + (record * RecordStride) + DlmLength;
            Assert.False(evidence.Base.Bytes.AsSpan(nfStart, RecordStride - DlmLength).SequenceEqual(rejected.AsSpan(nfStart, RecordStride - DlmLength)));
        }
    }

    private static IReadOnlyList<CompositionIssue> PrepareRejected(
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        string? outputPath)
    {
        (ActiveSessionSnapshot? snapshot, IReadOnlyList<CompositionIssue> issues) =
            CtrlRamReplaceTestSupport.Prepare(
                BootstrapTestHost.Canonical,
                "NT51932",
                number,
                slotPaths,
                firmwareVersionEdit: null);
        Assert.Null(snapshot);
        if (outputPath is not null)
        {
            Assert.False(File.Exists(outputPath));
        }

        return issues;
    }

    private static async Task<CompositionRunResult> RunWithPostbuildAsync(Action<byte[]> transform)
    {
        OwnerCase evidence = ReadOwnerCase();
        using TempWorkspace workspace = TempWorkspace.Create("nfc-nt51932-dynamic-fwconfig-placement");
        return await CtrlRamReplaceTestSupport.RunWithProcessorAsync(BootstrapTestHost.Canonical,
            "NT51932",
            IcNumberSelectionTokens.CascadeTwoToEight,
            CreateSlotPaths(evidence, basePath: evidence.Expected.Path),
            build: true,
            outputPath: workspace.PathFor("postbuild.bin"),
            firmwareVersionEdit: null,
            new PostbuildProcessor(transform),
            TestContext.Current.CancellationToken);
    }

    private static Dictionary<string, string> CreateSlotPaths(
        OwnerCase evidence,
        string? diffPath = null,
        string? basePath = null)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = basePath ?? evidence.Base.Path,
            [DynamicCtrlRamReplacementIds.Create("normal")] = evidence.Normal.Path,
            [DynamicCtrlRamReplacementIds.Create("diff")] = diffPath ?? evidence.DiffDlm.Path,
        };
    }

    private static void AssertDlmMapsAndNfMatchesBase(
        OwnerCase evidence,
        ReadOnlySpan<byte> expectedNfBase,
        ReadOnlySpan<byte> output)
    {
        for (int record = 0; record < 3; record++)
        {
            int sourceOffset = record * RecordStride;
            int targetStart = DiffStart + sourceOffset;
            GoldenAssert.AssertEqualsGolden(
                evidence.DiffDlm.Bytes.AsSpan(sourceOffset, DlmLength).ToArray(),
                output.Slice(targetStart, DlmLength).ToArray());
            GoldenAssert.AssertEqualsGolden(
                expectedNfBase.Slice(targetStart + DlmLength, RecordStride - DlmLength).ToArray(),
                output.Slice(targetStart + DlmLength, RecordStride - DlmLength).ToArray());
        }
    }

    private static int AssertOnlyPostbuildCrcDiffers(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        ByteRange[] postbuildRanges = [
            new(0x7100, 4), new(0x7118, 4), new(0x7128, 0x0C),
            new(0x27FF0, 4), new(0x28008, 4), new(0x28018, 0x0C),
        ];
        Assert.Equal(expected.Length, actual.Length);
        int differenceCount = 0;
        for (int index = 0; index < expected.Length; index++)
        {
            if (expected[index] != actual[index])
            {
                differenceCount++;
                Assert.Contains(postbuildRanges, range => range.Contains(index));
            }
        }

        return differenceCount;
    }

    private static OwnerCase ReadOwnerCase()
    {
        string root = CanonicalGoldenTestData.Root;
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", CaseId);
        OwnerArtifact[] artifacts = [
            .. goldenCase.GetProperty("artifacts").EnumerateArray().Select(entry => ReadArtifact(root, entry)),
        ];
        JsonElement knownBad = goldenCase
            .GetProperty("hotfixContract")
            .GetProperty("knownBadUnmaskedOutput");
        return new OwnerCase(
            artifacts.Single(artifact => artifact.ArtifactId == "reference-base"),
            artifacts.Single(artifact => artifact.ArtifactId == "normal-ctrlram-input"),
            artifacts.Single(artifact => artifact.ArtifactId == "diffdlm-input"),
            artifacts.Single(artifact => artifact.ArtifactId == "expected-output"),
            knownBad.GetProperty("sha256").GetString()!,
            knownBad.GetProperty("size").GetInt64(),
            knownBad.GetProperty("differenceBytesFromExpected").GetInt32());
    }

    private static OwnerArtifact ReadArtifact(string root, JsonElement entry)
    {
        string path = RepositoryPaths.ManifestPath(root, entry);
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(entry.GetProperty("size").GetInt64(), bytes.LongLength);
        Assert.Equal(entry.GetProperty("sha256").GetString(), Hash(bytes));
        return new(entry.GetProperty("artifactId").GetString()!, path, bytes);
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private sealed record OwnerArtifact(string ArtifactId, string Path, byte[] Bytes);

    private sealed record OwnerCase(
        OwnerArtifact Base,
        OwnerArtifact Normal,
        OwnerArtifact DiffDlm,
        OwnerArtifact Expected,
        string KnownBadSha256,
        long KnownBadSize,
        int KnownBadDifferenceBytes);

    private sealed class PostbuildProcessor(Action<byte[]> transform) : IExternalProcessor
    {
        public ValueTask<ExternalProcessorResult> TransformAsync(
            ExternalProcessorRequest request,
            CancellationToken cancellationToken)
        {
            byte[] output = request.InputBytes.ToArray();
            transform(output);
            return ValueTask.FromResult(ExternalProcessorResult.Success(
                output, ByteDiff.FindChangedRanges(request.InputBytes.Span, output), []));
        }
    }
}
