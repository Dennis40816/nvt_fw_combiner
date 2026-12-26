using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies content-authoritative General selected-file acceptance.</summary>
public sealed class GeneralSelectedFileContentTests
{
    /// <summary>Retained content distinguishes absence from empty bytes and reuses its memory view.</summary>
    [Fact]
    public void GeneralAcceptedBytesDistinguishesMissingEmptyAndPopulatedContent()
    {
        byte[] empty = [];
        byte[] bytes = [0x10, 0x20, 0x30];
        GeneralSelectedFileInspection missing = new(
            "source.bin",
            FileStamp.FromBytes(empty), acceptedBytes: null);
        GeneralSelectedFileInspection emptyInspection = new(
            "source.bin",
            FileStamp.FromBytes(empty), acceptedBytes: empty);
        GeneralSelectedFileInspection populated = new(
            "source.bin",
            FileStamp.FromBytes(bytes), acceptedBytes: bytes);

        ReadOnlyMemory<byte>? missingBytes = missing.AcceptedBytes;
        ReadOnlyMemory<byte>? emptyBytes = emptyInspection.AcceptedBytes;
        ReadOnlyMemory<byte>? populatedBytes = populated.AcceptedBytes;

        Assert.Null(missingBytes);
        Assert.Empty(Assert.IsType<ReadOnlyMemory<byte>>(emptyBytes).ToArray());
        Assert.Equal(bytes, Assert.IsType<ReadOnlyMemory<byte>>(populatedBytes).ToArray());
        Assert.Equal(populatedBytes, populated.AcceptedBytes);
    }

    /// <summary>Same-size byte changes produce a distinct accepted identity.</summary>
    [Fact]
    public void FileStampUsesAcceptedLengthAndSha256Only()
    {
        var first = FileStamp.FromBytes([0x10, 0x20, 0x30, 0x40]);
        var same = FileStamp.FromBytes([0x10, 0x20, 0x30, 0x40]);
        var mutated = FileStamp.FromBytes([0x10, 0x20, 0x31, 0x40]);

        Assert.Equal(first, same);
        Assert.NotEqual(first, mutated);
        Assert.Equal(4, first.AcceptedLength);
        Assert.Equal(64, first.Sha256.Length);
        Assert.DoesNotContain(first.Sha256, static character => character is >= 'A' and <= 'F');
    }

