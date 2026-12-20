using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Tests content-authoritative host-file inspection and hashing.</summary>
public sealed partial class FileContentSnapshotInspectorTests
{
    /// <summary>Inspection computes accepted length and SHA-256 from one selected file.</summary>
    [Fact]
    public async Task InspectAsyncReturnsContentAuthoritativeStampAndNonAuthoritativeHints()
    {
        using var workspace = TempWorkspace.Create();
        string path = workspace.Write("input.bin", [1, 2, 3, 4]);
        var inspector = new FileContentSnapshotInspector([workspace.Root]);

        SelectedFileContentInspection result = await inspector.InspectAsync(
            path,
            maximumBytes: 4,
            CancellationToken.None);

        Assert.Equal(FileStamp.FromBytes([1, 2, 3, 4]), result.FileStamp);
        Assert.Equal([1, 2, 3, 4], result.AcceptedBytes!.Value.ToArray());
        Assert.Equal("input.bin", result.DisplayNameHint);
        Assert.Null(result.LastWriteTimeUtcHint);
    }

    /// <summary>Inspection rejects a file above the caller-resolved ceiling before hashing it.</summary>
    [Theory]
    [InlineData(SelectedFileContentInspectionMode.IdentityOnly)]
    [InlineData(SelectedFileContentInspectionMode.CaptureBytes)]
    public async Task InspectAsyncRejectsFileAboveResolvedMaximum(SelectedFileContentInspectionMode mode)
    {
        using var workspace = TempWorkspace.Create();
        string path = workspace.Write("oversized.bin", [1, 2, 3, 4]);
        var inspector = new FileContentSnapshotInspector([workspace.Root]);

        SelectedFileSizeLimitExceededException exception =
            await Assert.ThrowsAsync<SelectedFileSizeLimitExceededException>(() =>
                inspector.InspectAsync(
                    path,
                    maximumBytes: 3,
                    TestContext.Current.CancellationToken,
                    mode).AsTask());

        Assert.Equal(4, exception.ObservedBytes);
        Assert.Equal(3, exception.MaximumBytes);
        Assert.False(exception.IsCaptureStorageLimit);
    }

    /// <summary>The fixed-workflow hard ceiling rejects a sparse oversized file before allocation.</summary>
    [Fact]
    public async Task InspectAsyncRejectsHundredMegabyteOverflowBeforeMaterialization()
    {
        using var workspace = TempWorkspace.Create();
        string path = Path.Combine(workspace.Root, "oversized-sparse.bin");
        await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        {
            stream.SetLength(100_000_001);
        }
        var inspector = new FileContentSnapshotInspector([workspace.Root]);

        // The length check runs synchronously before the first read. Count allocations on that thread only.
        long before = GC.GetAllocatedBytesForCurrentThread();
        Task<SelectedFileContentInspection> read = inspector.InspectAsync(
            path, maximumBytes: 100_000_000, TestContext.Current.CancellationToken).AsTask();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        SelectedFileSizeLimitExceededException exception =
            await Assert.ThrowsAsync<SelectedFileSizeLimitExceededException>(() => read);

        Assert.True(allocated < exception.ObservedBytes);
        Assert.Equal(100_000_001, exception.ObservedBytes);
        Assert.Equal(100_000_000, exception.MaximumBytes);
    }

    /// <summary>Concurrent growth is rejected after reading only one byte beyond the admitted length.</summary>
    [Fact]
    public async Task HashExactLengthAsyncRejectsGrowthWithOneByteProbe()
    {
        await using var stream = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);

        _ = await Assert.ThrowsAsync<SelectedFileChangedDuringInspectionException>(() =>
            FileContentSnapshotInspector.ReadAndHashExactLengthAsync(
                stream,
                observedLength: 4,
                SelectedFileContentInspectionMode.IdentityOnly,
                TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(5, stream.Position);
    }

    /// <summary>Concurrent truncation is a typed content-stability failure.</summary>
    [Fact]
    public async Task HashExactLengthAsyncRejectsShortReadAsContentChange()
    {
        await using var stream = new MemoryStream([1, 2, 3]);

        _ = await Assert.ThrowsAsync<SelectedFileChangedDuringInspectionException>(() =>
            FileContentSnapshotInspector.ReadAndHashExactLengthAsync(
                stream,
                observedLength: 4,
                SelectedFileContentInspectionMode.IdentityOnly,
                TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>Cancellation remains distinct from content-stability failure.</summary>
    [Fact]
    public async Task HashExactLengthAsyncPropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await using var stream = new MemoryStream([1, 2, 3, 4]);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FileContentSnapshotInspector.ReadAndHashExactLengthAsync(
                stream,
                observedLength: 4,
                SelectedFileContentInspectionMode.IdentityOnly,
                cancellation.Token).AsTask());
    }

    /// <summary>Same-size file mutation is visible even when host length does not change.</summary>
    [Theory]
    [InlineData(SelectedFileContentInspectionMode.IdentityOnly)]
    [InlineData(SelectedFileContentInspectionMode.CaptureBytes)]
    public async Task InspectAsyncDetectsSameSizeMutation(SelectedFileContentInspectionMode mode)
    {
        using var workspace = TempWorkspace.Create();
        string path = workspace.Write("input.bin", [1, 2, 3, 4]);
        var inspector = new FileContentSnapshotInspector([workspace.Root]);
        SelectedFileContentInspection first = await inspector.InspectAsync(
            path,
            maximumBytes: int.MaxValue,
            CancellationToken.None,
            mode);
        await File.WriteAllBytesAsync(
            path,
            [1, 2, 9, 4],
            TestContext.Current.CancellationToken);

        SelectedFileContentInspection second = await inspector.InspectAsync(
            path,
            maximumBytes: int.MaxValue,
            CancellationToken.None,
            mode);

        Assert.Equal(first.FileStamp.AcceptedLength, second.FileStamp.AcceptedLength);
        Assert.NotEqual(first.FileStamp, second.FileStamp);
        Assert.Equal(FileStamp.FromBytes([1, 2, 9, 4]), second.FileStamp);
        if (mode == SelectedFileContentInspectionMode.CaptureBytes)
        {
            Assert.Equal([1, 2, 3, 4], first.AcceptedBytes!.Value.ToArray());
            Assert.Equal([1, 2, 9, 4], second.AcceptedBytes!.Value.ToArray());
        }
        else
        {
            Assert.Null(first.AcceptedBytes);
            Assert.Null(second.AcceptedBytes);
        }
    }

    /// <summary>Inspection rejects a selected path outside its configured roots.</summary>
    [Theory]
    [InlineData(SelectedFileContentInspectionMode.IdentityOnly)]
    [InlineData(SelectedFileContentInspectionMode.CaptureBytes)]
    public async Task InspectAsyncRejectsPathOutsideAllowedRoot(SelectedFileContentInspectionMode mode)
    {
        using var workspace = TempWorkspace.Create();
        string allowed = Path.Combine(workspace.Root, "allowed");
        string outside = Path.Combine(workspace.Root, "outside");
        _ = Directory.CreateDirectory(allowed);
        _ = Directory.CreateDirectory(outside);
        string path = Path.Combine(outside, "input.bin");
        await File.WriteAllBytesAsync(
            path,
            [1],
            TestContext.Current.CancellationToken);
        var inspector = new FileContentSnapshotInspector([allowed]);

        _ = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            inspector.InspectAsync(
                path,
                maximumBytes: int.MaxValue,
                TestContext.Current.CancellationToken,
                mode).AsTask());
    }
}