    /// <summary>A file stamp requires canonical lowercase text even for a complete hexadecimal digest.</summary>
    [Fact]
    public void FileStampRejectsUppercaseDigest()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => new FileStamp(4, new string('A', 64)));

        Assert.Equal(new ArgumentException("File-stamp SHA-256 must contain 64 lowercase hexadecimal characters.",
            "sha256").Message, error.Message);
    }

    /// <summary>Retained bytes are cloned and must agree with their exact content identity.</summary>
    [Fact]
    public void SelectedFileInspectionRetainsOnlyMatchingImmutableBytes()
    {
        byte[] bytes = [0x10, 0x20];
        var inspection = new SelectedFileContentInspection(
            FileStamp.FromBytes(bytes),
            acceptedBytes: bytes);

        bytes[0] = 0xFF;

        Assert.Equal([0x10, 0x20], inspection.AcceptedBytes!.Value.ToArray());
        _ = Assert.Throws<ArgumentException>(() => new SelectedFileContentInspection(
            FileStamp.FromBytes([0x10, 0x20]),
            acceptedBytes: new byte[] { 0x10, 0x21 }));
    }

    /// <summary>A complete 64-bit stamp can be represented without retaining any file payload.</summary>
    [Fact]
    public void SelectedFileInspectionCanRetainOnlyCompleteIdentity()
    {
        var stamp = new FileStamp(4294967313L, new string('a', 64));
        var inspection = new SelectedFileContentInspection(stamp, "large.bin");

        Assert.Equal(stamp, inspection.FileStamp);
        Assert.Null(inspection.AcceptedBytes);
        Assert.Equal("large.bin", inspection.DisplayNameHint);
    }

    /// <summary>The General capture caller keeps its payload contract until the separate lifecycle migration.</summary>
    [Fact]
    public async Task GeneralInspectionStillRequestsAndPublishesCapturedBytes()
    {
        byte[] bytes = [0x10, 0x20, 0x30];
        var stamp = FileStamp.FromBytes(bytes);
        SelectedFileContentInspection capture = new(stamp, acceptedBytes: bytes);
        var inspector = new FakeSelectedFileContentInspector(capture);
        var service = new GeneralSelectedFileInspectionService(inspector);

        GeneralSelectedFileInspectionResult result = await service.InspectAsync(
            "mapping-1", @"C:\firmware\source.bin",
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal(SelectedFileContentInspectionMode.CaptureBytes, inspector.LastMode);
        Assert.Equal(stamp, result.Inspection!.FileStamp);
        Assert.Equal(bytes, result.Inspection.AcceptedBytes!.Value.ToArray());
        Assert.Same(capture.AcceptedByteArray, result.Inspection.AcceptedByteArray);
    }

    /// <summary>Publishing a stable read through General authoring retains the buffer and its computed identity.</summary>
    [Fact]
    public async Task GeneralCaptureReusesTheCompleteStableRead()
    {
        byte[] owned = new byte[4 * 1024 * 1024];
        owned[^1] = 0x5A;
        FileStamp stamp = FileStamp.FromBytes(owned);

        long start = GC.GetAllocatedBytesForCurrentThread();
        SelectedFileContentInspection capture = new(owned, stamp, "source.bin");
        FakeSelectedFileContentInspector inspector = new(capture);
        GeneralSelectedFileInspectionService service = new(inspector);
        ValueTask<GeneralSelectedFileInspectionResult> pending = service.InspectAsync(
            "mapping-1", "source.bin", TestContext.Current.CancellationToken);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;

        Assert.True(pending.IsCompletedSuccessfully);
        GeneralSelectedFileInspectionResult result = await pending;
        Assert.True(result.Succeeded);
        Assert.Equal(1, inspector.CallCount);
        Assert.Same(capture, result.Inspection!.Content);
        Assert.Same(owned, result.Inspection.AcceptedByteArray);
        Assert.Equal(stamp, result.Inspection.FileStamp);
        Assert.InRange(allocated, 0L, owned.LongLength / 2);
    }

    /// <summary>Typed content instability is translated by the existing Application failure owner.</summary>
    [Fact]
    public async Task ContentChangeReturnsIssueWithoutInspection()
    {
        var service = new GeneralSelectedFileInspectionService(
            new ThrowingSelectedFileContentInspector(
                new SelectedFileChangedDuringInspectionException(SelectedFileContentChangeKind.ShortRead)));

        GeneralSelectedFileInspectionResult result = await service.InspectAsync(
            "mapping-1", @"C:\firmware\source.bin",
            TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Null(result.Inspection);
        Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, result.Issue!.Code);
        Assert.Equal("mapping-1", result.Issue.DefinitionId);
        Assert.Equal(
            "Selected Customized Merge file inspection failed (SelectedFileChangedDuringInspectionException).",
            result.Issue.Message);
    }

    /// <summary>Explicit reinspection captures a fresh content identity.</summary>
    [Fact]
    public async Task ReinspectionCapturesFreshContentIdentity()
    {
        var firstStamp = FileStamp.FromBytes([1, 2, 3, 4]);
        var secondStamp = FileStamp.FromBytes([5, 6, 7, 8, 9, 10]);
        var inspector = new FakeSelectedFileContentInspector(
            new SelectedFileContentInspection(
                firstStamp,
                "source.bin",
                new DateTimeOffset(2026, 7, 30, 1, 0, 0, TimeSpan.Zero)),
            new SelectedFileContentInspection(
                secondStamp,
                "source.bin",
                new DateTimeOffset(2026, 7, 30, 2, 0, 0, TimeSpan.Zero)));
        var service = new GeneralSelectedFileInspectionService(inspector);
        GeneralSelectedFileInspectionResult accepted =
            await service.InspectAsync(
                "mapping-1",
                @"C:\firmware\source.bin",
                CancellationToken.None);

        Assert.True(accepted.Succeeded);
        Assert.Equal(1, inspector.CallCount);
        Assert.Equal(firstStamp, accepted.Inspection!.FileStamp);

        GeneralSelectedFileInspectionResult reloaded =
            await service.InspectAsync(
                "mapping-1",
                @"C:\firmware\source.bin",
                CancellationToken.None);

        Assert.True(reloaded.Succeeded);
        Assert.Equal(2, inspector.CallCount);
        Assert.Equal(secondStamp, reloaded.Inspection!.FileStamp);
    }

    /// <summary>Inspection failures are stable and never publish a partly bound draft.</summary>
    [Fact]
    public async Task InspectionFailureReturnsStableIssueWithoutPublishingDraft()
    {
        var service = new GeneralSelectedFileInspectionService(
            new ThrowingSelectedFileContentInspector(
                new IOException("The selected file became unavailable.")));
        GeneralSelectedFileInspectionResult result =
            await service.InspectAsync(
                "mapping-1",
                @"C:\firmware\source.bin",
                CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Null(result.Inspection);
        GeneralSelectedFileInspectionIssue issue = Assert.IsType<GeneralSelectedFileInspectionIssue>(
            result.Issue);
        Assert.Equal(
            GeneralSelectedFileInspectionIssueCodes.InspectionFailed,
            issue.Code);
        Assert.Equal("mapping-1", issue.DefinitionId);
        Assert.Contains(nameof(IOException), issue.Message, StringComparison.Ordinal);
    }

    /// <summary>An inspector size rejection remains the canonical General admission blocker.</summary>
    [Fact]
    public async Task InspectionSizeLimitReturnsTypedFileSizeBlocker()
    {
        var service = new GeneralSelectedFileInspectionService(
            new ThrowingSelectedFileContentInspector(
                new SelectedFileSizeLimitExceededException(5, 4)),
            maximumFileBytes: 4);
        GeneralSelectedFileInspectionResult result =
            await service.InspectAsync(
                "mapping-1",
                @"C:\firmware\source.bin",
                CancellationToken.None);

        GeneralSelectedFileInspectionIssue issue = Assert.IsType<GeneralSelectedFileInspectionIssue>(
            result.Issue);
        Assert.Equal(GeneralAuthoringIssueCodes.FileSizeExceeded, issue.Code);
        Assert.Contains("5 bytes", issue.Message, StringComparison.Ordinal);
        Assert.Contains("maximum 4", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>Capture storage rejection reports its actual ceiling while preserving the General issue code.</summary>
    [Fact]
    public async Task InspectionCaptureStorageLimitReturnsTruthfulFileSizeBlocker()
    {
        long observedBytes = (long)Array.MaxLength + 1;
        var service = new GeneralSelectedFileInspectionService(
            new ThrowingSelectedFileContentInspector(
                new SelectedFileSizeLimitExceededException(
                    observedBytes, Array.MaxLength, isCaptureStorageLimit: true)),
            maximumFileBytes: long.MaxValue);

        GeneralSelectedFileInspectionResult result = await service.InspectAsync(
            "mapping-1", @"C:\firmware\source.bin",
            TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Null(result.Inspection);
        Assert.Equal(
            new GeneralSelectedFileInspectionIssue(
                GeneralAuthoringIssueCodes.FileSizeExceeded,
                $"Selected Customized Merge file is {observedBytes} bytes, exceeding the capture storage limit {Array.MaxLength}.",
                "mapping-1"),
            result.Issue);
    }

    /// <summary>An unauthorized inspection returns one typed failure.</summary>
    [Fact]
    public async Task UnauthorizedInspectionReturnsTypedFailure()
    {
        var service = new GeneralSelectedFileInspectionService(
            new ThrowingSelectedFileContentInspector(
                new UnauthorizedAccessException("The selected file cannot be read.")));
        GeneralSelectedFileInspectionResult result =
            await service.InspectAsync(
                "mapping-1",
                @"C:\firmware\source.bin",
                CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Null(result.Inspection);
        GeneralSelectedFileInspectionIssue issue = Assert.IsType<GeneralSelectedFileInspectionIssue>(
            result.Issue);
        Assert.Equal(
            GeneralSelectedFileInspectionIssueCodes.InspectionFailed,
            issue.Code);
        Assert.Equal("mapping-1", issue.DefinitionId);
    }

    /// <summary>Cancellation remains cancellation rather than becoming an inspection issue.</summary>
    [Fact]
    public async Task InspectionCancellationIsPropagated()
    {
        var service = new GeneralSelectedFileInspectionService(
            new ThrowingSelectedFileContentInspector(
                new OperationCanceledException()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        _ = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.InspectAsync(
                    "mapping-1",
                    @"C:\firmware\source.bin",
                    cancellation.Token)
                .AsTask());
    }

    /// <summary>Display and timestamp hints are validated but do not participate in identity.</summary>
    [Fact]
    public void InspectionHintsMustBeWellFormedAndUtc()
    {
        var stamp = FileStamp.FromBytes([1, 2, 3, 4]);

        _ = Assert.Throws<ArgumentException>(() => new GeneralSelectedFileInspection(
            @"C:\firmware\source.bin",
            stamp,
            displayNameHint: " "));
        _ = Assert.Throws<ArgumentException>(() => new GeneralSelectedFileInspection(
            @"C:\firmware\source.bin",
            stamp,
            lastWriteTimeUtcHint: new DateTimeOffset(
                2026,
                7,
                30,
                9,
                0,
                0,
                TimeSpan.FromHours(8))));
    }

    /// <summary>Source Slice and From File Start remain presets over one Start + Length operation.</summary>
    [Fact]
    public void FileRangePresetsCompileTheSameCheckedOperationShape()
    {
        GeneralMappingDraftRow fromStart = FileRow(
            "from-start",
            sourceStart: 0,
            targetStart: 0x100,
            length: 0x20);
        GeneralMappingDraftRow sourceSlice = FileRow(
            "source-slice",
            sourceStart: 0x10,
            targetStart: 0x100,
            length: 0x20);

        Assert.Equal(
            GeneralMappingFileRangePreset.FromFileStart,
            fromStart.FileRangePreset);
        Assert.Equal(
            GeneralMappingFileRangePreset.SourceSlice,
            sourceSlice.FileRangePreset);
        Assert.Equal(fromStart.ToGeneralMergeMapping(0, "input").OperationKind,
            sourceSlice.ToGeneralMergeMapping(0, "input").OperationKind);
        Assert.Equal(fromStart.TargetRange, sourceSlice.TargetRange);
        Assert.Equal(fromStart.SourceRange.Length, sourceSlice.SourceRange.Length);
    }

    private static GeneralMappingDraftRow FileRow(
        string mappingId,
        long sourceStart,
        long targetStart,
        long length)
    {
        return new GeneralMappingDraftRow(
            mappingId,
            @"C:\firmware\source.bin",
            new ByteRange(sourceStart, length),
            new ByteRange(targetStart, length),
            alignment: 1,
            "Copy selected Customized Merge file.");
    }

    private sealed class FakeSelectedFileContentInspector(
        params SelectedFileContentInspection[] results)
        : ISelectedFileContentInspector
    {
        private readonly Queue<SelectedFileContentInspection> _results =
            new(results);

        internal int CallCount { get; private set; }
        internal SelectedFileContentInspectionMode? LastMode { get; private set; }

        public ValueTask<SelectedFileContentInspection> InspectAsync(
            string selectedPath,
            long maximumBytes,
            CancellationToken cancellationToken,
            SelectedFileContentInspectionMode mode = SelectedFileContentInspectionMode.CaptureBytes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(selectedPath);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            LastMode = mode;
            return ValueTask.FromResult(_results.Dequeue());
        }
    }

    private sealed class ThrowingSelectedFileContentInspector(Exception exception)
        : ISelectedFileContentInspector
    {
        public ValueTask<SelectedFileContentInspection> InspectAsync(
            string selectedPath,
            long maximumBytes,
            CancellationToken cancellationToken,
            SelectedFileContentInspectionMode mode = SelectedFileContentInspectionMode.CaptureBytes)
        {
            return ValueTask.FromException<SelectedFileContentInspection>(exception);
        }
    }
}
